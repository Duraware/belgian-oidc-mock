namespace BelgianOidcMock.Startup;

using BelgianOidcMock.Oidc;
using BelgianOidcMock.Persons;

/// <summary>Sets up the request pipeline and the endpoints.</summary>
internal static class MockPipeline
{
    public static WebApplication UseMock(this WebApplication app)
    {
        // Fail at start, not at the first sign-in, when the persons file or the signing key is wrong.
        _ = app.Services.GetRequiredService<PersonCatalog>();
        _ = app.Services.GetRequiredService<SigningKeys>();

        app.UseStaticFiles();
        app.MapSiteEndpoints();
        app.MapOidcEndpoints();
        return app;
    }
}
