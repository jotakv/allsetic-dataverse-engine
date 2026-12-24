public class DataverseSettings
{
    public string EnvironmentName { get; set; } = "";

    public string EnvironmentUrl { get; set; } = "";

    public string ExpectedOrganizationId { get; set; } = "";

    // Legacy top-level properties preserved for backwards compatibility
    // with existing appsettings.local.json and Azure App Service settings.
    public string TenantId { get; set; } = "";

    public string ClientId { get; set; } = "";

    public string ClientSecret { get; set; } = "";

    public AuthenticationSettings? Authentication { get; set; }

    public AuthenticationSettings ResolveAuthenticationSettings()
    {
        if (Authentication == null)
        {
            return new AuthenticationSettings
            {
                Mode = "ClientSecret",
                TenantId = TenantId,
                ClientId = ClientId,
                ClientSecret = ClientSecret
            };
        }

        return new AuthenticationSettings
        {
            Mode = string.IsNullOrWhiteSpace(Authentication.Mode)
                ? "ClientSecret"
                : Authentication.Mode.Trim(),
            TenantId = string.IsNullOrWhiteSpace(Authentication.TenantId)
                ? TenantId
                : Authentication.TenantId,
            ClientId = string.IsNullOrWhiteSpace(Authentication.ClientId)
                ? ClientId
                : Authentication.ClientId,
            ClientSecret = string.IsNullOrWhiteSpace(Authentication.ClientSecret)
                ? ClientSecret
                : Authentication.ClientSecret,
            RedirectUri = Authentication.RedirectUri,
            LoginPrompt = string.IsNullOrWhiteSpace(Authentication.LoginPrompt)
                ? "Always"
                : Authentication.LoginPrompt.Trim(),
            Username = Authentication.Username,
            UseTokenCache = Authentication.UseTokenCache,
            TokenCachePath = Authentication.TokenCachePath
        };
    }
}

public class ExecutionSettings
{
    public string EnvironmentType { get; set; } = "Development";

    public bool AllowDestructiveChanges { get; set; }

    public bool PublishAfterApply { get; set; } = true;
}

public static class EnvironmentGuard
{
    public static void ValidateForApply(DataverseSettings dataverse, ExecutionSettings execution, Guid actualOrganizationId)
    {
        var envType = string.IsNullOrWhiteSpace(execution.EnvironmentType) ? "Development" : execution.EnvironmentType.Trim();
        if (!string.Equals(envType, "Development", StringComparison.OrdinalIgnoreCase))
            throw new BlockedException($"BLOCKED: Writes are only allowed when Execution.EnvironmentType is 'Development' (actual: '{envType}').");

        if (!string.IsNullOrWhiteSpace(dataverse.ExpectedOrganizationId))
        {
            if (!Guid.TryParse(dataverse.ExpectedOrganizationId, out var expected) || expected != actualOrganizationId)
                throw new BlockedException($"BLOCKED: OrganizationId mismatch (expected '{dataverse.ExpectedOrganizationId}', actual '{actualOrganizationId}').");
        }
    }
}
