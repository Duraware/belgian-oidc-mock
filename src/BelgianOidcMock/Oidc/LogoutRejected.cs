namespace BelgianOidcMock.Oidc;

/// <summary>The request contradicts itself (client_id and id_token_hint disagree): show an error page.</summary>
internal sealed record LogoutRejected(string Title, string Message);
