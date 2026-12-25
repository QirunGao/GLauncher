using System.Text;

namespace GLauncher.Core;

/// <summary>Files that the launcher, the elevated helper and GUnlocker read and replace concurrently.</summary>
internal static class SharedFile
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(3);

    public static string Read(string path) => Retry(() =>
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(stream, new UTF8Encoding(false, true));
        return reader.ReadToEnd();
    });

    /// <summary>Replaces the whole file, so that readers never see a partly written one.</summary>
    public static void Write(string path, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporary = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllText(temporary, text, new UTF8Encoding(false));
            Retry(() =>
            {
                File.Move(temporary, path, true);
                return true;
            });
        }
        finally
        {
            File.Delete(temporary);
        }
    }

    /// <summary>Serializes read-modify-write cycles. A lock file is used because a mutex created by the elevated
    /// helper cannot be opened by the launcher.</summary>
    public static IDisposable Lock(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        return Retry(() => new FileStream(path + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None));
    }

    /// <summary>Whether the error can come from another process that uses the file at the moment.</summary>
    private static bool IsTemporary(Exception e) =>
        e is UnauthorizedAccessException or
            (IOException and not (FileNotFoundException or DirectoryNotFoundException));

    private static T Retry<T>(Func<T> action)
    {
        var start = Environment.TickCount64;
        while (true)
        {
            try
            {
                return action();
            }
            catch (Exception e) when (IsTemporary(e) &&
                                      Environment.TickCount64 - start < Timeout.TotalMilliseconds)
            {
                Thread.Sleep(20);
            }
        }
    }
}
