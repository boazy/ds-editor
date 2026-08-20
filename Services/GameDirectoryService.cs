using DarkSunSaveEditor.Models;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace DarkSunSaveEditor.Services;

public sealed class GameDirectoryService
{
    private static readonly string[] CommonFiles = ["DSUN.EXE", "RESOURCE.GFF", "GPLDATA.GFF", "CHARSAVE.GFF"];

    public IReadOnlyList<DetectedGameLocation> DiscoverInstalledGames()
    {
        if (OperatingSystem.IsMacOS())
            return DiscoverMacApplications(StandardMacApplicationDirectories());
        if (OperatingSystem.IsWindows())
            return DiscoverWindowsShortcuts(StandardWindowsShortcutDirectories(), ResolveWindowsShortcut);
        return [];
    }

    public IReadOnlyList<DetectedGameLocation> DiscoverMacApplications(
        IEnumerable<string> applicationDirectories)
    {
        ArgumentNullException.ThrowIfNull(applicationDirectories);
        var installs = new List<GameInstall>();
        foreach (var applicationDirectory in ExistingDistinctDirectories(applicationDirectories))
        {
            foreach (var application in EnumerateMacApplicationBundles(applicationDirectory))
            {
                var name = Path.GetFileNameWithoutExtension(application);
                if (!application.EndsWith(".app", StringComparison.OrdinalIgnoreCase) ||
                    !IsDarkSunGameName(name))
                    continue;

                var resources = Path.Combine(application, "Contents", "Resources");
                if (Directory.Exists(resources))
                    installs.AddRange(FindGameInstallations(resources));
            }
        }
        return ToLocations(installs);
    }

