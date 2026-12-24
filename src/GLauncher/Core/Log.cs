using System.Text;

namespace GLauncher.Core;

public static class Log
{
    private const long MaxSize = 1024 * 1024;
    private static readonly Lock Gate = new();
    private static string? _path;

    public static void Open(string path)
    {
        lock (Gate)
        {
            if (File.Exists(path) && new FileInfo(path).Length > MaxSize) File.Move(path, path + ".old", true);
            _path = path;
        }
    }

    public static void Write(string message)
    {
        lock (Gate)
        {
            if (_path == null) return;
            try
            {
                File.AppendAllText(_path, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] {message}{Environment.NewLine}",
                    Encoding.UTF8);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // The log is the last resort for reporting; there is nowhere left to report its own failure.
                System.Diagnostics.Debug.WriteLine(e);
            }
        }
    }
}
