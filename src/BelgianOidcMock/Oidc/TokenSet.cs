namespace BelgianOidcMock.Oidc;

/// <summary>The tokens returned by the token endpoint.</summary>
internal sealed record TokenSet(string IdToken, string AccessToken, int ExpiresIn);
