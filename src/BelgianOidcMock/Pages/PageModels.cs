namespace BelgianOidcMock.Pages;

using System.Text.Json.Nodes;
using BelgianOidcMock.Constants.Mock;
using BelgianOidcMock.Constants.Oidc;
using BelgianOidcMock.Persons;

/// <summary>Turns the mock's internal types into the public models the pages take.</summary>
internal static class PageModels
{
    public static IReadOnlyList<PersonRow> PersonRows(PersonCatalog persons) =>
        [.. persons.All.Select(person => PersonRow(persons, person))];

    private static PersonRow PersonRow(PersonCatalog persons, TestPerson person)
    {
        JsonObject claims = persons.ResolveClaims(person);
        return new PersonRow(
            person.Id,
            person.Description,
            person.Broken,
            person.Role,
            person.Gender,
            claims[ClaimNames.Name].ToDisplay(),
            claims[ClaimNames.Birthdate].ToDisplay(),
            claims[ClaimNames.Gender].ToDisplay(),
            PersonCatalog.SubjectFor(SignInMethod.Itsme, person.Id),
            PersonCatalog.SubjectFor(SignInMethod.Eid, person.Id));
    }
}
