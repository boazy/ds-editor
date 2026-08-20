using System.Buffers.Binary;
using System.Text;
using DarkSunSaveEditor.Models;

namespace DarkSunSaveEditor.Services;

internal static class GplReadableItemExtractor
{
    private const byte UseTriggerOpcode = 0x6d;
    private const byte IfCompareOpcode = 0x27;
    private const byte LocalSubOpcode = 0x13;
    private const byte PrintStringOpcode = 0x4f;
    private const byte PrintNewLineOpcode = 0x51;
    private const byte ImmediateNameTag = 0x91;
    private const byte GlobalSubOpcode = 0x14;
    private const byte MenuOpcode = 0x48;
    private const byte ImmediateStringTag = 0x92;
    private const byte GlobalStringTag = 0x86;
    private const byte ExtendedGlobalStringTag = 0xc6;
    private const byte CompressedStringMarker = 0x05;
    private const byte ActiveCharacterMarker = 0x01;
    private const byte PackedStringTerminator = 0x03;
    private const int MaximumPackedStringLength = 1024;

    public static IReadOnlyDictionary<int, ReadableItemText> Extract(
        GffDocument gameplay,
        IReadOnlyList<ItemCatalogEntry> candidates)
    {
        var candidateById = candidates.ToDictionary(item => item.ResourceId);
        var gplChunks = gameplay.Chunks
            .Where(chunk => chunk.Kind == "GPL ")
            .ToDictionary(chunk => chunk.Id, chunk => gameplay.ReadChunk(chunk).ToArray());
        var triggers = FindUseTriggers(gameplay, gplChunks);
        var distinctTargets = triggers
            .GroupBy(trigger => trigger.FileId)
            .ToDictionary(
                group => group.Key,
                group => group.Select(trigger => trigger.Target).Distinct().Order().ToArray());
        var functionStartsByFile = gplChunks.ToDictionary(
            pair => pair.Key,
            pair => FindFunctionTargets(pair.Value, 0, pair.Value.Length)
                .Concat(distinctTargets.GetValueOrDefault(pair.Key) ?? [])
                .Append(0)
                .Distinct()
                .Order()
                .ToArray());
        var objectsPerTarget = triggers
            .Where(trigger => candidateById.ContainsKey(trigger.ObjectId))
            .GroupBy(trigger => (trigger.FileId, trigger.Target))
            .ToDictionary(
                group => group.Key,
                group => group.Select(trigger => trigger.ObjectId).Distinct().Count());

        var result = new Dictionary<int, ReadableItemText>();
        foreach (var candidate in candidates)
        {
            var options = triggers
                .Where(trigger => trigger.ObjectId == candidate.ResourceId)
                .Distinct()
                .ToArray();
            ExtractionResult? best = null;
            UseTrigger? bestTrigger = null;
            foreach (var trigger in options)
            {
                if (!gplChunks.TryGetValue(trigger.FileId, out var bytes) ||
                    !distinctTargets.TryGetValue(trigger.FileId, out var targets) ||
                    !functionStartsByFile.TryGetValue(trigger.FileId, out var functionStarts))
                    continue;
                var end = targets.FirstOrDefault(target => target > trigger.Target);
                if (end == 0)
                    end = bytes.Length;
                var start = trigger.Target;
                if (objectsPerTarget.GetValueOrDefault((trigger.FileId, trigger.Target)) > 1 &&
                    TryResolveObjectBranch(bytes, start, end, candidate.ResourceId, out var branchStart))
                    start = branchStart;

                var extraction = ExtractPages(bytes, start, functionStarts, trigger.FileId);
                if (extraction.Pages.Count == 0)
                    continue;
                if (best is null || extraction.Pages.Sum(page => page.Length) >
                    best.Pages.Sum(page => page.Length))
                {
                    best = extraction;
                    bestTrigger = trigger;
                }
            }

            if (best is null || bestTrigger is null)
                continue;
            var category = candidate.OriginalName.Contains("Scroll", StringComparison.OrdinalIgnoreCase)
                ? "Scroll"
                : "Book";
            result[candidate.ResourceId] = new ReadableItemText(
                candidate.ResourceId,
                category,
                candidate.DisplayName,
                $"{Path.GetFileName(gameplay.SourcePath)} / GPL:{bestTrigger.FileId}",
                best.Pages);
        }
        return result;
    }

