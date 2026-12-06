#if __MACCATALYST__
using Foundation;

[Register("AppDelegate")]
public class AppDelegate : MauiUIApplicationDelegate
{
    protected override MauiApp CreateMauiApp() => ChromaSort.Maui.MauiProgram.CreateMauiApp();
}
#endif
