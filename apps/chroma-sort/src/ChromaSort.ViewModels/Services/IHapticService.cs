namespace ChromaSort.ViewModels.Services;

public enum HapticPattern
{
    Select = 0,
    Move = 1,
    TubeComplete = 2,
    InvalidMove = 3,
    LevelComplete = 4,
}

public interface IHapticService
{
    bool IsSupported { get; }
    void Perform(HapticPattern pattern);
}
