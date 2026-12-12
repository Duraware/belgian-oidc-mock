namespace BelgianOidcMock.Tests;

using System.Globalization;
using System.Text.Json.Nodes;
using BelgianOidcMock.Constants.Mock;
using BelgianOidcMock.Constants.Oidc;
using BelgianOidcMock.Persons;
using Microsoft.Extensions.DependencyInjection;

public sealed class PersonCatalogTests(MockFactory factory) : IClassFixture<MockFactory>
{
    private const int PersonsPerGroup = 10;

    private readonly PersonCatalog persons = factory.Services.GetRequiredService<PersonCatalog>();

    [Fact]
    public void Has_ten_women_ten_men_and_ten_broken_persons()
    {
        Assert.Equal(PersonsPerGroup, persons.All.Count(person => !person.Broken && person.Gender == Genders.Female));
        Assert.Equal(PersonsPerGroup, persons.All.Count(person => !person.Broken && person.Gender == Genders.Male));
        Assert.Equal(PersonsPerGroup, persons.All.Count(person => person.Broken));
    }

    [Fact]
    public void Every_valid_person_has_all_five_profile_claims_as_strings()
    {
        foreach (TestPerson person in persons.All.Where(person => !person.Broken))
        {
            JsonObject claims = persons.ResolveClaims(person);
            foreach (string claim in ClaimNames.Profile)
            {
                Assert.False(string.IsNullOrWhiteSpace(claims[claim]?.GetValue<string>()), $"{person.Id} has no {claim}");
            }

            string birthdate = claims[ClaimNames.Birthdate]!.GetValue<string>();
            Assert.True(
                DateOnly.TryParseExact(birthdate, PersonFile.DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out _),
                $"{person.Id} birthdate");
        }
    }

    /// <summary>
    /// Fixed values on purpose: apps store these subjects, so a change to how they are computed must fail a test,
    /// not only change the values the other tests compute with the same code.
    /// </summary>
    [Theory]
    [InlineData(SignInMethod.Itsme, "p01", "eda04b6d8b434245e4d750d917d0e5df")]
    [InlineData(SignInMethod.Eid, "p01", "f30405c9c033b06640463e248e5cf382")]
    public void Subjects_never_change(SignInMethod method, string personId, string subject)
    {
        Assert.Equal(subject, PersonCatalog.SubjectFor(method, personId));
    }

    [Fact]
    public void Subjects_are_unique()
    {
        List<string> subjects =
        [
            .. persons.All.SelectMany(person => new[]
            {
                PersonCatalog.SubjectFor(SignInMethod.Itsme, person.Id),
                PersonCatalog.SubjectFor(SignInMethod.Eid, person.Id),
            }),
        ];

        Assert.Equal(subjects.Count, subjects.Distinct().Count());
    }
}