    private static IReadOnlyList<UseTrigger> FindUseTriggers(
        GffDocument gameplay,
        IReadOnlyDictionary<int, byte[]> gplChunks)
    {
        var result = new List<UseTrigger>();
        foreach (var chunk in gameplay.Chunks.Where(chunk => chunk.Kind == "MAS "))
        {
            var bytes = gameplay.ReadChunk(chunk);
            for (var offset = 0; offset + 8 <= bytes.Length; offset++)
            {
                if (bytes[offset] != UseTriggerOpcode ||
                    !TryReadImmediate14(bytes, offset + 1, out var target, out var cursor) ||
                    !TryReadImmediate14(bytes, cursor, out var fileId, out cursor) ||
                    cursor + 3 > bytes.Length || bytes[cursor] != ImmediateNameTag)
                    continue;
                var objectId = ReadBigEndianUInt16(bytes, cursor + 1);
                if (!gplChunks.TryGetValue(fileId, out var gpl) || target <= 0 || target >= gpl.Length)
                    continue;
                result.Add(new UseTrigger(objectId, fileId, target));
                offset = cursor + 2;
            }
        }
        return result;
    }

    private static bool TryResolveObjectBranch(
        ReadOnlySpan<byte> bytes,
        int start,
        int end,
        int objectId,
        out int branchStart)
    {
        branchStart = 0;
        for (var offset = start; offset + 9 <= end; offset++)
        {
            if (bytes[offset] != IfCompareOpcode || bytes[offset + 1] != ImmediateNameTag ||
                ReadBigEndianUInt16(bytes, offset + 2) != objectId ||
                !TryReadImmediate14(bytes, offset + 4, out var mismatchTarget, out var cursor))
                continue;
            var searchEnd = Math.Min(end, Math.Max(cursor, mismatchTarget));
            for (var instruction = cursor; instruction + 3 <= searchEnd; instruction++)
            {
                if (bytes[instruction] != LocalSubOpcode ||
                    !TryReadImmediate14(bytes, instruction + 1, out var target, out _))
                    continue;
                if (target >= start && target < end)
                {
                    branchStart = target;
                    return true;
                }
            }
        }
        return false;
    }

    private static ExtractionResult ExtractPages(
        ReadOnlySpan<byte> bytes,
        int start,
        IReadOnlyList<int> functionStarts,
        int fileId)
    {
        var reachable = new HashSet<int>();
        var pending = new Stack<(int Start, int? End)>();
        var functions = new List<FunctionText>();
        pending.Push((start, null));
        while (pending.TryPop(out var next))
        {
            var functionStart = next.Start;
            if (!reachable.Add(functionStart))
                continue;
            var structuralEnd = next.End ?? functionStarts
                .Where(candidate => candidate > functionStart)
                .DefaultIfEmpty(bytes.Length)
                .Min();
            var events = ScanEvents(
                bytes,
                functionStart,
                structuralEnd,
                functionStarts,
                fileId,
                out var localCalls);
            var logicalEnd = FindLogicalEnd(bytes, structuralEnd, events);
            var retainedEvents = events.Where(textEvent => textEvent.Offset < logicalEnd).ToArray();
            var retainedCalls = localCalls.Where(call => call.Offset < logicalEnd).ToArray();
            functions.Add(new FunctionText(
                functionStart,
                BuildFunctionPages(bytes, functionStart, logicalEnd, retainedEvents),
                retainedCalls));
            foreach (var call in retainedCalls)
                pending.Push((call.Target, call.EndOverride));
        }

        var controlFunctions = functions
            .Where(function => function.Group.BookControl && function.Group.Pages.Count == 0)
            .Select(function => function.Start)
            .ToHashSet();
        var presentationFunctions = functions
            .Where(function => function.Calls.Any(call => controlFunctions.Contains(call.Target)))
            .Select(function => function.Start)
            .ToHashSet();
        var menuContentFunctions = functions
            .SelectMany(function => function.Calls)
            .Where(call => call.IncludeContent)
            .Select(call => call.Target)
            .ToHashSet();
        var selectedStarts = presentationFunctions.Count != 0
            ? presentationFunctions
            : menuContentFunctions.Count != 0
                ? menuContentFunctions
                : functions
                    .Where(function =>
                        LooksLikeReadableText(function.Group) ||
                        (function.Start == start && LooksLikeNarrativeDocument(function.Group)))
                    .Select(function => function.Start)
                    .ToHashSet();
        var selectedPending = new Stack<int>(selectedStarts);
        while (selectedPending.TryPop(out var selectedStart))
        {
            var selected = functions.FirstOrDefault(function => function.Start == selectedStart);
            if (selected is null)
                continue;
            foreach (var call in selected.Calls.Where(call => call.IncludeContent))
            {
                if (selectedStarts.Add(call.Target))
                    selectedPending.Push(call.Target);
            }
        }
        var pages = functions
            .Where(function => selectedStarts.Contains(function.Start))
            .OrderBy(function => function.Start)
            .SelectMany(function => function.Group.Pages)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        return new ExtractionResult(pages);
    }

