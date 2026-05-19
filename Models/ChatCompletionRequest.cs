namespace GGMProxy.Models;

using System.Text.Json;
using System.Text.Json.Serialization;

public sealed class ChatCompletionRequest {
    [JsonPropertyName("model")]
    public string? Model { get; set; }

    [JsonPropertyName("stream")]
    public bool? Stream { get; set; }

    [JsonPropertyName("messages")]
    public List<ChatMessage> Messages { get; set; } = [];

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }

    public ChatCompletionRequest Clone() {
        return new ChatCompletionRequest() {
            Model = Model,
            Stream = Stream,
            Messages = Messages.ConvertAll((message) => message.Clone()),
            ExtensionData = ExtensionData is null ? null : new Dictionary<string, JsonElement>(ExtensionData)
        };
    }
}
