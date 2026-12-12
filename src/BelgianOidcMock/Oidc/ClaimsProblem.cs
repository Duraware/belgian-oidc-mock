namespace BelgianOidcMock.Oidc;

/// <summary>Why no claims could be made; sent to the client as <c>invalid_request</c>.</summary>
internal sealed record ClaimsProblem(string Message);
