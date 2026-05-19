namespace GGMProxy.Controllers;

using System.Net.Http.Headers;
using System.Runtime.CompilerServices;
using System.Text.Encodings.Web;
using System.Text.Json;
using GGMProxy.Models;
using GGMProxy.Services;
using Microsoft.Extensions.Primitives;

public static class ChatController {
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    private const string INVALID_REQUEST_ERROR = "invalid_request_error";
    private const string UPSTREAM_ERROR = "upstream_error";
    private const string STOP_REASON = "stop";
    private const string DONE = "[DONE]";

    public static IResult Index() {
        return Results.Json(new {
            name = "GGMProxy",
            endpoints = new[] { "/health", "/models", "/v1/models", "/chat/completions", "/v1/chat/completions" }
        });
    }

    public static IResult Health() {
        return Results.Ok(new { status = "ok" });
    }

    public static IResult Models() {
        long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        ModelPair model = ModelPair.Default();

        return Results.Json(new {
            @object = "list",
            data = new object[] {
                new { id = model.Id, @object = "model", created = now, owned_by = "ollama" }
            }
        });
    }

    public static async Task<IResult> Completions(HttpContext context, IChatPipeline pipeline, CancellationToken cancellationToken) {
        ChatCompletionRequest? request;

        try {
            request = await JsonSerializer.DeserializeAsync<ChatCompletionRequest>(context.Request.Body, JsonOptions, cancellationToken);
        } catch (JsonException ex) {
            return Results.BadRequest(Error(INVALID_REQUEST_ERROR, "Invalid JSON: " + ex.Message));
        }

        if (request is null) {
            return Results.BadRequest(Error(INVALID_REQUEST_ERROR, "Request body is required."));
        }

        if (request.Messages.Count == 0) {
            return Results.BadRequest(Error(INVALID_REQUEST_ERROR, "messages must be an array."));
        }

        try {
            ModelPair.From(request.Model);
        } catch (ArgumentException ex) {
            return Results.BadRequest(Error(INVALID_REQUEST_ERROR, ex.Message));
        }

        AuthenticationHeaderValue? authorization = Auth(context);
        if (request.Stream == true) {
            return Results.ServerSentEvents<string>(Sse(Events(pipeline, request, authorization, cancellationToken), cancellationToken));
        }

        string reasoning = "";
        string content = "";

        try {
            await foreach ((bool reasoning, string content) chunk in pipeline.Run(request, authorization, cancellationToken)) {
                if (chunk.reasoning) {
                    reasoning += chunk.content;
                } else {
                    content += chunk.content;
                }
            }
        } catch (ArgumentException ex) {
            return Results.BadRequest(Error(INVALID_REQUEST_ERROR, ex.Message));
        } catch (UpstreamModelException ex) {
            return Results.Json(Error(UPSTREAM_ERROR, ex.Message), statusCode: 502);
        }

        return Results.Json(Reply(request, content, reasoning));
    }

    private static async IAsyncEnumerable<object> Events(IChatPipeline pipeline, ChatCompletionRequest request, AuthenticationHeaderValue? authorization, [EnumeratorCancellation] CancellationToken cancellationToken) {
        string id = "chatcmpl-" + Guid.NewGuid().ToString("N");
        long created = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        yield return Chunk(request, id, created, role: ChatMessage.ASSISTANT_ROLE);

        await using IAsyncEnumerator<(bool reasoning, string content)> chunks = pipeline.Run(request, authorization, cancellationToken).GetAsyncEnumerator(cancellationToken);
        while (true) {
            bool moved;
            object? error = null;

            try {
                moved = await chunks.MoveNextAsync();
            } catch (ArgumentException ex) {
                moved = false;
                error = Error(INVALID_REQUEST_ERROR, ex.Message);
            } catch (UpstreamModelException ex) {
                moved = false;
                error = Error(UPSTREAM_ERROR, ex.Message);
            }

            if (error is not null) {
                yield return error;
                yield break;
            }

            if (!moved) {
                break;
            }

            (bool reasoning, string content) chunk = chunks.Current;
            yield return chunk.reasoning
                ? Reasoning(request, id, created, chunk.content)
                : Content(request, id, created, chunk.content);
        }

        yield return Chunk(request, id, created, finishReason: STOP_REASON);
    }

    private static async IAsyncEnumerable<string> Sse(IAsyncEnumerable<object> values, [EnumeratorCancellation] CancellationToken cancellationToken) {
        await foreach (object value in values.WithCancellation(cancellationToken)) {
            yield return JsonSerializer.Serialize(value, JsonOptions);
        }
        yield return DONE;
    }

    private static AuthenticationHeaderValue? Auth(HttpContext context) {
        if (!context.Request.Headers.TryGetValue("Authorization", out StringValues authorizationValues)) {
            return null;
        }

        return AuthenticationHeaderValue.TryParse(authorizationValues.ToString(), out AuthenticationHeaderValue? headerValue)
            ? headerValue
            : null;
    }

    private static object Reply(ChatCompletionRequest request, string content, string reasoning) => new {
        id = "chatcmpl-" + Guid.NewGuid().ToString("N"),
        @object = "chat.completion",
        created = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
        model = ModelPair.From(request.Model).Id,
        choices = new[] {
            new {
                index = 0,
                message = new {
                    role = ChatMessage.ASSISTANT_ROLE,
                    content,
                    reasoning,
                    reasoning_content = reasoning
                },
                finish_reason = STOP_REASON
            }
        }
    };

    private static object Reasoning(ChatCompletionRequest request, string id, long created, string content) {
        return Chunk(request, id, created, delta: new ChunkDelta() {
            Reasoning = content,
            ReasoningContent = content
        });
    }

    private static object Content(ChatCompletionRequest request, string id, long created, string content) {
        return Chunk(request, id, created, delta: new ChunkDelta() {
            Content = content
        });
    }

    private static object Chunk(ChatCompletionRequest request, string id, long created, string? role = null, ChunkDelta? delta = null, string? finishReason = null) {
        delta ??= new ChunkDelta();
        if (role is not null) {
            delta.Role = role;
        }

        return new {
            id,
            @object = "chat.completion.chunk",
            created,
            model = ModelPair.From(request.Model).Id,
            choices = new[] {
                new {
                    index = 0,
                    delta,
                    finish_reason = finishReason
                }
            }
        };
    }

    private static object Error(string type, string message) => new {
        error = new {
            message,
            type,
            param = (string?)null,
            code = (string?)null
        }
    };

}
