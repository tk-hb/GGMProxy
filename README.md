# GGMProxy

ASP.NET Core minimal API proxy that exposes an OpenAI-compatible chat completions endpoint.

## Flow

`POST /v1/chat/completions`

1. Calls the reasoning model (RM): `glm-5.1:cloud`, with the last assistant message set to `Prompts/reasoning.txt` contents.
2. Proxies both RM reasoning and RM output as reasoning, separated by `---`.
3. Calls the output model (OM): `gemma4:31b-cloud`, with the last assistant message set to the RM output plus `Prompts/output.txt` contents.
4. Proxies OM reasoning as reasoning and OM output as final output.
5. Returns the response with the assembled reasoning injected as:
   - `choices[].message.reasoning`
   - `choices[].message.reasoning_content`

## Configuration

Environment variables:

| Name | Default |
| --- | --- |
| `BASE_URL` | `http://ollama.com/` |
| `REASONING_MODEL` | `glm-5.1:cloud` |
| `OUTPUT_MODEL` | `gemma4:31b-cloud` |

Client-facing model format:

| Request `model` | Reasoning model | Output model |
| --- | --- |
| `glm-5.1:cloud/gemma4:31b-cloud` | `glm-5.1:cloud` | `gemma4:31b-cloud` |
| omitted or invalid | `REASONING_MODEL` | `OUTPUT_MODEL` |

## Structure

| Path | Role |
| --- | --- |
| `Program.cs` | App startup and dependency injection |
| `Controllers/ChatController.cs` | OpenAI-style endpoint handlers |
| `Models/ChatModels.cs` | OpenAI-compatible request, message, and chunk DTOs |
| `Services/ModelOrchestrator.cs` | `IChatPipeline` and RM/OM orchestration |
| `Services/OpenAIClient.cs` | OpenAI-compatible streaming model transport |

## Run

```powershell
$env:BASE_URL = "http://ollama.com/"
dotnet run
```

Example:

```powershell
Invoke-RestMethod http://localhost:5159/v1/chat/completions `
  -Method Post `
  -ContentType "application/json" `
  -Body '{
    "model": "ignored-by-proxy",
    "stream": true,
    "messages": [
      { "role": "user", "content": "Explain transformers briefly." }
    ]
  }'
```
