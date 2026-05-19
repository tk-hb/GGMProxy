namespace GGMProxy.Services;

using System.Net.Http.Headers;
using System.Runtime.CompilerServices;
using System.Text;
using GGMProxy.Models;

public interface IChatPipeline {
    IAsyncEnumerable<(bool reasoning, string content)> Run(ChatCompletionRequest request, AuthenticationHeaderValue? authorization, CancellationToken cancellationToken);
}

public sealed class ModelOrchestrator(OpenAIClient models, PromptEngine prompts) : IChatPipeline {
    public async IAsyncEnumerable<(bool reasoning, string content)> Run(ChatCompletionRequest request, AuthenticationHeaderValue? authorization, [EnumeratorCancellation] CancellationToken cancellationToken) {
        ModelPair model = ModelPair.From(request.Model);
        StringBuilder reasoningText = new();

        using CancellationTokenSource cancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        await foreach (ModelChunk chunk in models.Stream(model.Reasoning, request, authorization, cancellation.Token)) {
            if (!chunk.Reasoning) {
                await cancellation.CancelAsync();
                break;
            }

            reasoningText.Append(chunk.Content);
            yield return (true, chunk.Content);
        }

        if (reasoningText.Length == 0) {
            throw new InvalidOperationException("Reasoning model output was empty.");
        }

        ChatCompletionRequest reqOutput = WithAssistant(request, prompts.Output(reasoningText.ToString()));
        await foreach (ModelChunk chunk in models.Stream(model.Output, reqOutput, authorization, cancellationToken)) {
            if (chunk.Reasoning) {
                yield return (true, chunk.Content);
                continue;
            }

            yield return (false, chunk.Content);
        }
    }

    private static ChatCompletionRequest WithAssistant(ChatCompletionRequest request, string content) {
        ChatCompletionRequest newReq = request.Clone();
        newReq.Messages.Add(new ChatMessage() {
            Role = ChatMessage.ASSISTANT_ROLE,
            Content = content
        });

        return newReq;
    }
}
