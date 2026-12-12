namespace BelgianOidcMock.Oidc;

using BelgianOidcMock.Persons;

/// <summary>The result of building the claims of a sign-in: claims, a problem, or a cancelled sign-in.</summary>
internal union ClaimsOutcome(ResolvedClaims, ClaimsProblem, CancelledSignIn);