    private static IReadOnlyList<TextEvent> ScanEvents(
        ReadOnlySpan<byte> bytes,
        int start,
        int end,
        IReadOnlyList<int> functionStarts,
        int fileId,
        out List<LocalCall> localCalls)
    {
        var events = new List<TextEvent>();
        localCalls = [];
        var pronouns = new Dictionary<int, string?>();
        var bookControls = new Dictionary<int, bool>();
        for (var offset = start; offset < end; offset++)
        {
            if (TryReadPrint(bytes, offset, end, out var textEvent, out var consumed))
            {
                if (textEvent is not null)
                    events.Add(textEvent);
                offset += consumed - 1;
                continue;
            }
            if (bytes[offset] == PrintNewLineOpcode)
            {
                events.Add(new TextEvent(offset, TextEventKind.NewLine, null));
                continue;
            }
            if (bytes[offset] == MenuOpcode &&
                TryReadMenuTargets(bytes, offset, end, out var menuTargets, out var menuLength))
            {
                foreach (var menuTarget in menuTargets.Where(target => IsReadableMenuOption(target.Label)))
                {
                    var menuEnd = menuTargets
                        .Where(candidate => candidate.Target > menuTarget.Target)
                        .Select(candidate => (int?)candidate.Target)
                        .Order()
                        .FirstOrDefault();
                    localCalls.Add(new LocalCall(offset, menuTarget.Target, true, menuEnd));
                }
                offset += menuLength - 1;
                continue;
            }

            var isGlobalSub = bytes[offset] == GlobalSubOpcode;
            int target;
            if (bytes[offset] == LocalSubOpcode)
            {
                if (!TryReadImmediate14(bytes, offset + 1, out target, out _) ||
                    !functionStarts.Contains(target))
                    continue;
            }
            else if (isGlobalSub)
            {
                if (TryReadImmediate14(bytes, offset + 1, out _, out var cursor) &&
                    TryReadImmediate14(bytes, cursor, out _, out _))
                    offset += 4;
                continue;
            }
            else
            {
                continue;
            }

            var targetEnd = functionStarts
                .Where(candidate => candidate > target)
                .DefaultIfEmpty(bytes.Length)
                .Min();
            if (!pronouns.TryGetValue(target, out var placeholder))
            {
                placeholder = TryReadPronounHelper(bytes, target, targetEnd);
                pronouns[target] = placeholder;
            }
            if (!bookControls.TryGetValue(target, out var opensBook))
            {
                opensBook = ContainsBookControl(bytes, target, targetEnd);
                bookControls[target] = opensBook;
            }
            localCalls.Add(new LocalCall(offset, target, false, null));
            if (placeholder is not null)
            {
                events.Add(new TextEvent(offset, TextEventKind.Text, placeholder));
            }
            else if (opensBook)
            {
                events.Add(new TextEvent(offset, TextEventKind.Text, "\n\n"));
            }
            offset += 2;
        }
        return events;
    }

