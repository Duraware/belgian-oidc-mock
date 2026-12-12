namespace BelgianOidcMock.Oidc;

using System.Globalization;
using System.Text.Json.Nodes;
using BelgianOidcMock.Constants.Mock;
using BelgianOidcMock.Constants.Oidc;
using BelgianOidcMock.Constants.Web;
using BelgianOidcMock.Persons;

/// <summary>Builds the claims of a sign-in: a test person or a custom one, then the <c>mock_*</c> overrides.</summary>
internal static class ClaimsBuilder
{
    /// <summary>The claims a <c>mock_&lt;claim&gt;</c> parameter may set.</summary>
    public static readonly IReadOnlyList<string> Overridable = [ClaimNames.Subject, .. ClaimNames.Profile];

    public static ClaimsOutcome Build(
        PersonChoice choice, SignInMethod method, AuthorizeParameters parameters, PersonCatalog persons, bool allowOverrides)
    {
        ClaimsOutcome start = choice switch
        {
            KnownPerson known => FromTestPerson(known.Id, method, persons),
            CustomPerson => FromCustomParameters(method, parameters),
            CancelledSignIn cancelled => cancelled,
        };
        if (start is not ResolvedClaims resolved)
        {
            return start;
        }

        JsonObject claims = resolved.Claims;

        List<string> overrides = [.. Overridable.Where(claim => parameters[MockParameterNames.OverridePrefix + claim] is not null)];
        string[] omit = (parameters[MockParameterNames.Omit] ?? string.Empty)
            .Split(TextValues.ListSeparator, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if ((overrides.Count > 0 || omit.Length > 0) && !allowOverrides)
        {
            return new ClaimsProblem(Messages.OverridesDisabled);
        }

        foreach (string claim in overrides)
        {
            claims[claim] = parameters[MockParameterNames.OverridePrefix + claim];
        }

        if (!overrides.Contains(ClaimNames.Name)
            && (overrides.Contains(ClaimNames.GivenName) || overrides.Contains(ClaimNames.FamilyName)))
        {
            claims[ClaimNames.Name] = FullName(claims[ClaimNames.GivenName].AsString(), claims[ClaimNames.FamilyName].AsString());
        }

        foreach (string claim in omit)
        {
            if (claim == ClaimNames.Subject)
            {
                return new ClaimsProblem(Messages.SubjectCannotBeOmitted);
            }

            claims.Remove(claim);
        }

        return new ResolvedClaims(claims);
    }

    private static ClaimsOutcome FromCustomParameters(SignInMethod method, AuthorizeParameters parameters)
    {
        string given = parameters[MockParameterNames.CustomGivenName]?.Trim() ?? string.Empty;
        string family = parameters[MockParameterNames.CustomFamilyName]?.Trim() ?? string.Empty;
        string birthdate = parameters[MockParameterNames.CustomBirthdate]?.Trim() ?? string.Empty;
        string gender = parameters[MockParameterNames.CustomGender]?.Trim() ?? string.Empty;
        if (given.Length == 0 && family.Length == 0)
        {
            return new ClaimsProblem(Messages.CustomPersonIncomplete);
        }

        string key = string.Join(TextValues.CustomKeySeparator, PersonIds.Custom, given, family, birthdate);
        JsonObject claims = new()
        {
            [ClaimNames.Subject] = PersonCatalog.SubjectFor(method, key),
            [ClaimNames.Name] = FullName(given, family),
            [ClaimNames.GivenName] = given,
            [ClaimNames.FamilyName] = family,
        };
        if (birthdate.Length > 0)
        {
            claims[ClaimNames.Birthdate] = birthdate;
        }

        if (gender.Length > 0)
        {
            claims[ClaimNames.Gender] = gender;
        }

        return new ResolvedClaims(claims);
    }

    private static ClaimsOutcome FromTestPerson(string personId, SignInMethod method, PersonCatalog persons)
    {
        TestPerson? person = persons.Find(personId);
        if (person is null)
        {
            return new ClaimsProblem(string.Format(CultureInfo.InvariantCulture, Messages.UnknownPersonFormat, personId));
        }

        JsonObject claims = new() { [ClaimNames.Subject] = PersonCatalog.SubjectFor(method, person.Id) };
        foreach (KeyValuePair<string, JsonNode?> claim in persons.ResolveClaims(person))
        {
            claims[claim.Key] = claim.Value?.DeepClone();
        }

        return new ResolvedClaims(claims);
    }

    private static string FullName(string? given, string? family) =>
        string.Join(TextValues.NameSeparator, given, family).Trim();
}
