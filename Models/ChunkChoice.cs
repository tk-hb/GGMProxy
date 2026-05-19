namespace GGMProxy.Models;

using System.Text.Json.Serialization;

public sealed class ChunkChoice {
    [JsonPropertyName("delta")]
    public ChunkDelta? Delta { get; set; }

    [JsonPropertyName("message")]
    public ChunkDelta? Message { get; set; }
}
