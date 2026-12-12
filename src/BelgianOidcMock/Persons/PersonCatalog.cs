namespace BelgianOidcMock.Persons;

using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using BelgianOidcMock.Constants.Mock;
using BelgianOidcMock.Constants.Oidc;
using BelgianOidcMock.Constants.Web;
using Microsoft.Extensions.Options;

/// <summary>
/// The test persons: built in (<c>persons.json</c>) or from <see cref="MockOptions.PersonsFile"/>.
/// A birthdate may be a placeholder that stays correct over time: <c>@age:17</c> (always 17 years old)
/// or <c>@birthday:18</c> (turns 18 today).
/// </summary>
internal sealed class PersonCatalog
{
    private readonly Dictionary<string, TestPerson> byId = new(StringComparer.OrdinalIgnoreCase);
    private readonly TimeProvider time;

    public PersonCatalog(IOptions<MockOptions> options, TimeProvider time)
    {
        this.time = time;
        All = Load(options.Value.PersonsFile);
        foreach (TestPerson person in All)
        {
            if (!byId.TryAdd(person.Id, person))
            {
                throw new InvalidDataException(string.Format(CultureInfo.InvariantCulture, Messages.PersonIdDuplicateFormat, person.Id));
            }
        }
    }

    public IReadOnlyList<TestPerson> All { get; }

    public DateOnly Today => DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);

    public TestPerson? Find(string? id) => id is not null && byId.TryGetValue(id, out TestPerson? person) ? person : null;

    /// <summary>The person's claims with date placeholders filled in for today.</summary>
    public JsonObject ResolveClaims(TestPerson person)
    {
        JsonObject claims = (JsonObject)person.Claims.DeepClone();
        if (claims[ClaimNames.Birthdate].AsString() is { } birthdate)
        {
            claims[ClaimNames.Birthdate] = ResolveDate(birthdate, Today);
        }

        return claims;
    }

    public static string ResolveDate(string value, DateOnly today)
    {
        if (TryPlaceholder(value, PersonFile.AgePlaceholder, out int years))
        {
            return Format(today.AddYears(-years).AddMonths(-6));
        }

        if (TryPlaceholder(value, PersonFile.BirthdayPlaceholder, out years))
        {
            return Format(today.AddYears(-years));
        }

        return value;
    }

    /// <summary>
    /// A stable, opaque subject per person and method: the same person gets a different <c>sub</c> with itsme
    /// than with the eID, as with a real identity broker, and the same one after every restart.
    /// </summary>
    public static string SubjectFor(SignInMethod method, string personKey)
    {
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(
            string.Format(CultureInfo.InvariantCulture, TextValues.SubjectSourceFormat, method.ToValue(), personKey)));
        return Convert.ToHexStringLower(hash.AsSpan(0, 16));
    }

    private static string Format(DateOnly date) => date.ToString(PersonFile.DateFormat, CultureInfo.InvariantCulture);

    private static bool TryPlaceholder(string value, string prefix, out int years)
    {
        years = 0;
        return value.StartsWith(prefix, StringComparison.Ordinal)
            && int.TryParse(value.AsSpan(prefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out years);
    }

    private static List<TestPerson> Load(string? path)
    {
        using Stream stream = path is null
            ? typeof(PersonCatalog).Assembly.GetManifestResourceStream(PersonFile.ResourceName)
                ?? throw new InvalidOperationException(Messages.PersonsResourceMissing)
            : File.OpenRead(path);

        JsonObject root = JsonNode.Parse(stream) as JsonObject ?? throw new InvalidDataException(Messages.PersonsFileNotObject);
        JsonArray items = root[PersonFile.Persons] as JsonArray ?? throw new InvalidDataException(Messages.PersonsArrayMissing);

        List<TestPerson> persons = [];
        foreach (JsonNode? item in items)
        {
            if (item is not JsonObject entry
                || entry[PersonFile.Id].AsString() is not { Length: > 0 } id
                || entry[PersonFile.Claims] is not JsonObject claims)
            {
                throw new InvalidDataException(Messages.PersonInvalid);
            }

            if (id.Equals(PersonIds.Custom, StringComparison.OrdinalIgnoreCase) || id.Equals(PersonIds.Cancel, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException(string.Format(CultureInfo.InvariantCulture, Messages.PersonIdReservedFormat, id));
            }

            bool broken = entry[PersonFile.Broken] is JsonValue flag && flag.TryGetValue(out bool value) && value;
            string description = entry[PersonFile.Description].AsString() ?? string.Empty;
            persons.Add(new TestPerson(id, description, broken, (JsonObject)claims.DeepClone()));
        }

        return persons;
    }
}
