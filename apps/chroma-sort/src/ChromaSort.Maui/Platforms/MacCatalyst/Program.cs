#if __MACCATALYST__
using System.Diagnostics.CodeAnalysis;
using UIKit;

public class Program
{
    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(ChromaSort.Maui.SceneDelegate))]
    static void Main(string[] args)
    {
        UIApplication.Main(args, null, typeof(AppDelegate));
    }
}
#endif
