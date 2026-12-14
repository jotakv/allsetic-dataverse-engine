using Microsoft.PowerPlatform.Dataverse.Client;
using Microsoft.PowerPlatform.Dataverse.Client.Auth;
using Microsoft.PowerPlatform.Dataverse.Client.Model;

public sealed class InteractiveOAuthProvider : IDataverseAuthenticationProvider
{
    public string Mode => "Interactive";

    public static ConnectionOptions BuildConnectionOptions(DataverseSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        if (!Uri.TryCreate(settings.EnvironmentUrl, UriKind.Absolute, out var environmentUri) ||
            environmentUri.Scheme != Uri.UriSchemeHttps)
        {
            throw new InvalidOperationException(
                "Invalid Dataverse environment URL. An absolute HTTPS URL is required.");
        }

        var auth = settings.ResolveAuthenticationSettings();

        if (!Guid.TryParse(auth.ClientId, out _))
        {
            throw new InvalidOperationException(
                "Invalid ClientId for Interactive OAuth authentication. Expected a valid public client GUID.");
        }

        if (string.IsNullOrWhiteSpace(auth.RedirectUri) ||
            !Uri.TryCreate(auth.RedirectUri, UriKind.Absolute, out var redirectUri))
        {
            throw new InvalidOperationException(
                "Invalid RedirectUri for Interactive OAuth authentication. Expected an absolute URI (e.g. http://localhost or app://...).");
        }

        if (!Enum.TryParse<PromptBehavior>(auth.LoginPrompt, ignoreCase: true, out var loginPrompt))
        {
            throw new InvalidOperationException(
                $"Invalid LoginPrompt '{auth.LoginPrompt}'. Supported values: Always, Auto, Never, SelectAccount, RefreshSession.");
        }

        var options = new ConnectionOptions
        {
            AuthenticationType = AuthenticationType.OAuth,
            ServiceUri = environmentUri,
            ClientId = auth.ClientId,
            RedirectUri = redirectUri,
            LoginPrompt = loginPrompt,
            RequireNewInstance = true
        };

        if (!string.IsNullOrWhiteSpace(auth.Username))
        {
            // Login hint only — passwords are never accepted or stored.
            options.UserName = auth.Username.Trim();
        }

        if (auth.UseTokenCache)
        {
            options.TokenCacheStorePath = ResolveTokenCachePath(settings, auth);
        }

        return options;
    }

    public static string ResolveTokenCachePath(
        DataverseSettings settings,
        AuthenticationSettings auth)
    {
        if (!string.IsNullOrWhiteSpace(auth.TokenCachePath))
        {
            var directory = Path.GetDirectoryName(auth.TokenCachePath);
            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }

            return auth.TokenCachePath;
        }

        var safeEnv = SanitizeFileNameSegment(
            string.IsNullOrWhiteSpace(settings.EnvironmentName)
                ? "default"
                : settings.EnvironmentName);

        var safeUser = SanitizeFileNameSegment(
            string.IsNullOrWhiteSpace(auth.Username)
                ? "interactive"
                : auth.Username);

        var cacheDir = Path.Combine(Directory.GetCurrentDirectory(), ".token-cache");
        Directory.CreateDirectory(cacheDir);

        return Path.Combine(cacheDir, $"{safeEnv}_{safeUser}.msalcache");
    }

    private static string SanitizeFileNameSegment(string value)
    {
        var chars = value
            .Trim()
            .ToLowerInvariant()
            .Select(c => char.IsLetterOrDigit(c) || c == '-' || c == '_' ? c : '_')
            .ToArray();

        return chars.Length == 0 ? "default" : new string(chars);
    }

    public Task<ServiceClient> ConnectAsync(
        DataverseSettings settings,
        CancellationToken cancellationToken = default)
    {
        var options = BuildConnectionOptions(settings);

        return Task.Run(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();

            var client = new ServiceClient(options);

            if (!client.IsReady)
            {
                var lastError = client.LastError;
                client.Dispose();

                throw new InvalidOperationException(
                    string.IsNullOrWhiteSpace(lastError)
                        ? "Could not connect to Dataverse using Interactive OAuth authentication."
                        : $"Could not connect to Dataverse using Interactive OAuth authentication: {lastError}");
            }

            return client;
        }, cancellationToken);
    }
}