    private static int FindLogicalEnd(
        ReadOnlySpan<byte> bytes,
        int structuralEnd,
        IReadOnlyList<TextEvent> events)
    {
        foreach (var boundary in events.Where(textEvent =>
                     textEvent.Kind == TextEventKind.PageEnd ||
                     textEvent is { Kind: TextEventKind.Text, Text: "END" or "CLOSE" }))
        {
            if (!TryReadPrint(bytes, boundary.Offset, structuralEnd, out _, out var consumed))
                continue;
            var nextText = events
                .Where(textEvent => textEvent.Offset > boundary.Offset)
                .Select(textEvent => textEvent.Offset)
                .DefaultIfEmpty(structuralEnd)
                .Min();
            for (var offset = boundary.Offset + consumed; offset < nextText; offset++)
                if (bytes[offset] is 0x15 or 0x31)
                    return offset + 1;
        }
        return structuralEnd;
    }

    private static bool TryReadPrint(
        ReadOnlySpan<byte> bytes,
        int offset,
        int end,
        out TextEvent? textEvent,
        out int consumed)
    {
        textEvent = null;
        consumed = 0;
        if (offset + 4 > end || bytes[offset] != PrintStringOpcode || bytes[offset + 1] >= 0x80)
            return false;
        var valueOffset = offset + 3;
        var tag = bytes[valueOffset];
        if (tag == ImmediateStringTag)
        {
            if (valueOffset + 2 > end)
                return false;
            var marker = bytes[valueOffset + 1];
            if (marker == ActiveCharacterMarker)
            {
                textEvent = new TextEvent(offset, TextEventKind.Text, "{reader}");
                consumed = 5;
                return true;
            }
            if (marker != CompressedStringMarker ||
                !TryDecodeCompressed(bytes, valueOffset + 2, end, out var value, out var packedLength))
                return false;
            textEvent = new TextEvent(offset, TextEventKind.Text, value);
            consumed = 5 + packedLength;
            return true;
        }
        if (tag is GlobalStringTag or ExtendedGlobalStringTag)
        {
            var extended = tag == ExtendedGlobalStringTag;
            var idLength = extended ? 2 : 1;
            if (valueOffset + 1 + idLength > end)
                return false;
            var id = extended
                ? ReadBigEndianUInt16(bytes, valueOffset + 1)
                : bytes[valueOffset + 1];
            textEvent = id switch
            {
                2 => new TextEvent(offset, TextEventKind.PageBreak, null),
                3 => new TextEvent(offset, TextEventKind.PageEnd, null),
                _ => null,
            };
            consumed = 4 + idLength;
            return true;
        }
        if (!TrySkipSimpleExpression(bytes, valueOffset, end, out var expressionLength))
            return false;
        textEvent = new TextEvent(offset, TextEventKind.Text, "{reader}");
        consumed = 3 + expressionLength;
        return true;
    }

    private static bool TryDecodeCompressed(
        ReadOnlySpan<byte> bytes,
        int start,
        int end,
        out string value,
        out int consumed)
    {
        var buffer = 0u;
        byte index = 1;
        var characters = new List<byte>(64);
        var cursor = start;
        while (characters.Count < MaximumPackedStringLength && cursor < end)
        {
            if (index > 0)
            {
                buffer = ((buffer << 8) & 0xff00) | bytes[cursor];
                cursor++;
            }
            var character = (byte)((buffer >> index) & 0x7f);
            if (character == PackedStringTerminator)
            {
                value = Encoding.Latin1.GetString(characters.ToArray());
                consumed = cursor - start;
                return true;
            }
            characters.Add(character);
            index++;
            if (index > 7)
                index = 0;
        }
        value = string.Empty;
        consumed = 0;
        return false;
    }

    private static bool TrySkipSimpleExpression(
        ReadOnlySpan<byte> bytes,
        int offset,
        int end,
        out int consumed)
    {
        consumed = 0;
        if (offset >= end)
            return false;
        var tag = bytes[offset];
        if (tag < 0x80)
        {
            consumed = offset + 2 <= end ? 2 : 0;
            return consumed != 0;
        }
        var extended = tag < 0xd0 && (tag & 0x40) != 0;
        var dispatch = extended ? (byte)(tag & ~0x40) : tag;
        var variableTag = dispatch & 0x7f;
        if (variableTag is >= 1 and <= 14)
        {
            consumed = 1 + (extended ? 2 : 1);
            return offset + consumed <= end;
        }
        if (dispatch is >= 0xb0 and <= 0xbf)
        {
            if (offset + 4 > end)
                return false;
            consumed = 4 + bytes[offset + 3];
            return offset + consumed <= end;
        }
        consumed = dispatch switch
        {
            0x8b => 5,
            0x8f => 2,
            0x91 => 3,
            _ => 0,
        };
        return consumed != 0 && offset + consumed <= end;
    }

