using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Options;

namespace BelgianOidcMock.Persons;

/// <summary>A fake person. <see cref="Claims"/> holds the claims exactly as they are returned, broken ones included.</summary>
public sealed record TestPerson(string Id, string Description, bool Broken, JsonObject Claims)
{
    public string? Gender => Claims["gender"].AsString();
}

/// <summary>
/// The test persons: built in (<c>persons.json</c>) or from <see cref="MockOptions.PersonsFile"/>.
/// A birthdate may be a placeholder that stays correct over time: <c>@age:17</c> (always 17 years old)
/// or <c>@birthday:18</c> (turns 18 today).
/// </summary>
public sealed class PersonCatalog
{
    /// <summary>The person id that takes its claims from the <c>custom_*</c> parameters.</summary>
    public const string CustomPersonId = "custom";

    /// <summary>The person id that cancels the sign-in with <c>access_denied</c>.</summary>
    public const string CancelId = "cancel";

    private readonly Dictionary<string, TestPerson> byId;
    private readonly TimeProvider time;

    public PersonCatalog(IOptions<MockOptions> options, TimeProvider time)
    {
        this.time = time;
        All = Load(options.Value.PersonsFile);
        byId = new Dictionary<string, TestPerson>(StringComparer.OrdinalIgnoreCase);
        foreach (var person in All)
        {
            if (!byId.TryAdd(person.Id, person))
            {
                throw new InvalidDataException($"Test person id '{person.Id}' is used twice.");
            }
        }
    }

    public IReadOnlyList<TestPerson> All { get; }

    public DateOnly Today => DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);

    public TestPerson? Find(string? id) => id is not null && byId.TryGetValue(id, out var person) ? person : null;

    /// <summary>The person's claims with date placeholders filled in for today.</summary>
    public JsonObject ResolveClaims(TestPerson person)
    {
        var claims = (JsonObject)person.Claims.DeepClone();
        if (claims["birthdate"].AsString() is { } birthdate)
        {
            claims["birthdate"] = ResolveDate(birthdate, Today);
        }

        return claims;
    }

    public static string ResolveDate(string value, DateOnly today)
    {
        if (TryPlaceholder(value, "@age:", out var years))
        {
            return Format(today.AddYears(-years).AddMonths(-6));
        }

        if (TryPlaceholder(value, "@birthday:", out years))
        {
            return Format(today.AddYears(-years));
        }

        return value;
    }

    /// <summary>
    /// A stable, opaque subject per person and method: the same person gets a different <c>sub</c> with itsme
    /// than with the eID, as with a real identity broker, and the same one after every restart.
    /// </summary>
    public static string SubjectFor(string method, string personKey)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"{method}:{personKey}"));
        return Convert.ToHexStringLower(hash.AsSpan(0, 16));
    }

    private static string Format(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static bool TryPlaceholder(string value, string prefix, out int years)
    {
        years = 0;
        return value.StartsWith(prefix, StringComparison.Ordinal)
            && int.TryParse(value.AsSpan(prefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out years);
    }

    private static List<TestPerson> Load(string? path)
    {
        using var stream = path is null
            ? typeof(PersonCatalog).Assembly.GetManifestResourceStream("BelgianOidcMock.persons.json")
                ?? throw new InvalidOperationException("The built-in persons.json resource is missing.")
            : File.OpenRead(path);

        var root = JsonNode.Parse(stream) as JsonObject
            ?? throw new InvalidDataException("The persons file must be a JSON object.");
        var items = root["persons"] as JsonArray
            ?? throw new InvalidDataException("The persons file needs a 'persons' array.");

        var persons = new List<TestPerson>();
        foreach (var item in items)
        {
            if (item is not JsonObject entry || entry["id"].AsString() is not { Length: > 0 } id || entry["claims"] is not JsonObject claims)
            {
                throw new InvalidDataException("Every person needs an 'id' and a 'claims' object.");
            }

            if (id.Equals(CustomPersonId, StringComparison.OrdinalIgnoreCase) || id.Equals(CancelId, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException($"'{id}' is reserved and cannot be a person id.");
            }

            var broken = entry["broken"] is JsonValue flag && flag.TryGetValue(out bool value) && value;
            persons.Add(new TestPerson(id, entry["description"].AsString() ?? "", broken, (JsonObject)claims.DeepClone()));
        }

        return persons;
    }
}

internal static class JsonNodeExtensions
{
    /// <summary>The node's value when it is a JSON string, otherwise <c>null</c>.</summary>
    public static string? AsString(this JsonNode? node) =>
        node is JsonValue value && value.TryGetValue(out string? text) ? text : null;

    /// <summary>The node as text for display: strings as they are, anything else as JSON, missing as "—".</summary>
    public static string ToDisplay(this JsonNode? node) =>
        node is null ? "—" : node.AsString() ?? node.ToJsonString();
}
