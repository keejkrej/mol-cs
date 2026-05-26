using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;

namespace MolCs.App;

public static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        StartupOptions.Parse(args);
        DebugLog.Reset();
        DebugLog.Write($"args=[{string.Join(", ", args)}]");
        WinRT.ComWrappersSupport.InitializeComWrappers();
        Application.Start(p =>
        {
            var context = new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread());
            SynchronizationContext.SetSynchronizationContext(context);
            new App();
        });
    }
}
