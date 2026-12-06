using ChromaSort.ViewModels;

namespace ChromaSort.Maui;

public partial class App : Application
{
    public IServiceProvider Services { get; }

    public App(IServiceProvider services, SettingsStore settingsStore)
    {
        InitializeComponent();
        Services = services;
        settingsStore.ApplyCurrentTheme();
    }

    protected override Window CreateWindow(IActivationState? activationState) =>
        new(new AppShell()) { MinimumWidth = 320, MinimumHeight = 320 };
}
