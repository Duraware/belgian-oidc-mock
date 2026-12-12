namespace BelgianOidcMock;

/// <summary>A relying party allowed to use the mock.</summary>
internal sealed class MockClient
{
    public string ClientId { get; set; } = string.Empty;

    /// <summary>The client secret. Leave empty for a public client, which must then use PKCE.</summary>
    public string? ClientSecret { get; set; }

    /// <summary>
    /// Allowed redirect URIs, matched exactly. A <c>*</c> matches one run of letters, digits and hyphens,
    /// for example a port (<c>http://localhost:*/signin-oidc</c>) or a sub-domain label.
    /// </summary>
    public List<string> RedirectUris { get; set; } = [];

    /// <summary>
    /// Where the end-session endpoint may send the browser after sign-out, with the same matching as
    /// <see cref="RedirectUris"/>. Empty: never redirect, only show the signed-out page.
    /// </summary>
    public List<string> PostLogoutRedirectUris { get; set; } = [];
}