    private static string? TryReadPronounHelper(ReadOnlySpan<byte> bytes, int start, int end)
    {
        var values = new List<string>();
        var limit = Math.Min(end, start + 256);
        for (var offset = start; offset < limit; offset++)
        {
            if (bytes[offset] is 0x15 or 0x31)
                break;
            if (!TryReadPrint(bytes, offset, limit, out var textEvent, out var consumed))
                continue;
            if (textEvent is { Kind: TextEventKind.Text, Text: { } text })
            {
                var word = text.Trim();
                if (word.Length is > 0 and <= 12 && word.All(character =>
                        char.IsAsciiLetter(character) || character is '\'' or '-'))
                    values.Add(word);
            }
            offset += consumed - 1;
        }
        var alternatives = values.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        return alternatives.Length == 2 ? $"{{{alternatives[0]}/{alternatives[1]}}}" : null;
    }
    private static bool ContainsBookControl(ReadOnlySpan<byte> bytes, int start, int end)
    {
        for (var offset = start; offset < end; offset++)
        {
            if (!TryReadPrint(bytes, offset, end, out var textEvent, out var consumed))
                continue;
            if (textEvent is { Kind: TextEventKind.Text, Text: { } text } &&
                text.Trim() == "BOOK")
                return true;
            offset += consumed - 1;
        }
        return false;
    }


    private static PageGroup BuildPages(IEnumerable<TextEvent> events)
    {
        var pages = new List<string>();
        var builder = new StringBuilder();
        var bookControl = false;
        foreach (var textEvent in events)
        {
            switch (textEvent.Kind)
            {
                case TextEventKind.NewLine:
                    builder.Append('\n');
                    break;
                case TextEventKind.PageBreak:
                case TextEventKind.PageEnd:
                    AddPage(pages, builder);
                    break;
                case TextEventKind.Text:
                    var text = textEvent.Text ?? string.Empty;
                    switch (text.Trim())
                    {
                        case "BOOK":
                            bookControl = true;
                            AddPage(pages, builder);
                            break;
                        case "END":
                            bookControl = true;
                            AddPage(pages, builder);
                            break;
                        case "CLOSE":
                            bookControl = true;
                            break;
                        default:
                            builder.Append(text);
                            break;
                    }
                    break;
            }
        }
        AddPage(pages, builder);
        return new PageGroup(pages, bookControl);
    }
    private static PageGroup BuildFunctionPages(
        ReadOnlySpan<byte> bytes,
        int start,
        int end,
        IReadOnlyList<TextEvent> events)
    {
        var branches = FindLongestIfCompareChain(bytes, start, end);
        if (branches.Count < 2)
            return BuildPages(events);

        var prefix = events.Where(textEvent => textEvent.Offset < branches[0].Offset).ToArray();
        var firstText = prefix.FirstOrDefault(textEvent =>
            textEvent is { Kind: TextEventKind.Text, Text.Length: > 0 });
        if (firstText?.Text is { Length: > 0 } text && char.IsWhiteSpace(text[0]) &&
            char.IsLower(text.TrimStart()[0]))
            prefix = [new TextEvent(firstText.Offset - 1, TextEventKind.Text, "{reader}"), .. prefix];
        var suffix = events.Where(textEvent => textEvent.Offset >= branches[^1].MismatchTarget).ToArray();
        var pages = new List<string>();
        var bookControl = false;
        foreach (var branch in branches)
        {
            var branchEvents = prefix
                .Concat(events.Where(textEvent =>
                    textEvent.Offset >= branch.BodyOffset &&
                    textEvent.Offset < branch.MismatchTarget))
                .Concat(suffix)
                .OrderBy(textEvent => textEvent.Offset);
            var group = BuildPages(branchEvents);
            pages.AddRange(group.Pages);
            bookControl |= group.BookControl;
        }
        return new PageGroup(pages, bookControl);
    }

