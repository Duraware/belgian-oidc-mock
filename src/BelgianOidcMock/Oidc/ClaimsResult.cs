namespace BelgianOidcMock.Oidc;

using System.Text.Json.Nodes;

/// <summary>The claims of a sign-in, or why there are none.</summary>
internal sealed record ClaimsResult(JsonObject? Claims, string? Problem)
{
    public static ClaimsResult Success(JsonObject claims) => new(claims, null);

    public static ClaimsResult Failure(string problem) => new(null, problem);
}
