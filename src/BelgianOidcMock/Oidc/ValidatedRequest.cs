namespace BelgianOidcMock.Oidc;

using BelgianOidcMock.Constants.Oidc;

/// <summary>An authorization request whose client and redirect URI were checked.</summary>
internal sealed record ValidatedRequest(
    MockClient Client,
    string RedirectUri,
    ResponseMode ResponseMode,
    string Scope,
    string? State,
    string? Nonce,
    string? CodeChallenge,
    string? CodeChallengeMethod);
