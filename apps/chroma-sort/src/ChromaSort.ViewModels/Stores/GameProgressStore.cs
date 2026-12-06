using System.Text.Json;
using ChromaSort.Core;
using ChromaSort.ViewModels.Services;

namespace ChromaSort.ViewModels;

public sealed class GameProgressStore
{
    public const int DefaultMaxStoredCompletedSeeds = 10_000;

    internal const string KeySavedGame = "chromasort.progress.currentGame";
    internal const string KeyCompletedSeeds = "chromasort.progress.completedSeeds";
    internal const string KeyLastSeed = "chromasort.progress.lastSeed";

    private readonly IPreferencesService _preferences;
    private readonly int _maxStoredCompletedSeeds;
    private readonly HashSet<long> _completedSeeds;

    public GameProgressStore(IPreferencesService preferences)
        : this(preferences, DefaultMaxStoredCompletedSeeds) { }

    internal GameProgressStore(IPreferencesService preferences, int maxStoredCompletedSeeds)
    {
        _preferences = preferences;
        _maxStoredCompletedSeeds = Math.Max(1, maxStoredCompletedSeeds);
        _completedSeeds = LoadCompletedSeeds();
    }

    public bool IsCompleted(long seed) => _completedSeeds.Contains(seed);

    public int CompletedCount => _completedSeeds.Count;

    public void MarkCompleted(long seed)
    {
        if (!_completedSeeds.Add(seed))
        {
            return;
        }

        long[] ordered = _completedSeeds.Order().TakeLast(_maxStoredCompletedSeeds).ToArray();
        if (ordered.Length < _completedSeeds.Count)
        {
            _completedSeeds.Clear();
            foreach (long s in ordered)
            {
                _completedSeeds.Add(s);
            }
        }

        string json = JsonSerializer.Serialize(
            new CompletedSeedsDto(ordered),
            ChromaSortJsonContext.Default.CompletedSeedsDto
        );
        _preferences.SetString(KeyCompletedSeeds, json);
    }

    public void SaveCurrentGame(ChromaSortGameEngine engine)
    {
        _preferences.SetLong(KeyLastSeed, engine.Seed);
        string json = JsonSerializer.Serialize(
            engine.CreateSaveDto(),
            ChromaSortJsonContext.Default.GameSaveDto
        );
        _preferences.SetString(KeySavedGame, json);
    }

    public ChromaSortGameEngine LoadOrCreateInitialGame()
    {
        string? json = _preferences.GetString(KeySavedGame);
        if (!string.IsNullOrWhiteSpace(json))
        {
            try
            {
                GameSaveDto? dto = JsonSerializer.Deserialize(
                    json,
                    ChromaSortJsonContext.Default.GameSaveDto
                );
                ChromaSortGameEngine? restored = ChromaSortGameEngine.TryRestore(dto);
                if (restored is not null)
                {
                    return restored;
                }
            }
            catch (JsonException)
            {
                // Corrupt save falls back cleanly to last valid seed.
            }
        }

        long seed = Math.Clamp(
            _preferences.GetLong(KeyLastSeed, LevelGenerator.MinSeed),
            LevelGenerator.MinSeed,
            LevelGenerator.MaxSeed
        );
        return ChromaSortGameEngine.FromSeed(seed);
    }

    private HashSet<long> LoadCompletedSeeds()
    {
        HashSet<long> result = [];
        string? json = _preferences.GetString(KeyCompletedSeeds);
        if (string.IsNullOrWhiteSpace(json))
        {
            return result;
        }

        try
        {
            CompletedSeedsDto? dto = JsonSerializer.Deserialize(
                json,
                ChromaSortJsonContext.Default.CompletedSeedsDto
            );
            if (dto?.Seeds is not null)
            {
                foreach (long seed in dto.Seeds)
                {
                    if (seed >= LevelGenerator.MinSeed && seed <= LevelGenerator.MaxSeed)
                    {
                        result.Add(seed);
                    }
                }
            }
        }
        catch (JsonException)
        {
            // Ignore malformed history.
        }

        return result;
    }
}