    private static IReadOnlyList<IfCompareBranch> FindLongestIfCompareChain(
        ReadOnlySpan<byte> bytes,
        int start,
        int end)
    {
        var branches = new List<IfCompareBranch>();
        for (var offset = start; offset < end; offset++)
        {
            if (TryReadPrint(bytes, offset, end, out _, out var consumed))
            {
                offset += consumed - 1;
                continue;
            }
            if (TryReadIfCompare(bytes, offset, end, out var branch))
                branches.Add(branch);
        }
        var byOffset = branches.ToDictionary(branch => branch.Offset);
        List<IfCompareBranch> longest = [];
        foreach (var first in branches)
        {
            var chain = new List<IfCompareBranch>();
            var current = first;
            var seen = new HashSet<int>();
            while (seen.Add(current.Offset))
            {
                chain.Add(current);
                if (!byOffset.TryGetValue(current.MismatchTarget, out current!))
                    break;
            }
            if (chain.Count > longest.Count)
                longest = chain;
        }
        return longest;
    }

    private static bool TryReadIfCompare(
        ReadOnlySpan<byte> bytes,
        int offset,
        int end,
        out IfCompareBranch branch)
    {
        branch = null!;
        if (offset + 5 > end || bytes[offset] != IfCompareOpcode)
            return false;
        var cursor = offset + 1;
        if (bytes[cursor] == 0x8f)
            cursor += 2;
        else if (bytes[cursor] < 0x80)
            cursor += 2;
        else
            return false;
        if (!TryReadImmediate14(bytes, cursor, out var mismatchTarget, out var bodyOffset) ||
            mismatchTarget <= bodyOffset || mismatchTarget > end)
            return false;
        branch = new IfCompareBranch(offset, bodyOffset, mismatchTarget);
        return true;
    }


    private static void AddPage(ICollection<string> pages, StringBuilder builder)
    {
        var page = NormalizePage(builder.ToString());
        builder.Clear();
        if (page.Length != 0)
            pages.Add(page);
    }

    private static string NormalizePage(string value)
    {
        var lines = value.Replace("\r", string.Empty).Split('\n');
        var normalized = string.Join('\n', lines.Select(line => line.TrimEnd())).Trim();
        while (normalized.Contains("\n\n\n", StringComparison.Ordinal))
            normalized = normalized.Replace("\n\n\n", "\n\n", StringComparison.Ordinal);
        return normalized;
    }

    private static bool LooksLikeNarrativeDocument(PageGroup group) =>
        group.Pages.Count >= 2 && group.Pages.Sum(page => page.Length) >= 400;

    private static bool TryReadMenuTargets(
        ReadOnlySpan<byte> bytes,
        int offset,
        int end,
        out IReadOnlyList<MenuTarget> targets,
        out int consumed)
    {
        var found = new List<MenuTarget>();
        targets = found;
        consumed = 0;
        if (offset >= end || bytes[offset] != MenuOpcode ||
            !TryReadMenuTextExpression(bytes, offset + 1, end, out _, out var titleLength))
            return false;

        var cursor = offset + 1 + titleLength;
        while (TryReadMenuTextExpression(bytes, cursor, end, out var label, out var labelLength))
        {
            cursor += labelLength;
            if (!TryReadImmediate14(bytes, cursor, out var target, out cursor) ||
                target <= 0 || target >= bytes.Length ||
                !TrySkipMenuCondition(bytes, cursor, end, out var conditionLength))
                break;
            found.Add(new MenuTarget(target, label));
            cursor += conditionLength;
        }
        consumed = cursor - offset;
        return found.Count >= 2;
    }

    private static bool TryReadMenuTextExpression(
        ReadOnlySpan<byte> bytes,
        int offset,
        int end,
        out string value,
        out int consumed)
    {
        value = string.Empty;
        consumed = 0;
        if (offset + 1 < end &&
            bytes[offset] == ImmediateStringTag &&
            bytes[offset + 1] == CompressedStringMarker)
        {
            if (!TryDecodeCompressed(bytes, offset + 2, end, out value, out var packedLength))
                return false;
            consumed = 2 + packedLength;
            return true;
        }
        return TrySkipSimpleExpression(bytes, offset, end, out consumed);
    }

