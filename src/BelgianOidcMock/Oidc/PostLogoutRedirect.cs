namespace BelgianOidcMock.Oidc;

/// <summary>Send the browser to a post-logout redirect URI registered for the client.</summary>
internal sealed record PostLogoutRedirect(string ClientId, string Uri, string? State);
