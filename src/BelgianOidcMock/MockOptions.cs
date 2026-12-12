namespace BelgianOidcMock;

/// <summary>Settings of the mock, bound from the <c>Mock</c> configuration section.</summary>
internal sealed class MockOptions
{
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

    /// <summary>
    /// A password visitors must enter once before the home page, the persons list and the sign-in pages (including
    /// <c>login_hint</c> sign-in). Empty: no gate. Discovery, keys, token, userinfo, end session and health stay open.
    /// </summary>
    public string? AccessPassword { get; set; }

    /// <summary>A label shown as a banner on every page, for example "TST test identities". Empty: no banner.</summary>
    public string? EnvironmentLabel { get; set; }

    /// <summary>Path to a persons file that replaces the built-in test persons.</summary>
    public string? PersonsFile { get; set; }
}
