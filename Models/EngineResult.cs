using System.Text.Json;
using System.Text.Json.Serialization;

public sealed class BlockedException(string message) : Exception(message);

public sealed class EngineSummary
{
    public List<string> Created { get; set; } = [];
    public List<string> Updated { get; set; } = [];
    public List<string> Unchanged { get; set; } = [];
    public List<string> Failed { get; set; } = [];
    public List<string> Blocked { get; set; } = [];
}

public sealed class EngineResult
{
    public const string EngineName = "allsetic-dataverse-engine";
    public const string CurrentVersion = "1.1.0";

    public int SchemaVersion { get; set; } = 1;
    public bool Success { get; set; }
    public int ExitCode { get; set; }
    public string Operation { get; set; } = "";
    public string Engine { get; set; } = EngineName;
    public string EngineVersion { get; set; } = CurrentVersion;
    public string ExecutionId { get; set; } = $"{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid().ToString("N")[..4]}";
    public string Environment { get; set; } = "local";
    public bool RuntimeVerified { get; set; }
    public EngineSummary Summary { get; set; } = new();
    public List<string> Warnings { get; set; } = [];
    public List<string> Errors { get; set; } = [];
    public List<string> Dependencies { get; set; } = [];
    public Dictionary<string, object?> Evidence { get; set; } = [];
    public long DurationMs { get; set; }

    static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never
    };

    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);
}
