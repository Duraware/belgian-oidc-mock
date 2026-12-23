namespace BelgianOidcMock.Startup;

using System.Text.Json.Nodes;
using BelgianOidcMock.Constants.Mock;
using BelgianOidcMock.Constants.Oidc;
using BelgianOidcMock.Constants.Web;
using BelgianOidcMock.Oidc;
using BelgianOidcMock.Pages;
using BelgianOidcMock.Persons;
using Microsoft.Extensions.Options;

/// <summary>The endpoints around the protocol: home page, test persons and health.</summary>
internal static class SiteEndpoints
{
    public static IEndpointRouteBuilder MapSiteEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet(EndpointPaths.Home, Home);
        app.MapGet(EndpointPaths.Persons, Persons);
        app.MapGet(EndpointPaths.Health, () => Results.Text(HttpValues.HealthyText));
        return app;
    }

    private static IResult Home(HttpContext http, IOptions<MockOptions> options, PersonCatalog persons) =>
        PageResults.Page<HomePage>(http, new Dictionary<string, object?>
        {
            [nameof(HomePage.Issuer)] = OidcEndpoints.IssuerOf(http.Request, options.Value),
            [nameof(HomePage.Persons)] = PageModels.PersonRows(persons),
        });

    private static IResult Persons(PersonCatalog persons)
    {
        JsonArray list = [];
        foreach (TestPerson person in persons.All)
        {
            list.Add(new JsonObject
            {
                [PersonFile.Id] = person.Id,
                [PersonFile.Description] = person.Description,
                [PersonFile.Broken] = person.Broken,
                [PersonFile.Role] = person.Role,
                [ClaimNames.Subject] = new JsonObject
                {
                    [SignInMethodValues.Itsme] = PersonCatalog.SubjectFor(SignInMethod.Itsme, person.Id),
                    [SignInMethodValues.Eid] = PersonCatalog.SubjectFor(SignInMethod.Eid, person.Id),
                },
                [PersonFile.Claims] = persons.ResolveClaims(person),
            });
        }

        return Results.Json(list);
    }
}
