public class AuthenticationSettings
{
    public string Mode { get; set; } = "ClientSecret";

    public string TenantId { get; set; } = "";

    public string ClientId { get; set; } = "";

    public string ClientSecret { get; set; } = "";

    public string RedirectUri { get; set; } = "";

    public string LoginPrompt { get; set; } = "Always";

    public string Username { get; set; } = "";

    public bool UseTokenCache { get; set; } = false;

    public string TokenCachePath { get; set; } = "";
}
