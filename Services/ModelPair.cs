namespace GGMProxy.Services;

public sealed record ModelPair(string Reasoning, string Output, string Id) {
    private const string REASONING_MODEL_ENV = "REASONING_MODEL";
    private const string OUTPUT_MODEL_ENV = "OUTPUT_MODEL";
    private const string DEFAULT_REASONING_MODEL = "glm-5.1:cloud";
    private const string DEFAULT_OUTPUT_MODEL = "gemma4:31b-cloud";

    public static ModelPair From(string? model) {
        if (string.IsNullOrWhiteSpace(model)) {
            return Default();
        }

        string[] parts = model.Split('/', StringSplitOptions.TrimEntries);
        if (parts.Length != 2 || parts[0].Length == 0 || parts[1].Length == 0) {
            throw new ArgumentException("model must be '<reasoning-model>/<output-model>'.", nameof(model));
        }

        return new ModelPair(parts[0], parts[1], model);
    }

    public static ModelPair Default() {
        string reasoning = Environment.GetEnvironmentVariable(REASONING_MODEL_ENV) ?? DEFAULT_REASONING_MODEL;
        string output = Environment.GetEnvironmentVariable(OUTPUT_MODEL_ENV) ?? DEFAULT_OUTPUT_MODEL;
        return new ModelPair(reasoning, output, PairId(reasoning, output));
    }

    private static string PairId(string reasoning, string output) {
        return $"{reasoning}/{output}";
    }
}