    public IReadOnlyList<DetectedGameLocation> DiscoverWindowsShortcuts(
        IEnumerable<string> shortcutDirectories,
        Func<string, string?> shortcutTargetResolver)
    {
        ArgumentNullException.ThrowIfNull(shortcutDirectories);
        ArgumentNullException.ThrowIfNull(shortcutTargetResolver);
        var installs = new List<GameInstall>();
        foreach (var shortcutDirectory in ExistingDistinctDirectories(shortcutDirectories))
        {
            foreach (var shortcut in EnumerateFilesBelow(shortcutDirectory))
            {
                if (!shortcut.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) ||
                    !IsDarkSunGameName(Path.GetFileNameWithoutExtension(shortcut)))
                    continue;

                string? target;
                try
                {
                    target = shortcutTargetResolver(shortcut);
                }
                catch (Exception exception) when (
                    exception is IOException or UnauthorizedAccessException or ArgumentException or
                        InvalidOperationException or COMException or TargetInvocationException)
                {
                    continue;
                }

                if (string.IsNullOrWhiteSpace(target))
                    continue;
                var baseDirectory = Directory.Exists(target)
                    ? target
                    : Path.GetDirectoryName(target);
                if (!string.IsNullOrWhiteSpace(baseDirectory) && Directory.Exists(baseDirectory))
                    installs.AddRange(FindGameInstallations(baseDirectory));
            }
        }
        return ToLocations(installs);
    }

    public GameInstall Detect(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            throw new DirectoryNotFoundException("Choose a Dark Sun game directory or macOS app.");

        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path.Trim()));
        if (!Directory.Exists(root))
            throw new DirectoryNotFoundException($"Directory does not exist: {root}");

        if (root.EndsWith(".app", StringComparison.OrdinalIgnoreCase))
            return DetectMacApplicationBundle(root);
        return DetectGameDirectory(root);
    }

    private static GameInstall DetectMacApplicationBundle(string appBundle)
    {
        var resources = Path.Combine(appBundle, "Contents", "Resources");
        if (!Directory.Exists(resources))
            throw new InvalidDataException($"{appBundle} is not a macOS application bundle with Contents/Resources.");

        var matches = FindGameInstallations(resources).ToArray();
        return matches.Length switch
        {
            1 => matches[0],
            0 => throw new InvalidDataException(
                $"{appBundle} does not contain a complete Dark Sun installation below Contents/Resources."),
            _ => throw new InvalidDataException(
                $"{appBundle} contains multiple Dark Sun installations below Contents/Resources. Select one game directory directly."),
        };
    }

    private static GameInstall DetectGameDirectory(string root) =>
        TryDetectGameDirectory(root) ?? throw CreateNotGameDirectoryException(root);

    private static GameInstall? TryDetectGameDirectory(string root)
    {
        Dictionary<string, string> files;
        try
        {
            files = Directory.EnumerateFiles(root)
                .ToDictionary(file => Path.GetFileName(file), StringComparer.OrdinalIgnoreCase);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
        if (CommonFiles.Any(file => !files.ContainsKey(file)))
            return null;
        if (files.ContainsKey("OBJEX.GFF") && files.ContainsKey("ITEMS.BIN"))
            return new RavagerInstall(Path.GetFullPath(root));
        if (files.ContainsKey("SEGOBJEX.GFF") && files.ContainsKey("CINE.GFF"))
            return new ShatteredLandsInstall(Path.GetFullPath(root));
        return null;
    }

    private static IReadOnlyList<DetectedGameLocation> ToLocations(IEnumerable<GameInstall> installs) =>
        installs
            .Select(install => new DetectedGameLocation(install))
            .GroupBy(location => location.DirectoryPath, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.First())
            .OrderBy(location => location.GameTitle, StringComparer.OrdinalIgnoreCase)
            .ThenBy(location => location.DirectoryPath, StringComparer.OrdinalIgnoreCase)
            .ToArray();

    private static IEnumerable<GameInstall> FindGameInstallations(string baseDirectory)
    {
        var pending = new Stack<string>();
        pending.Push(baseDirectory);
        while (pending.TryPop(out var directory))
        {
            var install = TryDetectGameDirectory(directory);
            if (install is not null)
            {
                yield return install.Value;
                continue;
            }

            foreach (var child in GetDirectories(directory))
            {
                if (!IsReparsePoint(child))
                    pending.Push(child);
            }
        }
    }

    private static IEnumerable<string> EnumerateMacApplicationBundles(string applicationDirectory)
    {
        var pending = new Stack<string>();
        pending.Push(applicationDirectory);
        while (pending.TryPop(out var directory))
        {
            foreach (var child in GetDirectories(directory))
            {
                if (child.EndsWith(".app", StringComparison.OrdinalIgnoreCase))
                {
                    yield return child;
                    continue;
                }
                if (!IsReparsePoint(child))
                    pending.Push(child);
            }
        }
    }

    private static IEnumerable<string> EnumerateFilesBelow(string baseDirectory)
    {
        var pending = new Stack<string>();
        pending.Push(baseDirectory);
        while (pending.TryPop(out var directory))
        {
            foreach (var file in GetFiles(directory))
                yield return file;
            foreach (var child in GetDirectories(directory))
            {
                if (!IsReparsePoint(child))
                    pending.Push(child);
            }
        }
    }

    private static IEnumerable<string> ExistingDistinctDirectories(IEnumerable<string> directories) =>
        directories
            .Where(directory => !string.IsNullOrWhiteSpace(directory))
            .Select(directory => Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory)))
            .Where(Directory.Exists)
            .Distinct(StringComparer.OrdinalIgnoreCase);

    private static string[] GetDirectories(string directory)
    {
        try
        {
            return Directory.GetDirectories(directory);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    private static string[] GetFiles(string directory)
    {
        try
        {
            return Directory.GetFiles(directory);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    private static bool IsReparsePoint(string directory)
    {
        try
        {
            return File.GetAttributes(directory).HasFlag(FileAttributes.ReparsePoint);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return true;
        }
    }

    private static bool IsDarkSunGameName(string name) =>
        name.Contains("Dark Sun", StringComparison.OrdinalIgnoreCase) &&
        (name.Contains("Wake of the Ravager", StringComparison.OrdinalIgnoreCase) ||
         name.Contains("Shattered Lands", StringComparison.OrdinalIgnoreCase));

    private static string[] StandardMacApplicationDirectories()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return
        [
            "/Applications",
            "/System/Applications",
            "/Network/Applications",
            Path.Combine(home, "Applications"),
        ];
    }

    private static string[] StandardWindowsShortcutDirectories() =>
    [
        Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
        Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory),
        Environment.GetFolderPath(Environment.SpecialFolder.StartMenu),
        Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu),
    ];

    [SupportedOSPlatform("windows")]
    private static string? ResolveWindowsShortcut(string shortcutPath)
    {
        object? shell = null;
        object? shortcut = null;
        try
        {
            var shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType is null)
                return null;
            shell = Activator.CreateInstance(shellType);
            shortcut = shellType.InvokeMember(
                "CreateShortcut",
                BindingFlags.InvokeMethod,
                binder: null,
                target: shell,
                args: [shortcutPath]);
            return shortcut?.GetType().InvokeMember(
                "TargetPath",
                BindingFlags.GetProperty,
                binder: null,
                target: shortcut,
                args: null) as string;
        }
        finally
        {
            if (shortcut is not null && Marshal.IsComObject(shortcut))
                Marshal.FinalReleaseComObject(shortcut);
            if (shell is not null && Marshal.IsComObject(shell))
                Marshal.FinalReleaseComObject(shell);
        }
    }

    private static InvalidDataException CreateNotGameDirectoryException(string root)
    {
        var files = Directory.EnumerateFiles(root)
            .ToDictionary(file => Path.GetFileName(file), StringComparer.OrdinalIgnoreCase);
        var missing = CommonFiles.Where(file => !files.ContainsKey(file)).ToArray();
        return missing.Length != 0
            ? new InvalidDataException(
                $"Not a complete Dark Sun installation. Missing: {string.Join(", ", missing)}.")
            : new InvalidDataException(
                "The folder contains Dark Sun data, but it does not match Shattered Lands or Wake of the Ravager.");
    }
}
