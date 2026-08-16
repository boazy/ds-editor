namespace DarkSunSaveEditor.Services;

public sealed class AtomicFileWriter
{
    public IReadOnlyList<string> Write(IReadOnlyDictionary<string, byte[]> replacements)
    {
        var distinct = replacements
            .GroupBy(pair => Path.GetFullPath(pair.Key), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.Last().Value, StringComparer.OrdinalIgnoreCase);
        var timestamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
        var prepared = new List<PreparedWrite>(distinct.Count);

        try
        {
            foreach (var (path, bytes) in distinct)
            {
                if (!File.Exists(path))
                    throw new FileNotFoundException("Refusing to create a new save file during an edit.", path);

                var backup = UniqueBackupPath(path, timestamp);
                File.Copy(path, backup, overwrite: false);
                var temporary = Path.Combine(
                    Path.GetDirectoryName(path)!,
                    $".{Path.GetFileName(path)}.{Guid.NewGuid():N}.tmp");
                using (var stream = new FileStream(
                           temporary,
                           FileMode.CreateNew,
                           FileAccess.Write,
                           FileShare.None,
                           64 * 1024,
                           FileOptions.WriteThrough))
                {
                    stream.Write(bytes);
                    stream.Flush(flushToDisk: true);
                }
                prepared.Add(new PreparedWrite(path, backup, temporary));
            }

            var committed = new List<PreparedWrite>();
            try
            {
                foreach (var write in prepared)
                {
                    File.Move(write.TemporaryPath, write.TargetPath, overwrite: true);
                    committed.Add(write);
                }
            }
            catch
            {
                foreach (var write in committed.AsEnumerable().Reverse())
                    File.Copy(write.BackupPath, write.TargetPath, overwrite: true);
                throw;
            }

            return prepared.Select(write => write.BackupPath).ToArray();
        }
        finally
        {
            foreach (var write in prepared)
            {
                if (File.Exists(write.TemporaryPath))
                    File.Delete(write.TemporaryPath);
            }
        }
    }

    private static string UniqueBackupPath(string path, string timestamp)
    {
        var candidate = $"{path}.bak.{timestamp}";
        for (var suffix = 1; File.Exists(candidate); suffix++)
            candidate = $"{path}.bak.{timestamp}.{suffix}";
        return candidate;
    }

    private sealed record PreparedWrite(string TargetPath, string BackupPath, string TemporaryPath);
}
