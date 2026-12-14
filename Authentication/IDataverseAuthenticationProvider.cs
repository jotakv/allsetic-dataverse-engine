using Microsoft.PowerPlatform.Dataverse.Client;

public interface IDataverseAuthenticationProvider
{
    string Mode { get; }

    Task<ServiceClient> ConnectAsync(
        DataverseSettings settings,
        CancellationToken cancellationToken = default);
}
