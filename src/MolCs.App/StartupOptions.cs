namespace MolCs.App;

internal static class StartupOptions
{
    public static string? AutoLoadPath { get; private set; }

    public static void Parse(string[] args)
    {
        for (var i = 0; i < args.Length; i++)
        {
            if (args[i] is "--load" or "-l" && i + 1 < args.Length)
            {
                AutoLoadPath = args[++i];
            }
        }
    }

    public static string? ResolveAutoLoadPath()
    {
        if (AutoLoadPath is null)
        {
            return null;
        }

        if (Path.IsPathRooted(AutoLoadPath) && File.Exists(AutoLoadPath))
        {
            return AutoLoadPath;
        }

        var candidates = new[]
        {
            Path.Combine(AppContext.BaseDirectory, AutoLoadPath),
            Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", AutoLoadPath)),
            Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", AutoLoadPath))
        };

        return candidates.FirstOrDefault(File.Exists);
    }
}
