namespace BelgianOidcMock.Oidc;

using System.Text.Json.Nodes;

/// <summary>The claims to put in the tokens.</summary>
internal sealed record ResolvedClaims(JsonObject Claims);
