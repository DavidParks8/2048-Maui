#if IOS || MACCATALYST
using CoreGraphics;
using UIKit;

namespace ChromaSort.Maui.Services;

public static partial class PlatformToolbarIcons
{
    private static byte[]? _lightSettingsPng;
    private static byte[]? _darkSettingsPng;

    public static partial ImageSource? CreateSettingsIcon(bool isDark)
    {
        byte[]? png = isDark
            ? (_darkSettingsPng ??= RenderSystemSymbolPng("gearshape", isDark: true))
            : (_lightSettingsPng ??= RenderSystemSymbolPng("gearshape", isDark: false));

        return png is not null ? ImageSource.FromStream(() => new MemoryStream(png)) : null;
    }

    private static byte[]? RenderSystemSymbolPng(string symbolName, bool isDark)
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
        using UIGraphicsImageRendererFormat format = UIGraphicsImageRendererFormat.DefaultFormat;
        format.Opaque = false;

        using UIGraphicsImageRenderer renderer = new(template.Size, format);
        using UIImage tinted = renderer.CreateImage(_ =>
        {
            (isDark ? UIColor.White : UIColor.Black).SetColor();
            template.Draw(new CGRect(0, 0, template.Size.Width, template.Size.Height));
        });

        using Foundation.NSData? data = tinted.AsPNG();
        return data?.ToArray();
    }
}
#endif
