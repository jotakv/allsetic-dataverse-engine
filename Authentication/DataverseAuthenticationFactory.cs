public static class DataverseAuthenticationFactory
{
    public static IDataverseAuthenticationProvider Create(
        string authenticationMode)
    {
        if (string.IsNullOrWhiteSpace(authenticationMode))
        {
            throw new InvalidOperationException(
                "Authentication mode is required. Supported modes: ClientSecret, Interactive.");
        }

        return authenticationMode.Trim().ToLowerInvariant() switch
        {
            "interactive" => new InteractiveOAuthProvider(),
            "clientsecret" => new ClientSecretProvider(),
            _ => throw new InvalidOperationException(
                $"Unsupported authentication mode: '{authenticationMode}'. Supported modes: ClientSecret, Interactive.")
        };
    }
}
