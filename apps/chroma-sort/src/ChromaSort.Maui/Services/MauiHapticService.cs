using ChromaSort.ViewModels.Services;

namespace ChromaSort.Maui.Services;

public sealed class MauiHapticService : IHapticService
{
    public bool IsSupported => HapticFeedback.Default.IsSupported;

    public void Perform(HapticPattern pattern)
    {
        if (!IsSupported)
        {
            return;
        }

        HapticFeedbackType feedback = pattern switch
        {
            HapticPattern.LevelComplete or HapticPattern.TubeComplete =>
                HapticFeedbackType.LongPress,
            _ => HapticFeedbackType.Click,
        };

        try
        {
            HapticFeedback.Default.Perform(feedback);
        }
        catch
        {
            // Ignore platform haptic availability failures.
        }
    }
}
