using System.Text.Json.Nodes;
using BelgianOidcMock.Persons;
using Microsoft.Extensions.Primitives;

namespace BelgianOidcMock.Oidc;

/// <summary>The parameters of an authorization request, from the query string or a form post.</summary>
public sealed class AuthorizeParameters
{
    /// <summary>Fields of the sign-in page itself; they are not part of the original request.</summary>
    private static readonly string[] PageFields = ["mock_person", "mock_method"];

    private readonly Dictionary<string, string> values;

    public AuthorizeParameters(IEnumerable<KeyValuePair<string, StringValues>> source) =>
        values = source.ToDictionary(kv => kv.Key, kv => kv.Value.ToString(), StringComparer.Ordinal);

    public string? this[string name] => values.TryGetValue(name, out var value) ? value : null;

    /// <summary>The original request parameters, to carry through the sign-in page as hidden fields.</summary>
    public IEnumerable<KeyValuePair<string, string>> RequestValues =>
        values.Where(kv => !PageFields.Contains(kv.Key) && !kv.Key.StartsWith("custom_", StringComparison.Ordinal));

    public static async Task<AuthorizeParameters> ReadAsync(HttpRequest request)
    {
        if (HttpMethods.IsPost(request.Method) && request.HasFormContentType)
        {
            return new AuthorizeParameters(await request.ReadFormAsync());
        }

        return new AuthorizeParameters(request.Query);
    }
}

/// <summary>An authorization request whose client and redirect URI were checked.</summary>
public sealed record ValidatedRequest(
    MockClient Client,
    string RedirectUri,
    string ResponseMode,
    string Scope,
    string? State,
    string? Nonce,
    string? CodeChallenge,
    string? CodeChallengeMethod);

/// <summary>Builds the claims of a sign-in: a test person or a custom one, then the <c>mock_*</c> overrides.</summary>
public static class ClaimsBuilder
{
    /// <summary>The claims a <c>mock_&lt;claim&gt;</c> parameter may set.</summary>
    public static readonly IReadOnlyList<string> Overridable = ["sub", .. ProfileClaims.All];

    public static (JsonObject? Claims, string? Problem) Build(
        string personId, string method, AuthorizeParameters parameters, PersonCatalog persons, bool allowOverrides)
    {
        JsonObject claims;
        if (personId.Equals(PersonCatalog.CustomPersonId, StringComparison.OrdinalIgnoreCase))
        {
            var given = parameters["custom_given_name"]?.Trim() ?? "";
            var family = parameters["custom_family_name"]?.Trim() ?? "";
            var birthdate = parameters["custom_birthdate"]?.Trim() ?? "";
            var gender = parameters["custom_gender"]?.Trim() ?? "";
            if (given.Length == 0 && family.Length == 0)
            {
                return (null, "A custom person needs a given name or a family name (custom_given_name, custom_family_name).");
            }

            claims = new JsonObject
            {
                ["sub"] = PersonCatalog.SubjectFor(method, $"custom|{given}|{family}|{birthdate}"),
                ["name"] = $"{given} {family}".Trim(),
                ["given_name"] = given,
                ["family_name"] = family,
            };
            if (birthdate.Length > 0)
            {
                claims["birthdate"] = birthdate;
            }

            if (gender.Length > 0)
            {
                claims["gender"] = gender;
            }
        }
        else
        {
            var person = persons.Find(personId);
            if (person is null)
            {
                return (null, $"Unknown test person '{personId}'. GET /persons lists them.");
            }

            claims = new JsonObject { ["sub"] = PersonCatalog.SubjectFor(method, person.Id) };
            foreach (var (name, value) in persons.ResolveClaims(person))
            {
                claims[name] = value?.DeepClone();
            }
        }

        var overrides = Overridable.Where(claim => parameters[$"mock_{claim}"] is not null).ToList();
        var omit = (parameters["mock_omit"] ?? "").Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if ((overrides.Count > 0 || omit.Length > 0) && !allowOverrides)
        {
            return (null, "Claim overrides are turned off on this mock (Mock:AllowClaimOverrides).");
        }

        foreach (var claim in overrides)
        {
            claims[claim] = parameters[$"mock_{claim}"];
        }

        if (!overrides.Contains("name") && (overrides.Contains("given_name") || overrides.Contains("family_name")))
        {
            claims["name"] = $"{claims["given_name"].AsString()} {claims["family_name"].AsString()}".Trim();
        }

        foreach (var claim in omit)
        {
            if (claim == "sub")
            {
                return (null, "The sub claim cannot be omitted.");
            }

            claims.Remove(claim);
        }

        return (claims, null);
    }
}
