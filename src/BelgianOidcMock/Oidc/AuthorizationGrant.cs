namespace BelgianOidcMock.Oidc;

using System.Text.Json.Nodes;
using BelgianOidcMock.Constants.Mock;

/// <summary>What an authorization code stands for until the client redeems it.</summary>
internal sealed record AuthorizationGrant(
    string ClientId,
    string RedirectUri,
    string Scope,
    string? Nonce,
    string? CodeChallenge,
    string? CodeChallengeMethod,
    SignInMethod Method,
    string PersonId,
    JsonObject Claims,
    DateTimeOffset AuthTime,
    DateTimeOffset ExpiresAt);
