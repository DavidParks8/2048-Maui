using System.Text.Json.Serialization;

namespace ChromaSort.Core;

public sealed record MoveDto(int FromTube, int ToTube);

public sealed record GameSaveDto(long Seed, MoveDto[] Moves);

public sealed record CompletedSeedsDto(long[] Seeds);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(GameSaveDto))]
[JsonSerializable(typeof(CompletedSeedsDto))]
public sealed partial class ChromaSortJsonContext : JsonSerializerContext;
