namespace BelgianOidcMock.Oidc;

/// <summary>What the end-session endpoint does: redirect to the client, show the signed-out page, or refuse.</summary>
internal union EndSessionOutcome(PostLogoutRedirect, SignedOutWithoutRedirect, LogoutRejected);
