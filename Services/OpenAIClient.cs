namespace GGMProxy.Services;

using System.Net;
using System.Net.Http.Headers;
using System.Net.ServerSentEvents;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using GGMProxy.Models;

public sealed class OpenAIClient(HttpClient httpClient) {
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private const string CHAT_COMPLETIONS_PATH = "chat/completions";
    private const string DONE = "[DONE]";

    public async IAsyncEnumerable<ModelChunk> Stream(string model, ChatCompletionRequest request, AuthenticationHeaderValue? authorization, [EnumeratorCancellation] CancellationToken cancellationToken) {
        ChatCompletionRequest upstreamRequest = request.Clone();
        upstreamRequest.Model = model;
        upstreamRequest.Stream = true;

        using HttpRequestMessage req = Request(upstreamRequest, authorization);
        using HttpResponseMessage res = await httpClient.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        if (!res.IsSuccessStatusCode) {
            string body = await res.Content.ReadAsStringAsync(cancellationToken);
            throw new UpstreamModelException(model, res.StatusCode, res.ReasonPhrase, body);
        }

        await using Stream stream = await res.Content.ReadAsStreamAsync(cancellationToken);
        SseParser<string> parser = SseParser.Create(stream);

        await foreach (SseItem<string> item in parser.EnumerateAsync(cancellationToken)) {
            string data = item.Data.Trim();
            if (data == DONE) {
                yield break;
            }

            ModelChunk? chunk = Parse(data);
            if (chunk is not null) {
                yield return chunk;
            }
        }
    }

    private static HttpRequestMessage Request(ChatCompletionRequest request, AuthenticationHeaderValue? authorization) {
        HttpRequestMessage req = new(HttpMethod.Post, CHAT_COMPLETIONS_PATH) {
            Content = JsonContent.Create(request, options: JsonOptions)
        };
        req.Headers.Authorization = authorization;
        return req;
    }

    private static ModelChunk? Parse(string data) {
        ChatCompletionChunk? json;
        try {
            json = JsonSerializer.Deserialize<ChatCompletionChunk>(data, JsonOptions);
        } catch (JsonException) {
            return null;
        }

        ChunkDelta? delta = json?.Choices?.FirstOrDefault()?.Delta ?? json?.Choices?.FirstOrDefault()?.Message;
        if (delta is null) {
            return null;
        }

        string? reasoning = delta.Reasoning ?? delta.ReasoningContent;
        if (!string.IsNullOrEmpty(reasoning)) {
            return new ModelChunk(true, reasoning);
        }

        string? content = delta.Content;
        return string.IsNullOrEmpty(content) ? null : new ModelChunk(false, content);
    }
}

public sealed record ModelChunk(bool Reasoning, string Content);

public sealed class UpstreamModelException(string model, HttpStatusCode statusCode, string? reasonPhrase, string body) : Exception(ErrorText(model, statusCode, reasonPhrase, body)) {
    public string Model { get; } = model;

    public HttpStatusCode StatusCode { get; } = statusCode;

    public string Body { get; } = body;

    private static string ErrorText(string model, HttpStatusCode statusCode, string? reasonPhrase, string body) {
        string message = model + " upstream request failed with " + (int)statusCode + " " + reasonPhrase + ".";

        if (!string.IsNullOrWhiteSpace(body)) {
            message += " Body: " + body;
        }

        return message;
    }
}
