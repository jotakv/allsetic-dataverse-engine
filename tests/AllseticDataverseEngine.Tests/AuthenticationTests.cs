using Microsoft.PowerPlatform.Dataverse.Client;
using Microsoft.PowerPlatform.Dataverse.Client.Auth;
using Xunit;

public class AuthenticationTests
{
    [Theory]
    [InlineData("ClientSecret", typeof(ClientSecretProvider))]
    [InlineData("clientsecret", typeof(ClientSecretProvider))]
    [InlineData("Interactive", typeof(InteractiveOAuthProvider))]
    [InlineData("interactive", typeof(InteractiveOAuthProvider))]
    public void Factory_ReturnsExpectedProvider(string mode, Type expectedType)
    {
        var provider = DataverseAuthenticationFactory.Create(mode);
        Assert.IsType(expectedType, provider);
    }

    [Fact]
    public void Factory_ThrowsForUnsupportedMode()
    {
        var ex = Assert.Throws<InvalidOperationException>(
            () => DataverseAuthenticationFactory.Create("PasswordROPC"));

        Assert.Contains("Unsupported authentication mode", ex.Message);
    }

    [Fact]
    public void DataverseSettings_LegacyFlatFormat_ResolvesToClientSecret()
    {
        var settings = new DataverseSettings
        {
            EnvironmentName = "Legacy DEV",
            EnvironmentUrl = "https://legacy.crm4.dynamics.com",
            TenantId = "11111111-1111-1111-1111-111111111111",
            ClientId = "22222222-2222-2222-2222-222222222222",
            ClientSecret = "dummy-secret-value"
        };

        var resolved = settings.ResolveAuthenticationSettings();

        Assert.Equal("ClientSecret", resolved.Mode);
        Assert.Equal(settings.TenantId, resolved.TenantId);
        Assert.Equal(settings.ClientId, resolved.ClientId);
        Assert.Equal(settings.ClientSecret, resolved.ClientSecret);
    }

    [Fact]
    public void ClientSecretProvider_Validate_AcceptsValidSettings()
    {
        var settings = new DataverseSettings
        {
            EnvironmentName = "Customer A",
            EnvironmentUrl = "https://customera.crm4.dynamics.com",
            Authentication = new AuthenticationSettings
            {
                Mode = "ClientSecret",
                TenantId = "11111111-1111-1111-1111-111111111111",
                ClientId = "22222222-2222-2222-2222-222222222222",
                ClientSecret = "super-secret-value"
            }
        };

        ClientSecretProvider.Validate(settings, out var uri, out var auth);

        Assert.Equal("https://customera.crm4.dynamics.com/", uri.ToString());
        Assert.Equal("22222222-2222-2222-2222-222222222222", auth.ClientId);
    }

    [Fact]
    public void ClientSecretProvider_Validate_RejectsHttpUrl()
    {
        var settings = new DataverseSettings
        {
            EnvironmentUrl = "http://insecure.crm4.dynamics.com",
            Authentication = new AuthenticationSettings
            {
                Mode = "ClientSecret",
                ClientId = "22222222-2222-2222-2222-222222222222",
                ClientSecret = "super-secret-value"
            }
        };

        var ex = Assert.Throws<InvalidOperationException>(
            () => ClientSecretProvider.Validate(settings, out _, out _));

        Assert.DoesNotContain("super-secret-value", ex.Message);
    }

    [Fact]
    public void ClientSecretProvider_Validate_RejectsMissingSecret()
    {
        var settings = new DataverseSettings
        {
            EnvironmentUrl = "https://customera.crm4.dynamics.com",
            Authentication = new AuthenticationSettings
            {
                Mode = "ClientSecret",
                ClientId = "22222222-2222-2222-2222-222222222222",
                ClientSecret = ""
            }
        };

        Assert.Throws<InvalidOperationException>(
            () => ClientSecretProvider.Validate(settings, out _, out _));
    }

