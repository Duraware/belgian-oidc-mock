namespace BelgianOidcMock.Tests;

using System.Text.Json.Nodes;
using BelgianOidcMock.Constants.Mock;
using BelgianOidcMock.Constants.Oidc;
using BelgianOidcMock.Persons;

/// <summary>Persons p21 to p26: plain, valid persons that sign in like the others, with both methods.</summary>
public sealed class AddedPersonsTests(MockFactory factory) : IClassFixture<MockFactory>
{
    private readonly HttpClient mock = factory.CreateMockClient();

    [Theory]
    [InlineData("p21", "Els", "Maes", "1975-06-15", Genders.Female)]
    [InlineData("p22", "Tom", "Claes", "1980-01-01", Genders.Male)]
    [InlineData("p23", "Sofie", "Wouters", "1990-09-20", Genders.Female)]
    [InlineData("p24", "Jan", "Willems", "1992-02-11", Genders.Male)]
    [InlineData("p25", "Mia", "Jacobs", "1983-11-05", Genders.Female)]
    [InlineData("p26", "Bart", "Janssens", "1990-06-30", Genders.Male)]
    public async Task Signs_in_with_both_methods_with_a_stable_subject_per_method(
        string personId, string givenName, string familyName, string birthdate, string gender)
    {
        JsonObject itsme = await SignInAsync(personId, SignInMethod.Itsme);
        JsonObject eid = await SignInAsync(personId, SignInMethod.Eid);
        JsonObject itsmeAgain = await SignInAsync(personId, SignInMethod.Itsme);
        JsonObject eidAgain = await SignInAsync(personId, SignInMethod.Eid);

        foreach ((JsonObject token, SignInMethod method) in new[] { (itsme, SignInMethod.Itsme), (eid, SignInMethod.Eid) })
        {
            Assert.Equal(givenName + " " + familyName, token[ClaimNames.Name]!.GetValue<string>());
            Assert.Equal(givenName, token[ClaimNames.GivenName]!.GetValue<string>());
            Assert.Equal(familyName, token[ClaimNames.FamilyName]!.GetValue<string>());
            Assert.Equal(birthdate, token[ClaimNames.Birthdate]!.GetValue<string>());
            Assert.Equal(gender, token[ClaimNames.Gender]!.GetValue<string>());
            Assert.Equal(method.ToValue(), token[ClaimNames.AuthenticationContext]!.GetValue<string>());
            Assert.Equal(PersonCatalog.SubjectFor(method, personId), token[ClaimNames.Subject]!.GetValue<string>());
        }

        Assert.NotEqual(itsme[ClaimNames.Subject]!.GetValue<string>(), eid[ClaimNames.Subject]!.GetValue<string>());
        Assert.Equal(itsme[ClaimNames.Subject]!.GetValue<string>(), itsmeAgain[ClaimNames.Subject]!.GetValue<string>());
        Assert.Equal(eid[ClaimNames.Subject]!.GetValue<string>(), eidAgain[ClaimNames.Subject]!.GetValue<string>());
    }

    /// <summary>Fixed values, as for the older persons: apps will store these subjects.</summary>
    [Theory]
    [InlineData(SignInMethod.Itsme, "p21", "fa76151cec562a4a7c56b7aa2cc5d2e9")]
    [InlineData(SignInMethod.Eid, "p21", "4d2893eaca1e9bbc9ab326f703002cbc")]
    [InlineData(SignInMethod.Itsme, "p26", "c4497e09ad67954d4d5b045873aad9bc")]
    [InlineData(SignInMethod.Eid, "p26", "f2c7e42f9251f9b586d7b7c2d86d0633")]
    public void Subjects_are_fixed(SignInMethod method, string personId, string subject)
    {
        Assert.Equal(subject, PersonCatalog.SubjectFor(method, personId));
    }

    private Task<JsonObject> SignInAsync(string personId, SignInMethod method) =>
        Rp.IdTokenAsync(mock, new Dictionary<string, string?>
        {
            [OidcParameterNames.LoginHint] = personId,
            [OidcParameterNames.AcrValues] = method.ToValue(),
        });
}
