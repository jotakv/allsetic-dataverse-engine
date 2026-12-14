using Microsoft.PowerPlatform.Dataverse.Client;

public sealed class ClientSecretProvider : IDataverseAuthenticationProvider
{
    public string Mode => "ClientSecret";

    public static void Validate(DataverseSettings settings, out Uri environmentUri, out AuthenticationSettings auth)
    {
        ArgumentNullException.ThrowIfNull(settings);

        if (!Uri.TryCreate(settings.EnvironmentUrl, UriKind.Absolute, out environmentUri!) ||
            environmentUri.Scheme != Uri.UriSchemeHttps)
        {
            throw new InvalidOperationException(
                "Invalid Dataverse environment URL. An absolute HTTPS URL is required.");
        }

        auth = settings.ResolveAuthenticationSettings();

        if (!Guid.TryParse(auth.ClientId, out _))
        {
            throw new InvalidOperationException(
                "Invalid ClientId for ClientSecret authentication. Expected a valid GUID.");
        }

        if (string.IsNullOrWhiteSpace(auth.ClientSecret))
        {
            throw new InvalidOperationException(
                "ClientSecret is required for ClientSecret authentication.");
        }

        if (!string.IsNullOrWhiteSpace(auth.TenantId) && !Guid.TryParse(auth.TenantId, out _))
        {
            throw new InvalidOperationException(
                "Invalid TenantId for ClientSecret authentication. Expected a valid GUID.");
        }
    }

    public Task<ServiceClient> ConnectAsync(
        DataverseSettings settings,
        CancellationToken cancellationToken = default)
    {
        Validate(settings, out var environmentUri, out var auth);

        return Task.Run(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();

            var client = new ServiceClient(
                environmentUri,
                auth.ClientId,
                auth.ClientSecret,
                useUniqueInstance: true);

            if (!client.IsReady)
            {
                var lastError = client.LastError;
                client.Dispose();

                throw new InvalidOperationException(
                    string.IsNullOrWhiteSpace(lastError)
                        ? "Could not connect to Dataverse using ClientSecret authentication."
                        : $"Could not connect to Dataverse using ClientSecret authentication: {lastError}");
            }

            return client;
        }, cancellationToken);
    }
}