    [Fact]
    public void InteractiveOAuthProvider_BuildConnectionOptions_MapsOAuthSettingsCorrectly()
    {
        var settings = new DataverseSettings
        {
            EnvironmentName = "Customer B Development",
            EnvironmentUrl = "https://customerb.crm4.dynamics.com",
            Authentication = new AuthenticationSettings
            {
                Mode = "Interactive",
                ClientId = "51f81489-12ee-4a9e-aaae-a2591f45987d",
                RedirectUri = "app://58145B91-0C36-4500-8554-080854F2AC97",
                LoginPrompt = "Always",
                Username = "consultant@allsetic.com",
                UseTokenCache = false
            }
        };

        var options = InteractiveOAuthProvider.BuildConnectionOptions(settings);

        Assert.Equal(AuthenticationType.OAuth, options.AuthenticationType);
        Assert.Equal("https://customerb.crm4.dynamics.com/", options.ServiceUri.ToString());
        Assert.Equal("51f81489-12ee-4a9e-aaae-a2591f45987d", options.ClientId);
        Assert.Equal("app://58145b91-0c36-4500-8554-080854f2ac97/", options.RedirectUri.ToString());
        Assert.Equal(PromptBehavior.Always, options.LoginPrompt);
        Assert.Equal("consultant@allsetic.com", options.UserName);
        Assert.Null(options.Password);
        Assert.True(options.RequireNewInstance);
        Assert.Null(options.TokenCacheStorePath);
    }

    [Fact]
    public void InteractiveOAuthProvider_BuildConnectionOptions_IsolatesTokenCacheWhenEnabled()
    {
        var settings = new DataverseSettings
        {
            EnvironmentName = "Customer B Dev",
            EnvironmentUrl = "https://customerb.crm4.dynamics.com",
            Authentication = new AuthenticationSettings
            {
                Mode = "Interactive",
                ClientId = "51f81489-12ee-4a9e-aaae-a2591f45987d",
                RedirectUri = "http://localhost",
                LoginPrompt = "Auto",
                Username = "user@contoso.com",
                UseTokenCache = true
            }
        };

        var options = InteractiveOAuthProvider.BuildConnectionOptions(settings);

        Assert.NotNull(options.TokenCacheStorePath);
        Assert.Contains(".token-cache", options.TokenCacheStorePath);
        Assert.EndsWith(".msalcache", options.TokenCacheStorePath);
        Assert.Contains("customer_b_dev", options.TokenCacheStorePath);
    }

    [Fact]
    public void InteractiveOAuthProvider_BuildConnectionOptions_RejectsInvalidLoginPrompt()
    {
        var settings = new DataverseSettings
        {
            EnvironmentUrl = "https://customerb.crm4.dynamics.com",
            Authentication = new AuthenticationSettings
            {
                Mode = "Interactive",
                ClientId = "51f81489-12ee-4a9e-aaae-a2591f45987d",
                RedirectUri = "http://localhost",
                LoginPrompt = "InvalidPrompt"
            }
        };

        Assert.Throws<InvalidOperationException>(
            () => InteractiveOAuthProvider.BuildConnectionOptions(settings));
    }

    [Fact]
    public void DataverseConnection_ResolveConfigurationPath_PrefersEnvironmentsFolder()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"allsetic-test-{Guid.NewGuid():N}");
        var envDir = Path.Combine(tempDir, "environments");
        Directory.CreateDirectory(envDir);

        try
        {
            var expected = Path.Combine(envDir, "customer-a.local.json");
            File.WriteAllText(expected, "{}");

            var resolved = DataverseConnection.ResolveConfigurationPath("customer-a", tempDir);
            Assert.Equal(expected, resolved);
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void DataverseConnection_ResolveConfigurationPath_RejectsPathTraversal()
    {
        Assert.Throws<ArgumentException>(
            () => DataverseConnection.ResolveConfigurationPath("../secrets"));
    }

    [Fact]
    public void SchemaService_LoadsSchemaIndependentlyOfAuthentication()
    {
        var schemaPath = Path.Combine(
            AppContext.BaseDirectory,
            "..", "..", "..", "..", "..", "schemas", "schema.yaml");

        var schema = SchemaService.Load(Path.GetFullPath(schemaPath));

        Assert.Equal(1, schema.Version);
        Assert.Equal("AllseticCore", schema.Solution.Name);
        Assert.Equal("all", schema.Solution.Prefix);
        Assert.Equal(2, schema.Tables.Count);
        Assert.Single(schema.Relationships);
    }
}
