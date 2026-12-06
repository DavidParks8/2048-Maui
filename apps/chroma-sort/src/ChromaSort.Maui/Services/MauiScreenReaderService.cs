using ChromaSort.ViewModels.Services;
using Microsoft.Extensions.Logging;

namespace ChromaSort.Maui.Services;

public sealed partial class MauiScreenReaderService(ILogger<MauiScreenReaderService> logger)
    : IScreenReaderService
{
    public void Announce(string message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return;
        }

        if (MainThread.IsMainThread)
        {
            AnnounceCore(message);
        }
        else
        {
            MainThread.BeginInvokeOnMainThread(() => AnnounceCore(message));
        }
    }

    private void AnnounceCore(string message)
    {
        try
        {
            SemanticScreenReader.Announce(message);
        }
        catch (Exception ex)
        {
            LogAnnounceFailed(logger, ex, message);
        }
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Failed to announce message to screen reader: {Message}"
    )]
    private static partial void LogAnnounceFailed(ILogger logger, Exception ex, string message);
}
