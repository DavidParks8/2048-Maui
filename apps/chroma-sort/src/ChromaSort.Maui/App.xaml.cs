using ChromaSort.ViewModels;

namespace ChromaSort.Maui;

public partial class App : Application
{
    public App(SettingsStore settingsStore)
    {
        InitializeComponent();
        settingsStore.ApplyCurrentTheme();
    }

    protected override Window CreateWindow(IActivationState? activationState) =>
        new(new AppShell()) { MinimumWidth = 320, MinimumHeight = 320 };
}
