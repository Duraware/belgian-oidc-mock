using BelgianOidcMock.Persons;
using Microsoft.Extensions.DependencyInjection;

namespace BelgianOidcMock.Tests;

public sealed class PersonCatalogTests(MockFactory factory) : IClassFixture<MockFactory>
{
    private readonly PersonCatalog persons = factory.Services.GetRequiredService<PersonCatalog>();

    [Fact]
    public void Has_ten_women_ten_men_and_ten_broken_persons()
    {
        Assert.Equal(10, persons.All.Count(p => !p.Broken && p.Gender == "female"));
        Assert.Equal(10, persons.All.Count(p => !p.Broken && p.Gender == "male"));
        Assert.Equal(10, persons.All.Count(p => p.Broken));
    }

    [Fact]
    public void Every_valid_person_has_all_five_profile_claims_as_strings()
    {
        foreach (var person in persons.All.Where(p => !p.Broken))
        {
            var claims = persons.ResolveClaims(person);
            foreach (var claim in new[] { "name", "given_name", "family_name", "birthdate", "gender" })
            {
                Assert.False(string.IsNullOrWhiteSpace(claims[claim]?.GetValue<string>()), $"{person.Id} has no {claim}");
            }

            Assert.True(DateOnly.TryParseExact(claims["birthdate"]!.GetValue<string>(), "yyyy-MM-dd", out _), $"{person.Id} birthdate");
        }
    }

    [Fact]
    public void Subjects_are_unique()
    {
        var subjects = persons.All.SelectMany(p => new[] { PersonCatalog.SubjectFor("itsme", p.Id), PersonCatalog.SubjectFor("eid", p.Id) }).ToList();

        Assert.Equal(subjects.Count, subjects.Distinct().Count());
    }
}
