using CoreGraphics;
using UIKit;

namespace ChromaSort.Maui.Services;

public static partial class PlatformToolbarIcons
{
    public static partial ImageSource? CreateSettingsIcon(bool isDark) =>
        FromSystemSymbol("gearshape", isDark);

    private static ImageSource? FromSystemSymbol(string symbolName, bool isDark)
    {
        using UIImageSymbolConfiguration config = UIImageSymbolConfiguration.Create(
            pointSize: 17,
            weight: UIImageSymbolWeight.Medium
        );
        using UIImage? raw = UIImage.GetSystemImage(symbolName, config);
        if (raw is null || raw.Size.Width <= 0 || raw.Size.Height <= 0)
        {
            return null;
        }

        using UIImage template = raw.ImageWithRenderingMode(UIImageRenderingMode.AlwaysTemplate);
        UIGraphicsImageRendererFormat format = UIGraphicsImageRendererFormat.DefaultFormat;
        format.Opaque = false;

        UIGraphicsImageRenderer renderer = new(template.Size, format);
        using UIImage tinted = renderer.CreateImage(_ =>
        {
            (isDark ? UIColor.White : UIColor.Black).SetColor();
            template.Draw(new CGRect(0, 0, template.Size.Width, template.Size.Height));
        });

        using Foundation.NSData? data = tinted.AsPNG();
        if (data is null)
        {
            return null;
        }

        byte[] bytes = data.ToArray();
        return ImageSource.FromStream(() => new MemoryStream(bytes));
    }
}
