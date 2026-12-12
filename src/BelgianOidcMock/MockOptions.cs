namespace BelgianOidcMock;

/// <summary>Settings of the mock, bound from the <c>Mock</c> configuration section.</summary>
public sealed class MockOptions
{
    public const string Section = "Mock";

    /// <summary>
    /// The issuer URL. Leave empty to derive it from the request (scheme, host and path base).
    /// Set it when the mock runs behind a proxy, so tokens always carry the public URL.
    /// </summary>
    public string? Issuer { get; set; }

    /// <summary>The clients (relying parties) that may use the mock.</summary>
    public List<MockClient> Clients { get; set; } = [];

    /// <summary>
    /// Extra clients as a JSON array, appended to <see cref="Clients"/>. Handy for one environment variable
    /// (<c>Mock__ClientsJson</c>) in containers.
    /// </summary>
    public string? ClientsJson { get; set; }

    /// <summary>Whether <c>mock_*</c> request parameters may change the returned claims.</summary>
    public bool AllowClaimOverrides { get; set; } = true;

    /// <summary>
    /// The RSA private key (PEM) that signs tokens. Without it a new key is made at every start, so tokens
    /// issued before a restart no longer validate.
    /// </summary>
    public string? SigningKeyPem { get; set; }

    /// <summary>Lifetime of ID and access tokens, in minutes.</summary>
    public int TokenLifetimeMinutes { get; set; } = 60;

    /// <summary>Lifetime of an authorization code, in seconds.</summary>
    public int CodeLifetimeSeconds { get; set; } = 120;

    /// <summary>Path to a persons file that replaces the built-in test persons.</summary>
    public string? PersonsFile { get; set; }
}

/// <summary>A relying party allowed to use the mock.</summary>
public sealed class MockClient
{
    public string ClientId { get; set; } = "";

    /// <summary>The client secret. Leave empty for a public client, which must then use PKCE.</summary>
    public string? ClientSecret { get; set; }

    /// <summary>
    /// Allowed redirect URIs, matched exactly. A <c>*</c> matches one run of letters, digits and hyphens,
    /// for example a port (<c>http://localhost:*/signin-oidc</c>) or a sub-domain label.
    /// </summary>
    public List<string> RedirectUris { get; set; } = [];
}
