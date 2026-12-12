namespace BelgianOidcMock.Startup;

using BelgianOidcMock.Access;
using BelgianOidcMock.Constants.Web;
using BelgianOidcMock.Oidc;
using BelgianOidcMock.Persons;
using Microsoft.Extensions.Options;

/// <summary>Sets up the request pipeline and the endpoints.</summary>
internal static class MockPipeline
{
    public static WebApplication UseMock(this WebApplication app)
    {
        // Fail at start, not at the first sign-in, when the persons file or the signing key is wrong.
        _ = app.Services.GetRequiredService<PersonCatalog>();
        _ = app.Services.GetRequiredService<SigningKeys>();

        WarnWhenOpen(app);

        app.UseStaticFiles();
        app.UseAccessGate();
        app.MapAccessEndpoints();
        app.MapSiteEndpoints();
        app.MapOidcEndpoints();
        return app;
    }

    /// <summary>A configured issuer off localhost without a gate is fine for a public demo, but worth a warning.</summary>
    private static void WarnWhenOpen(WebApplication app)
    {
        MockOptions options = app.Services.GetRequiredService<IOptions<MockOptions>>().Value;
        if (string.IsNullOrEmpty(options.AccessPassword)
            && Uri.TryCreate(options.Issuer, UriKind.Absolute, out Uri? issuer)
            && !issuer.IsLoopback)
        {
            app.Logger.LogWarning(Messages.LogNoAccessGate, options.Issuer);
        }
    }
}
