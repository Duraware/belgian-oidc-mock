namespace BelgianOidcMock.Tests;

using System.Globalization;
using System.Text.Json.Nodes;
using BelgianOidcMock.Constants.Mock;
using BelgianOidcMock.Constants.Oidc;
using BelgianOidcMock.Persons;
using Microsoft.Extensions.DependencyInjection;

public sealed class PersonCatalogTests(MockFactory factory) : IClassFixture<MockFactory>
{
    private const int WomenAndMenEach = 17;
    private const int BrokenPersons = 10;

    private readonly PersonCatalog persons = factory.Services.GetRequiredService<PersonCatalog>();

    [Fact]
    public void Has_seventeen_women_seventeen_men_and_ten_broken_persons()
    {
        Assert.Equal(WomenAndMenEach, persons.All.Count(person => !person.Broken && person.Gender == Genders.Female));
        Assert.Equal(WomenAndMenEach, persons.All.Count(person => !person.Broken && person.Gender == Genders.Male));
        Assert.Equal(BrokenPersons, persons.All.Count(person => person.Broken));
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
    [InlineData(SignInMethod.Itsme, "p10", "276dc54aec3076d9ccd143d9cc1d2ad5")]
    [InlineData(SignInMethod.Itsme, "p17", "40ef67b87370fc1a27916a89b496a803")]
    [InlineData(SignInMethod.Eid, "p17", "6822bbc294c6d3939528c1e4a6a05cdf")]
    [InlineData(SignInMethod.Itsme, "p20", "1c84352c3294092616371609143c361d")]
    [InlineData(SignInMethod.Eid, "b03", "b861a14bd453ea3e35694fc0cf6a2d59")]
    public void Subjects_never_change(SignInMethod method, string personId, string subject)
    {
        Assert.Equal(subject, PersonCatalog.SubjectFor(method, personId));
    }

    /// <summary>The persons before p21 keep their place: new persons are only ever added after them.</summary>
    [Fact]
    public void Existing_persons_keep_their_order()
    {
        string[] first = [.. Enumerable.Range(1, 26).Select(number => string.Create(CultureInfo.InvariantCulture, $"p{number:00}"))];

        Assert.Equal(first, persons.All.Take(first.Length).Select(person => person.Id));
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
