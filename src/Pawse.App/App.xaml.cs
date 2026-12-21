using System.Windows;

namespace Pawse.App;

public partial class App : Application
{
    private Mutex? _singleInstance;

    protected override void OnStartup(StartupEventArgs e)
    {
        if (e.Args.Contains("--smoke-test"))
        {
            base.OnStartup(e);
            // Exercise native WPF window creation without starting a focus session.
            var probe = new MainWindow(smokeTest: true) { Opacity = 0 };
            probe.Loaded += (_, _) => Dispatcher.InvokeAsync(() => Shutdown(0));
            probe.Show();
            return;
        }

        // One dog per desktop. A second launch just exits quietly.
        _singleInstance = new Mutex(initiallyOwned: true, "Pawse.SingleInstance", out bool isFirst);
        if (!isFirst)
        {
            Shutdown();
            return;
        }

        base.OnStartup(e);
        new MainWindow().Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _singleInstance?.Dispose();
        base.OnExit(e);
    }
}
