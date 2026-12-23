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
            // Verify the packaged picker and all poses without using the user's settings.
            var picker = new CompanionWindow(Companion.Dog) { Opacity = 0 };
            picker.Show();
            foreach (var animal in Enum.GetValues<Companion>())
            {
                var probe = new MainWindow(new SettingsStore { Animal = animal }, smokeTest: true)
                {
                    Opacity = 0
                };
                probe.Show();
                probe.Close();
            }
            Shutdown(0);
            return;
        }

        // One companion per desktop. A second launch just exits quietly.
        _singleInstance = new Mutex(initiallyOwned: true, "Pawse.SingleInstance", out bool isFirst);
        if (!isFirst)
        {
            Shutdown();
            return;
        }

        base.OnStartup(e);
        var settings = SettingsStore.Load();
        if (settings.Animal is null)
        {
            var picker = new CompanionWindow(Companion.Dog);
            if (picker.ShowDialog() != true)
            {
                Shutdown();
                return;
            }
            settings.Animal = picker.Selected;
            settings.Save();
        }
        MainWindow = new MainWindow(settings);
        MainWindow.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _singleInstance?.Dispose();
        base.OnExit(e);
    }
}
