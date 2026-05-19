namespace GGMProxy.Services;

using Microsoft.Extensions.Hosting;

public sealed class PromptEngine(IHostEnvironment environment) {
    private const string PROMPT_DIRECTORY = "Prompts";
    private const string OUTPUT_TEMPLATE_FILE = "output.template.txt";
    private const string REASONING_OUTPUT_TOKEN = "reasoning_output";

    public string Output(string reasoningOutput) {
        string template = File(OUTPUT_TEMPLATE_FILE);
        Dictionary<string, string> values = new() {
            [REASONING_OUTPUT_TOKEN] = reasoningOutput.TrimEnd()
        };

        return Render(template, values);
    }

    public string Render(string template, IReadOnlyDictionary<string, string> values) {
        string result = template;
        foreach (KeyValuePair<string, string> value in values) {
            result = result.Replace("{{" + value.Key + "}}", value.Value);
        }

        return result;
    }

    private string File(string fileName) {
        string path = Path.Combine(environment.ContentRootPath, PROMPT_DIRECTORY, fileName);
        return System.IO.File.ReadAllText(path);
    }
}
