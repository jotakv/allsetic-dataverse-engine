using Microsoft.Extensions.Configuration;
using Microsoft.PowerPlatform.Dataverse.Client;

public static class DataverseConnection
{
    public static string ResolveConfigurationPath(
        string? environment = null,
        string? baseDirectory = null)
    {
        var root = string.IsNullOrWhiteSpace(baseDirectory)
            ? Directory.GetCurrentDirectory()
            : baseDirectory;

        if (string.IsNullOrWhiteSpace(environment) ||
            environment.Equals("local", StringComparison.OrdinalIgnoreCase))
        {
            var defaultPath = Path.Combine(root, "appsettings.local.json");
            if (!File.Exists(defaultPath))
            {
                throw new FileNotFoundException(
                    "Configuration file 'appsettings.local.json' not found.",
                    defaultPath);
            }

            return defaultPath;
        }

        var trimmed = environment.Trim();
        if (!trimmed.All(c => char.IsLetterOrDigit(c) || c == '-' || c == '_'))
        {
            throw new ArgumentException(
                $"Invalid environment name: '{environment}'. Use only letters, digits, '-' or '_'.");
        }

        // Priority 1: environments/<env>.local.json
        var envFolderPath = Path.Combine(root, "environments", $"{trimmed}.local.json");
        if (File.Exists(envFolderPath))
        {
            return envFolderPath;
        }

        // Priority 2: appsettings.<env>.local.json (legacy root convention)
        var rootEnvPath = Path.Combine(root, $"appsettings.{trimmed}.local.json");
        if (File.Exists(rootEnvPath))
        {
            return rootEnvPath;
        }

        throw new FileNotFoundException(
            $"Configuration file not found for environment '{trimmed}'. Expected 'environments/{trimmed}.local.json' or 'appsettings.{trimmed}.local.json'.",
            envFolderPath);
    }

    public static IConfiguration LoadConfiguration(
        string? environment = null,
        string? baseDirectory = null)
    {
        var configPath = ResolveConfigurationPath(environment, baseDirectory);
        var directory = Path.GetDirectoryName(configPath)!;
        var fileName = Path.GetFileName(configPath);

        return new ConfigurationBuilder()
            .SetBasePath(directory)
            .AddJsonFile(
                fileName,
                optional: false,
                reloadOnChange: false)
            .Build();
    }

    public static DataverseSettings BindAndResolveSettings(IConfiguration configuration)
    {
        var settings = configuration
            .GetSection("Dataverse")
            .Get<DataverseSettings>();

        if (settings == null)
        {
            throw new InvalidOperationException(
                "Dataverse configuration section not found.");
        }

        ApplyEnvironmentVariableOverrides(settings);
        return settings;
    }

    public static Dictionary<string, string> BindEnvironmentVariableOverrides(IConfiguration configuration)
    {
        var overrides = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var section = configuration.GetSection("EnvironmentVariables");
        foreach (var child in section.GetChildren())
        {
            if (child.Value != null)
            {
                overrides[child.Key] = child.Value;
            }
        }

        return overrides;
    }

    private static void ApplyEnvironmentVariableOverrides(DataverseSettings settings)
    {
        // Allows production / Azure App Service deployments to inject secrets
        // via environment variables without storing them in JSON files.
        var envUrl = Environment.GetEnvironmentVariable("DATAVERSE_ENVIRONMENT_URL");
        if (!string.IsNullOrWhiteSpace(envUrl))
        {
            settings.EnvironmentUrl = envUrl.Trim();
        }

        var envMode = Environment.GetEnvironmentVariable("DATAVERSE_AUTH_MODE");
        var envTenantId = Environment.GetEnvironmentVariable("DATAVERSE_TENANT_ID");
        var envClientId = Environment.GetEnvironmentVariable("DATAVERSE_CLIENT_ID");
        var envClientSecret = Environment.GetEnvironmentVariable("DATAVERSE_CLIENT_SECRET");

        if (!string.IsNullOrWhiteSpace(envMode) ||
            !string.IsNullOrWhiteSpace(envTenantId) ||
            !string.IsNullOrWhiteSpace(envClientId) ||
            !string.IsNullOrWhiteSpace(envClientSecret))
        {
            settings.Authentication ??= settings.ResolveAuthenticationSettings();

            if (!string.IsNullOrWhiteSpace(envMode))
                settings.Authentication.Mode = envMode.Trim();
            if (!string.IsNullOrWhiteSpace(envTenantId))
                settings.Authentication.TenantId = envTenantId.Trim();
            if (!string.IsNullOrWhiteSpace(envClientId))
                settings.Authentication.ClientId = envClientId.Trim();
            if (!string.IsNullOrWhiteSpace(envClientSecret))
                settings.Authentication.ClientSecret = envClientSecret;
        }
    }

    public static async Task<ServiceClient> ConnectAsync(
        IConfiguration configuration,
        CancellationToken cancellationToken = default,
        TextWriter? bannerWriter = null)
    {
        var settings = BindAndResolveSettings(configuration);

        if (!Uri.TryCreate(settings.EnvironmentUrl, UriKind.Absolute, out var environmentUri) ||
            environmentUri.Scheme != Uri.UriSchemeHttps)
        {
            throw new InvalidOperationException(
                "Invalid Dataverse environment URL. An absolute HTTPS URL is required.");
        }

        var auth = settings.ResolveAuthenticationSettings();
        var provider = DataverseAuthenticationFactory.Create(auth.Mode);

        var client = await provider.ConnectAsync(settings, cancellationToken);

        if (!client.IsReady)
        {
            client.Dispose();
            throw new InvalidOperationException(
                "Could not connect to Dataverse.");
        }

        WriteConnectionBanner(
            bannerWriter ?? Console.Out,
            settings.EnvironmentName,
            settings.EnvironmentUrl,
            provider.Mode);

        return client;
    }

    public static void WriteConnectionBanner(
        TextWriter writer,
        string? environmentName,
        string? environmentUrl,
        string authMode)
    {
        ArgumentNullException.ThrowIfNull(writer);
        writer.WriteLine($"Connected to: {environmentName}");
        writer.WriteLine($"Environment: {environmentUrl}");
        writer.WriteLine($"Auth mode: {authMode}");
    }

    public static ServiceClient Connect(IConfiguration configuration)
    {
        return ConnectAsync(configuration).GetAwaiter().GetResult();
    }
}
