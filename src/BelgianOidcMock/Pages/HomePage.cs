using System.Text;
using BelgianOidcMock.Oidc;
using BelgianOidcMock.Persons;
using static BelgianOidcMock.Pages.HtmlPages;

namespace BelgianOidcMock.Pages;

/// <summary>The start page: what this is, how to connect, and the test persons with their subjects.</summary>
public static class HomePage
{
    public static string Render(HttpContext http, MockOptions options, PersonCatalog persons)
    {
        var issuer = OidcEndpoints.IssuerOf(http.Request, options);
        var body = new StringBuilder();

        body.Append($"""
            <h1>Belgian OIDC mock</h1>
            <p>A mock OpenID Connect provider with fake Belgian test persons, for development, CI and test environments.
            It pretends to be an identity broker that offers itsme and the Belgian eID, and returns
            <code>sub</code>, <code>name</code>, <code>given_name</code>, <code>family_name</code>, <code>birthdate</code> and <code>gender</code>.</p>
            <p class="muted">Anyone can sign in as anyone here. Never trust this issuer in production.</p>

            <h2>Endpoints</h2>
            <div class="table-wrap"><table>
            <tr><th>Issuer</th><td><code>{E(issuer)}</code></td></tr>
            <tr><th>Discovery</th><td><a href="{E(issuer)}/.well-known/openid-configuration"><code>{E(issuer)}/.well-known/openid-configuration</code></a></td></tr>
            <tr><th>Test persons (JSON)</th><td><a href="{E(issuer)}/persons"><code>{E(issuer)}/persons</code></a></td></tr>
            </table></div>

            <h2>Connect an ASP.NET Core app</h2>
            <pre>builder.Services
                .AddAuthentication(o =&gt; {"{"} o.DefaultScheme = "Cookies"; o.DefaultChallengeScheme = "oidc"; {"}"})
                .AddCookie("Cookies")
                .AddOpenIdConnect("oidc", o =&gt;
                {"{"}
                    o.Authority = "{E(issuer)}";
                    o.ClientId = "local-dev";
                    o.ClientSecret = "local-dev-secret";
                    o.ResponseType = "code";
                    o.Scope.Add("profile");
                    o.MapInboundClaims = false;
                    o.ClaimActions.Remove("acr"); // keep acr: itsme or eid
                {"}"});</pre>

            <h2>Skip the sign-in page</h2>
            <p>Add these to the authorization request (in ASP.NET Core: <code>OnRedirectToIdentityProvider</code>):</p>
            <div class="table-wrap"><table>
            <tr><th>Parameter</th><th>Effect</th></tr>
            <tr><td><code>login_hint=p03</code></td><td>Signs in test person p03 at once</td></tr>
            <tr><td><code>acr_values=eid</code></td><td>Method <code>itsme</code> (default) or <code>eid</code>; returned in <code>acr</code></td></tr>
            <tr><td><code>mock_given_name=Jan</code></td><td>Overrides one claim: <code>mock_sub</code>, <code>mock_name</code>, <code>mock_given_name</code>, <code>mock_family_name</code>, <code>mock_birthdate</code>, <code>mock_gender</code></td></tr>
            <tr><td><code>mock_omit=gender,birthdate</code></td><td>Leaves claims out</td></tr>
            <tr><td><code>login_hint=custom&amp;custom_given_name=…</code></td><td>A custom person from <code>custom_given_name</code>, <code>custom_family_name</code>, <code>custom_birthdate</code>, <code>custom_gender</code></td></tr>
            <tr><td><code>mock_error=access_denied</code></td><td>Returns that error to the client</td></tr>
            </table></div>

            <h2>Test persons</h2>
            <p class="muted">Subjects are stable: the same on every start and every deployment.</p>
            <div class="table-wrap"><table>
            <tr><th>Id</th><th>name</th><th>birthdate</th><th>gender</th><th>sub (itsme)</th><th>sub (eid)</th><th>Notes</th></tr>
            """);

        foreach (var person in persons.All)
        {
            var claims = persons.ResolveClaims(person);
            body.Append($"""
                <tr><td><code>{E(person.Id)}</code></td><td>{E(claims["name"].ToDisplay())}</td><td>{E(claims["birthdate"].ToDisplay())}</td>
                <td>{E(claims["gender"].ToDisplay())}</td><td><code>{PersonCatalog.SubjectFor(SignInMethods.Itsme, person.Id)}</code></td>
                <td><code>{PersonCatalog.SubjectFor(SignInMethods.Eid, person.Id)}</code></td><td>{(person.Broken ? "<strong>Broken:</strong> " : "")}{E(person.Description)}</td></tr>
                """);
        }

        body.Append("</table></div>");
        return Layout(http, "Home", body.ToString());
    }
}
