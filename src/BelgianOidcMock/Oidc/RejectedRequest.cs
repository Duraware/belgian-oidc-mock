namespace BelgianOidcMock.Oidc;

/// <summary>
/// An authorization request that failed validation, with the response to send: an error page when the client
/// or redirect URI is wrong, otherwise an error sent back to the client.
/// </summary>
internal sealed record RejectedRequest(IResult Response);
