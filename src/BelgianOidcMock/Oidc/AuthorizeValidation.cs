namespace BelgianOidcMock.Oidc;

/// <summary>The result of checking an authorization request.</summary>
internal union AuthorizeValidation(ValidatedRequest, RejectedRequest);
