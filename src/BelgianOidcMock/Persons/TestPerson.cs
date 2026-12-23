namespace BelgianOidcMock.Persons;

using System.Text.Json.Nodes;
using BelgianOidcMock.Constants.Oidc;

/// <summary>A fake person. <see cref="Claims"/> holds the claims exactly as they are returned, broken ones included.</summary>
internal sealed record TestPerson(string Id, string Description, bool Broken, string? Role, JsonObject Claims)
{
    public string? Gender => Claims[ClaimNames.Gender].AsString();
}
