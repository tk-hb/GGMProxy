namespace GGMProxy.Models;

using System.Text.Json;
using System.Text.Json.Serialization;

public sealed class ChatMessage {
    public const string ASSISTANT_ROLE = "assistant";

    [JsonPropertyName("role")]
    public string? Role { get; set; }

    [JsonPropertyName("content")]
    public string? Content { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }

    public ChatMessage Clone() {
        return new ChatMessage() {
            Role = Role,
            Content = Content,
            ExtensionData = ExtensionData is null ? null : new Dictionary<string, JsonElement>(ExtensionData)
        };
    }
}