    private static bool TrySkipMenuCondition(
        ReadOnlySpan<byte> bytes,
        int offset,
        int end,
        out int consumed)
    {
        if (TrySkipSimpleExpression(bytes, offset, end, out consumed))
            return true;
        consumed = 0;
        if (offset >= end || bytes[offset] != 0xe2)
            return false;
        var depth = 0;
        for (var cursor = offset; cursor < end; cursor++)
        {
            if (bytes[cursor] == 0xe2)
                depth++;
            else if (bytes[cursor] == 0xe1 && --depth == 0)
            {
                consumed = cursor - offset + 1;
                return true;
            }
        }
        return false;
    }

    private static bool IsReadableMenuOption(string label) =>
        label.Contains("read", StringComparison.OrdinalIgnoreCase) ||
        label.Contains("open", StringComparison.OrdinalIgnoreCase) ||
        label.Contains("note", StringComparison.OrdinalIgnoreCase) ||
        label.Contains("journal", StringComparison.OrdinalIgnoreCase);
    private static bool LooksLikeReadableText(PageGroup group)
    {
        if (group.BookControl)
            return group.Pages.Count != 0;
        var text = string.Join(' ', group.Pages);
        foreach (var marker in new[]
                 {
                     "page", "journal", "scroll", "written", "writing", "text", "tome",
                     "recipe", "inscription", "parchment", "letter", "directions", "orders",
                 })
            if (text.Contains(marker, StringComparison.OrdinalIgnoreCase))
                return true;
        if (text.Contains("spellbook", StringComparison.OrdinalIgnoreCase))
            return true;
        if (!text.Contains("book", StringComparison.OrdinalIgnoreCase))
            return false;
        return new[] { "open", "flip", "turn", "author", "entry", "passage", "read" }
            .Any(marker => text.Contains(marker, StringComparison.OrdinalIgnoreCase));
    }

    private static HashSet<int> FindFunctionTargets(
        ReadOnlySpan<byte> bytes,
        int start,
        int end)
    {
        var targets = new HashSet<int>();
        for (var offset = start; offset + 3 <= end; offset++)
        {
            if (TryReadPrint(bytes, offset, end, out _, out var consumed))
            {
                offset += consumed - 1;
                continue;
            }
            if (bytes[offset] == LocalSubOpcode &&
                TryReadImmediate14(bytes, offset + 1, out var localTarget, out _) &&
                localTarget > 0 && localTarget < bytes.Length)
            {
                targets.Add(localTarget);
                offset += 2;
                continue;
            }
        }
        return targets;
    }

    private static bool TryReadImmediate14(
        ReadOnlySpan<byte> bytes,
        int offset,
        out int value,
        out int next)
    {
        value = 0;
        next = offset;
        if (offset + 2 > bytes.Length || bytes[offset] >= 0x80)
            return false;
        value = ReadBigEndianUInt16(bytes, offset);
        next = offset + 2;
        return true;
    }

    private static ushort ReadBigEndianUInt16(ReadOnlySpan<byte> bytes, int offset) =>
        BinaryPrimitives.ReadUInt16BigEndian(bytes.Slice(offset, 2));

    private sealed record UseTrigger(int ObjectId, int FileId, int Target);
    private sealed record LocalCall(int Offset, int Target, bool IncludeContent, int? EndOverride);
    private sealed record MenuTarget(int Target, string Label);
    private sealed record FunctionText(int Start, PageGroup Group, IReadOnlyList<LocalCall> Calls);
    private sealed record IfCompareBranch(int Offset, int BodyOffset, int MismatchTarget);
    private sealed record ExtractionResult(IReadOnlyList<string> Pages);
    private sealed record PageGroup(IReadOnlyList<string> Pages, bool BookControl);
    private sealed record TextEvent(int Offset, TextEventKind Kind, string? Text);

    private enum TextEventKind
    {
        Text,
        NewLine,
        PageBreak,
        PageEnd,
    }
}
