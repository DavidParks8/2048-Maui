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
    internal const string KeyMaxUnlockedLevel = "chromasort.progress.maxUnlockedLevel";

    private readonly IPreferencesService _preferences;
    private readonly int _maxStoredCompletedSeeds;
    private readonly Dictionary<long, int> _completedBestMoves;
    private long _maxUnlockedLevel;

    public GameProgressStore(IPreferencesService preferences)
        : this(preferences, DefaultMaxStoredCompletedSeeds) { }

    internal GameProgressStore(IPreferencesService preferences, int maxStoredCompletedSeeds)
    {
        _preferences = preferences;
        _maxStoredCompletedSeeds = Math.Max(1, maxStoredCompletedSeeds);
        _completedBestMoves = LoadCompletedLevels();
        _maxUnlockedLevel = ComputeInitialMaxUnlockedLevel();
    }

    public bool IsCompleted(long seed) => _completedBestMoves.ContainsKey(seed);

    public long GetMaxUnlockedLevel() => _maxUnlockedLevel;

    public bool IsUnlocked(long seed) =>
        seed >= LevelGenerator.MinSeed && seed <= _maxUnlockedLevel;

    public int? GetBestMoves(long seed) =>
        _completedBestMoves.TryGetValue(seed, out int moves) && moves > 0 ? moves : null;

    public int CompletedCount => _completedBestMoves.Count;

    public int Version { get; private set; }

    public void MarkCompleted(long seed, int moves = 0)
    {
        bool unlockedAdvanced = AdvanceMaxUnlockedIfEligible(seed);

        int sanitizedMoves = Math.Max(0, moves);
        if (_completedBestMoves.TryGetValue(seed, out int existing))
        {
            // Only update when we learn a move count for a legacy record or beat the previous best.
            if (sanitizedMoves <= 0 || (existing > 0 && sanitizedMoves >= existing))
            {
                if (unlockedAdvanced)
                {
                    _preferences.SetLong(KeyMaxUnlockedLevel, _maxUnlockedLevel);
                    Version++;
                }

                return;
            }
        }

        _completedBestMoves[seed] = sanitizedMoves;
        AdvanceMaxUnlockedIfEligible(seed);
        _preferences.SetLong(KeyMaxUnlockedLevel, _maxUnlockedLevel);
        Version++;

        long[] orderedSeeds = _completedBestMoves
            .Keys.Order()
            .TakeLast(_maxStoredCompletedSeeds)
            .ToArray();

        if (orderedSeeds.Length < _completedBestMoves.Count)
        {
            Dictionary<long, int> trimmed = new(orderedSeeds.Length);
            foreach (long s in orderedSeeds)
            {
                trimmed[s] = _completedBestMoves[s];
            }

            _completedBestMoves.Clear();
            foreach (KeyValuePair<long, int> entry in trimmed)
            {
                _completedBestMoves[entry.Key] = entry.Value;
            }
        }

        CompletedLevelDto[] levels = new CompletedLevelDto[orderedSeeds.Length];
        for (int i = 0; i < orderedSeeds.Length; i++)
        {
            long s = orderedSeeds[i];
            levels[i] = new CompletedLevelDto(s, _completedBestMoves[s]);
        }

        string json = JsonSerializer.Serialize(
            new CompletedSeedsDto(orderedSeeds, levels),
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
                    if (restored.IsWon)
                    {
                        MarkCompleted(restored.Seed, restored.MoveCount);
                    }

                    if (IsUnlocked(restored.Seed))
                    {
                        return restored;
                    }
                }
            }
            catch (JsonException)
            {
                // Corrupt save falls back cleanly to highest unlocked level.
            }
        }

        long maxUnlocked = GetMaxUnlockedLevel();
        long seed = Math.Clamp(
            _preferences.GetLong(KeyLastSeed, LevelGenerator.MinSeed),
            LevelGenerator.MinSeed,
            maxUnlocked
        );
        return ChromaSortGameEngine.FromSeed(seed);
    }

    private long ComputeInitialMaxUnlockedLevel()
    {
        long stored = Math.Clamp(
            _preferences.GetLong(KeyMaxUnlockedLevel, LevelGenerator.MinSeed),
            LevelGenerator.MinSeed,
            LevelGenerator.MaxSeed
        );
        long level = stored;
        while (level < LevelGenerator.MaxSeed && _completedBestMoves.ContainsKey(level))
        {
            level++;
        }

        return level;
    }

    private bool AdvanceMaxUnlockedIfEligible(long completedSeed)
    {
        if (completedSeed != _maxUnlockedLevel || _maxUnlockedLevel >= LevelGenerator.MaxSeed)
        {
            return false;
        }

        long next = _maxUnlockedLevel + 1;
        while (next < LevelGenerator.MaxSeed && _completedBestMoves.ContainsKey(next))
        {
            next++;
        }

        _maxUnlockedLevel = next;
        return true;
    }

    private Dictionary<long, int> LoadCompletedLevels()
    {
        Dictionary<long, int> result = [];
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
                        result.TryAdd(seed, 0);
                    }
                }
            }

            if (dto?.Levels is not null)
            {
                foreach (CompletedLevelDto? level in dto.Levels)
                {
                    if (
                        level is not null
                        && level.Seed >= LevelGenerator.MinSeed
                        && level.Seed <= LevelGenerator.MaxSeed
                    )
                    {
                        int moves = Math.Max(0, level.BestMoves);
                        if (
                            !result.TryGetValue(level.Seed, out int existing)
                            || (moves > 0 && (existing == 0 || moves < existing))
                        )
                        {
                            result[level.Seed] = moves;
                        }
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
