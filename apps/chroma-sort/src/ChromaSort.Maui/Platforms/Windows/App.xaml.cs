using Microsoft.UI.Xaml;

namespace ChromaSort.Maui.WinUI;

public partial class App : MauiWinUIApplication
{
    public App()
    {
        this.InitializeComponent();
    }

    protected override MauiApp CreateMauiApp() => ChromaSort.Maui.MauiProgram.CreateMauiApp();
}
