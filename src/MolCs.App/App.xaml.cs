using Microsoft.UI.Xaml;

namespace MolCs.App;

public class App : Application
{
    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        _window = new MainWindow();
        _window.Activate();
    }

    private Window? _window;
}
