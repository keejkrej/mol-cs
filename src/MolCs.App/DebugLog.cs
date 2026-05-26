namespace MolCs.App;

internal static class DebugLog
{
    private static readonly string LogPath = Path.Combine(AppContext.BaseDirectory, "molcs-debug.log");
    private static readonly object Gate = new();

    public static void Write(string message)
    {
        var line = $"{DateTime.Now:O} {message}{Environment.NewLine}";
        lock (Gate)
        {
            File.AppendAllText(LogPath, line);
        }
    }

    public static void Reset()
    {
        lock (Gate)
        {
            File.WriteAllText(LogPath, $"{DateTime.Now:O} session start{Environment.NewLine}");
        }
    }
}
