using System.Buffers.Binary;
using System.Text;
using DarkSunSaveEditor.Models;

namespace DarkSunSaveEditor.Services;

internal static class GplReadableItemExtractor
{
    private const byte UseTriggerOpcode = 0x6d;
    private const byte IfCompareOpcode = 0x27;
    private const byte LocalSubOpcode = 0x13;
    private const byte LocalReturnOpcode = 0x15;
    private const byte GlobalReturnOpcode = 0x19;
    private const byte ExitGplOpcode = 0x31;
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
                    !distinctTargets.TryGetValue(trigger.FileId, out var targets))
                    continue;
                var end = targets.FirstOrDefault(target => target > trigger.Target);
                if (end == 0)
                    end = bytes.Length;
                var start = trigger.Target;
                if (objectsPerTarget.GetValueOrDefault((trigger.FileId, trigger.Target)) > 1 &&
                    TryResolveObjectBranch(bytes, start, end, candidate.ResourceId, out var branchStart))
                    start = branchStart;

                var extraction = ExtractPages(bytes, start, end, trigger.FileId);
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
        int rootEnd,
        int fileId)
    {
        var reachable = new HashSet<int>();
        var pending = new Stack<(int Start, int? End)>();
        var functions = new List<FunctionText>();
        pending.Push((start, rootEnd));
        while (pending.TryPop(out var next))
        {
            var functionStart = next.Start;
            if (!reachable.Add(functionStart))
                continue;
            var structuralEnd = next.End ?? bytes.Length;
            var events = ScanInstructionSequence(bytes, functionStart, structuralEnd, fileId, out var localCalls);
            var group = BuildFunctionPages(bytes, functionStart, structuralEnd, events);
            functions.Add(new FunctionText(functionStart, group, localCalls));
            var siblingStarts = localCalls
                .Select(call => call.Target)
                .Distinct()
                .Order()
                .ToArray();
            foreach (var call in localCalls)
            {
                var nextSibling = siblingStarts
                    .Where(siblingStart => siblingStart > call.Target)
                    .Select(siblingStart => (int?)siblingStart)
                    .FirstOrDefault();
                pending.Push((
                    call.Target,
                    call.EndOverride ?? nextSibling ?? FindLocalFunctionEnd(bytes, call.Target) ?? bytes.Length));
            }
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
        HashSet<int> selectedStarts = presentationFunctions.Count != 0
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

    private static IReadOnlyList<TextEvent> ScanInstructionSequence(
        ReadOnlySpan<byte> bytes,
        int start,
        int end,
        int fileId,
        out List<LocalCall> localCalls)
    {
        var events = new List<TextEvent>();
        localCalls = [];
        var continuationTargets = new HashSet<int>();
        for (var offset = start; offset < end;)
        {
            if (TryReadPrint(bytes, offset, end, out var textEvent, out var printLength))
            {
                if (textEvent is not null)
                    events.Add(textEvent);
                offset += printLength;
                continue;
            }
            if (bytes[offset] == PrintNewLineOpcode)
            {
                events.Add(new TextEvent(offset, TextEventKind.NewLine, null));
                offset++;
                continue;
            }
            if (bytes[offset] == MenuOpcode &&
                TryReadMenuTargets(bytes, offset, end, out var menuTargets, out var menuLength))
            {
                foreach (var menuTarget in menuTargets.Where(target => IsReadableMenuOption(target.Label)))
                    localCalls.Add(new LocalCall(offset, menuTarget.Target, true, end));
                offset += menuLength;
                continue;
            }
            if (bytes[offset] == GlobalSubOpcode &&
                TryReadGlobalSub(bytes, offset, fileId, out var globalTarget, out var globalLength))
            {
                localCalls.Add(new LocalCall(offset, globalTarget, false, null));
                offset += globalLength;
                continue;
            }
            if (bytes[offset] == LocalSubOpcode &&
                TryReadImmediate14(bytes, offset + 1, out var localTarget, out _))
            {
                localCalls.Add(new LocalCall(offset, localTarget, false, null));
                var helperEvent = ClassifyLocalHelper(bytes, offset, localTarget);
                if (helperEvent is not null)
                    events.Add(helperEvent);
                offset += 3;
                continue;
            }
            if (bytes[offset] is LocalReturnOpcode or GlobalReturnOpcode)
            {
                if (continuationTargets.Any(target => target > offset))
                {
                    offset++;
                    continue;
                }
                break;
            }
            if (bytes[offset] is 0x00 or ExitGplOpcode)
                break;
            if (!TrySkipGplInstruction(bytes, offset, out var instructionLength))
                break;
            if (bytes[offset] == 0x3e &&
                TryReadImmediate14(bytes, offset + 1, out var continuationTarget, out _) &&
                continuationTarget > offset && continuationTarget < end)
                continuationTargets.Add(continuationTarget);
            offset += instructionLength;
        }
        return events;
    }
    private static bool TryReadGlobalSub(
        ReadOnlySpan<byte> bytes,
        int offset,
        int currentFileId,
        out int target,
        out int consumed)
    {
        target = 0;
        consumed = 0;
        if (offset >= bytes.Length || bytes[offset] != GlobalSubOpcode ||
            !TryReadImmediate14(bytes, offset + 1, out target, out var cursor) ||
            !TryReadImmediate14(bytes, cursor, out var fileId, out var next) ||
            fileId != currentFileId)
            return false;
        consumed = next - offset;
        return true;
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

    private static int? FindLocalFunctionEnd(ReadOnlySpan<byte> bytes, int start)
    {
        for (var offset = start; offset < bytes.Length;)
        {
            if (bytes[offset] is 0x00 or LocalReturnOpcode or GlobalReturnOpcode or ExitGplOpcode)
                return offset + 1;
            if (TryReadPrint(bytes, offset, bytes.Length, out _, out var printLength))
            {
                offset += printLength;
                continue;
            }
            if (TryReadMenuTargets(bytes, offset, bytes.Length, out _, out var menuLength))
            {
                offset += menuLength;
                continue;
            }
            if (!TrySkipGplInstruction(bytes, offset, out var instructionLength))
                return null;
            offset += instructionLength;
        }
        return null;
    }

    private static bool TrySkipGplInstruction(
        ReadOnlySpan<byte> bytes,
        int offset,
        out int consumed)
    {
        consumed = 0;
        if (offset >= bytes.Length)
            return false;
        if (bytes[offset] == 0x16)
            return TrySkipLoadVariable(bytes, offset, out consumed);

        var parameterCount = bytes[offset] switch
        {
            0x01 or 0x0a or 0x0b or 0x11 or 0x14 or 0x1a or 0x20 or 0x21 or 0x2d or 0x32 or
                0x37 or 0x3a or 0x41 or 0x49 or 0x5a or 0x76 or 0x77 or 0x78 or 0x79 or
                0x7a or 0x7b or 0x7c or 0x7d or 0x7e or 0x7f or 0x80 => 2,
            0x02 or 0x03 or 0x04 or 0x05 or 0x06 or 0x07 or 0x08 or 0x09 or 0x0c or
                0x0f or 0x12 or 0x13 or 0x17 or 0x18 or 0x1d or 0x1e or 0x1f or 0x24 or
                0x29 or 0x30 or 0x34 or 0x36 or 0x3d or 0x3e or 0x3f or 0x42 or 0x43 or
                0x44 or 0x50 or 0x52 or 0x54 or 0x5d or 0x5f or 0x62 or 0x63 or 0x64 => 1,
            0x0e or 0x2a or 0x2b or 0x35 or 0x38 or 0x51 or 0x61 or 0x67 => 0,
            0x10 => 3,
            0x1b or 0x1c or 0x22 or 0x39 or 0x5c => 4,
            0x25 => 6,
            0x2f or 0x3c or 0x59 or 0x65 or 0x66 or 0x6c or 0x6d or 0x6e or 0x6f => 3,
            0x27 => 2,
            0x5e or 0x68 or 0x69 => 5,
            0x6a or 0x6b => 7,
            0x70 => 4,
            _ => -1,
        };
        if (parameterCount < 0)
            return false;

        var cursor = offset + 1;
        for (var index = 0; index < parameterCount; index++)
        {
            if (!TrySkipSimpleExpression(bytes, cursor, bytes.Length, out var parameterLength))
                return false;
            cursor += parameterLength;
        }
        consumed = cursor - offset;
        return true;
    }

    private static bool TrySkipLoadVariable(
        ReadOnlySpan<byte> bytes,
        int offset,
        out int consumed)
    {
        consumed = 0;
        if (!TrySkipSimpleExpression(bytes, offset + 1, bytes.Length, out var valueLength))
            return false;
        var cursor = offset + 1 + valueLength;
        if (cursor >= bytes.Length)
            return false;
        var type = bytes[cursor++] & 0x7f;
        var extended = (type & 0x40) != 0;
        type &= 0x3f;
        if (type >= 0x10)
        {
            if (cursor + 3 > bytes.Length)
                return false;
            cursor += 3 + bytes[cursor + 2];
        }
        else
        {
            cursor += extended ? 2 : 1;
        }
        if (cursor > bytes.Length)
            return false;
        consumed = cursor - offset;
        return true;
    }

    private static TextEvent? ClassifyLocalHelper(
        ReadOnlySpan<byte> bytes,
        int callOffset,
        int target)
    {
        if (target < 0 || target >= bytes.Length)
            return null;
        var end = FindLocalFunctionEnd(bytes, target);
        if (end is null)
            return null;
        var placeholder = TryReadPronounHelper(bytes, target, end.Value);
        if (placeholder is not null)
            return new TextEvent(callOffset, TextEventKind.Text, placeholder);
        return ContainsBookControl(bytes, target, end.Value)
            ? new TextEvent(callOffset, TextEventKind.Text, "BOOK")
            : null;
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
        out int consumed) =>
        TrySkipExpression(bytes, offset, end, 0, out consumed);

    private static bool TrySkipExpression(
        ReadOnlySpan<byte> bytes,
        int offset,
        int end,
        int depth,
        out int consumed)
    {
        consumed = 0;
        if (!TrySkipExpressionValue(bytes, offset, end, depth, out var valueLength))
            return false;
        var cursor = offset + valueLength;
        while (cursor < end && bytes[cursor] is > 0xd0 and <= 0xdf)
        {
            if (!TrySkipExpressionValue(bytes, cursor + 1, end, depth, out valueLength))
                return false;
            cursor += 1 + valueLength;
        }
        consumed = cursor - offset;
        return true;
    }

    private static bool TrySkipExpressionValue(
        ReadOnlySpan<byte> bytes,
        int offset,
        int end,
        int depth,
        out int consumed)
    {
        consumed = 0;
        if (offset >= end || depth > 4)
            return false;
        var tag = bytes[offset];
        if (tag < 0x80)
        {
            consumed = offset + 2 <= end ? 2 : 0;
            return consumed != 0;
        }
        if (tag == 0xe2)
        {
            if (!TrySkipExpression(bytes, offset + 1, end, depth + 1, out var innerLength))
                return false;
            var close = offset + 1 + innerLength;
            if (close >= end || bytes[close] != 0xe1)
                return false;
            consumed = innerLength + 2;
            return true;
        }
        var extended = tag < 0xd0 && (tag & 0x40) != 0;
        var dispatch = extended ? (byte)(tag & ~0x40) : tag;
        var variableTag = dispatch & 0x7f;
        if (variableTag is >= 1 and <= 10 or 13 or 14)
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
        switch (dispatch)
        {
            case 0x8b:
                consumed = 5;
                break;
            case 0x8c:
                if (offset + 1 >= end ||
                    !TrySkipGplInstruction(bytes, offset + 1, out var innerLength))
                    return false;
                consumed = 1 + innerLength;
                break;
            case 0x8f:
                consumed = 2;
                break;
            case 0x91:
                consumed = 3;
                break;
            case 0x92:
                if (offset + 1 >= end)
                    return false;
                if (bytes[offset + 1] == ActiveCharacterMarker)
                    consumed = 2;
                else if (bytes[offset + 1] == CompressedStringMarker &&
                         TryDecodeCompressed(bytes, offset + 2, end, out _, out var stringLength))
                    consumed = 2 + stringLength;
                else
                    return false;
                break;
            default:
                return false;
        }
        return offset + consumed <= end;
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
        for (var offset = start; offset < end;)
        {
            if (TryReadPrint(bytes, offset, end, out _, out var printLength))
            {
                offset += printLength;
                continue;
            }
            if (TryReadIfCompare(bytes, offset, end, out var branch))
                branches.Add(branch);
            if (!TrySkipGplInstruction(bytes, offset, out var instructionLength))
                break;
            offset += instructionLength;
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
