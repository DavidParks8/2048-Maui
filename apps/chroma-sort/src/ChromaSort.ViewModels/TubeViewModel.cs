using ChromaSort.Core;

namespace ChromaSort.ViewModels;

public sealed class TubeViewModel
{
    public int Index { get; }

    public int DisplayNumber => Index + 1;

    public Tube State { get; private set; }

    public int HiddenCount { get; private set; }

    public int ExposedTopRunLength =>
        State.IsEmpty ? 0 : Math.Min(State.TopRunLength, State.Count - HiddenCount);

    public bool IsSelected { get; private set; }

    public bool IsComplete { get; private set; }

    public bool IsHintSource { get; private set; }

    public bool IsHintDestination { get; private set; }

    public string SemanticDescription { get; private set; } = string.Empty;

    public string SemanticHint { get; private set; } = string.Empty;

    internal string CachedBaseDescription { get; set; } = string.Empty;

    internal bool HasCachedBaseDescription { get; set; }

    /// <summary>
    /// Raised once after a complete presentation batch update so UI views repaint
    /// at most once per user interaction instead of once per property.
    /// </summary>
    public event EventHandler<bool>? PresentationUpdated;

    public TubeViewModel(int index, Tube initialState, int initialHiddenCount = 0)
    {
        Index = index;
        State = initialState;
        HiddenCount = initialHiddenCount;
        IsComplete = initialState.IsComplete && initialHiddenCount == 0;
    }

    internal void ApplyPresentation(
        Tube state,
        int hiddenCount,
        bool isSelected,
        bool isHintSource,
        bool isHintDestination,
        string semanticDescription,
        string semanticHint,
        bool forceVisualRefresh = false
    )
    {
        bool selectionChanged = IsSelected != isSelected;
        bool isComplete = state.IsComplete && hiddenCount == 0;

        bool visualChanged =
            forceVisualRefresh
            || State != state
            || HiddenCount != hiddenCount
            || selectionChanged
            || IsComplete != isComplete
            || IsHintSource != isHintSource
            || IsHintDestination != isHintDestination
            || !string.Equals(SemanticDescription, semanticDescription, StringComparison.Ordinal)
            || !string.Equals(SemanticHint, semanticHint, StringComparison.Ordinal);

        if (!visualChanged)
        {
            return;
        }

        State = state;
        HiddenCount = hiddenCount;
        IsSelected = isSelected;
        IsComplete = isComplete;
        IsHintSource = isHintSource;
        IsHintDestination = isHintDestination;
        SemanticDescription = semanticDescription;
        SemanticHint = semanticHint;

        PresentationUpdated?.Invoke(this, selectionChanged);
    }
}
