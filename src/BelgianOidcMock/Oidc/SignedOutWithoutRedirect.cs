namespace BelgianOidcMock.Oidc;

/// <summary>Show the signed-out page. <see cref="RefusedUri"/> is the requested URI that was not allowed, if any.</summary>
internal sealed record SignedOutWithoutRedirect(string? RefusedUri);
