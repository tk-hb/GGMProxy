namespace GGMProxy.Models;

using System.Text.Json.Serialization;

public sealed class ChatCompletionChunk {
    [JsonPropertyName("choices")]
    public List<ChunkChoice>? Choices { get; set; }
}
