using GGMProxy.Services;
using GGMProxy.Controllers;

const string BASE_URL_ENV = "BASE_URL";
const string DEFAULT_BASE_URL = "https://ollama.com/v1/";

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

builder.Services.AddHttpClient<OpenAIClient>(client => {
    string baseUrl = Environment.GetEnvironmentVariable(BASE_URL_ENV) ?? DEFAULT_BASE_URL;
    client.BaseAddress = new Uri(baseUrl.EndsWith('/') ? baseUrl : $"{baseUrl}/");
    client.Timeout = TimeSpan.FromMinutes(30);
}).ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler() { AllowAutoRedirect = false });
builder.Services.AddSingleton<IChatPipeline, ModelOrchestrator>();
builder.Services.AddSingleton<PromptEngine>();

WebApplication app = builder.Build();

app.MapGet("/", ChatController.Index);
app.MapGet("/health", ChatController.Health);

app.MapGet("/models", ChatController.Models);
app.MapGet("/v1/models", ChatController.Models);
app.MapPost("/chat/completions", ChatController.Completions);
app.MapPost("/v1/chat/completions", ChatController.Completions);

app.Run();
