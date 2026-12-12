namespace BelgianOidcMock.Tests;

/// <summary>The values the in-memory mock is set up with, and that the tests send.</summary>
internal static class TestValues
{
    public const string Issuer = "https://mock.test";
    public const string ClientId = "test-client";
    public const string ClientSecret = "test-secret";
    public const string RedirectUri = "https://app.test/signin-oidc";
    public const string PostLogoutRedirectUri = "https://app.test/signout-callback-oidc";
    public const string PublicClientId = "test-public";
    public const string PublicRedirectUri = "http://localhost:4200/callback";
    public const string PublicRedirectPattern = "http://localhost:*/callback";
    public const string OpenClientId = "open-dev";
    public const string OpenClientSecret = "open-dev-secret";
    public const string AppBase = "https://app.test";
    public const string State = "state-123";
    public const string Nonce = "nonce-456";
    public const string Environment = "Testing";
    public const string ScopeOpenIdProfile = "openid profile";
    public const string IssuerSetting = "Mock:Issuer";
    public const string ClientsJsonSetting = "Mock:ClientsJson";
    public const string AccessPasswordSetting = "Mock:AccessPassword";
    public const string AccessPassword = "throwaway-test-password";
    public const string EnvironmentLabelSetting = "Mock:EnvironmentLabel";
}
