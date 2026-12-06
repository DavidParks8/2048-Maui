using ChromaSort.Core;
using CommunityToolkit.Mvvm.ComponentModel;

namespace ChromaSort.ViewModels;

public sealed partial class TubeViewModel : ObservableObject
{
    public int Index { get; }

    public int DisplayNumber => Index + 1;

    public Tube State { get; private set; }

    public bool IsSelected { get; private set; }

    public bool IsComplete { get; private set; }

    public bool IsHintSource { get; private set; }

    public bool IsHintDestination { get; private set; }

    public bool IsValidTarget { get; private set; }

    public string SemanticDescription { get; private set; } = string.Empty;

    public string SemanticHint { get; private set; } = string.Empty;

    internal string CachedBaseDescription { get; set; } = string.Empty;

    internal bool HasCachedBaseDescription { get; set; }

    /// <summary>
    /// Raised once after a complete presentation batch update so UI views repaint
    /// at most once per user interaction instead of once per property.
    /// </summary>
    public event EventHandler<bool>? PresentationUpdated;

    public TubeViewModel(int index, Tube initialState)
    {
        Index = index;
        State = initialState;
        IsComplete = initialState.IsComplete;
    }

    internal void ApplyPresentation(
        Tube state,
        bool isSelected,
        bool isHintSource,
        bool isHintDestination,
        bool isValidTarget,
        string semanticDescription,
        string semanticHint,
        bool forceVisualRefresh = false
    )
    {
        bool selectionChanged = IsSelected != isSelected;
        bool isComplete = state.IsComplete;

        bool visualChanged =
            forceVisualRefresh
            || State != state
            || selectionChanged
            || IsComplete != isComplete
            || IsHintSource != isHintSource
            || IsHintDestination != isHintDestination
            || IsValidTarget != isValidTarget
            || !string.Equals(SemanticDescription, semanticDescription, StringComparison.Ordinal)
            || !string.Equals(SemanticHint, semanticHint, StringComparison.Ordinal);

        if (!visualChanged)
        {
            return;
        }

        State = state;
        IsSelected = isSelected;
        IsComplete = isComplete;
        IsHintSource = isHintSource;
        IsHintDestination = isHintDestination;
        IsValidTarget = isValidTarget;
        SemanticDescription = semanticDescription;
        SemanticHint = semanticHint;

        PresentationUpdated?.Invoke(this, selectionChanged);
    }
}
