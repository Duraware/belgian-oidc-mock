using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Encodings.Web;
using System.Text.Unicode;
using BelgianOidcMock;
using BelgianOidcMock.Oidc;
using BelgianOidcMock.Pages;
using BelgianOidcMock.Persons;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddOptions<MockOptions>()
    .Bind(builder.Configuration.GetSection(MockOptions.Section))
    .PostConfigure(options =>
    {
        if (!string.IsNullOrWhiteSpace(options.ClientsJson))
        {
            options.Clients.AddRange(
                JsonSerializer.Deserialize<List<MockClient>>(options.ClientsJson, new JsonSerializerOptions(JsonSerializerDefaults.Web)) ?? []);
        }
    })
    .Validate(
        options => options.Clients.All(c => !string.IsNullOrWhiteSpace(c.ClientId) && c.RedirectUris.Count > 0),
        "Every client needs a ClientId and at least one RedirectUri.")
    .Validate(options => options.TokenLifetimeMinutes > 0 && options.CodeLifetimeSeconds > 0, "Lifetimes must be positive.")
    .ValidateOnStart();

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<PersonCatalog>();
builder.Services.AddSingleton<SigningKeys>();
builder.Services.AddSingleton<ClientRegistry>();
builder.Services.AddSingleton<AuthorizationCodeStore>();
builder.Services.AddSingleton<TokenFactory>();

// Pages are Razor components rendered from the endpoints (static server rendering, no Blazor interactivity).
builder.Services.AddRazorComponents();
builder.Services.AddHttpContextAccessor();

// Razor encodes all output; let letters such as é and ı through as they are instead of as &#xE9;.
builder.Services.AddSingleton(HtmlEncoder.Create(UnicodeRanges.All));

var app = builder.Build();

// Fail at start, not at the first sign-in, when the persons file or the signing key is wrong.
_ = app.Services.GetRequiredService<PersonCatalog>();
_ = app.Services.GetRequiredService<SigningKeys>();

app.UseStaticFiles();

app.MapGet("/", (HttpContext http, IOptions<MockOptions> options, PersonCatalog persons) =>
    PageResults.Page<HomePage>(http, new Dictionary<string, object?>
    {
        [nameof(HomePage.Issuer)] = OidcEndpoints.IssuerOf(http.Request, options.Value),
        [nameof(HomePage.Catalog)] = persons,
    }));

app.MapGet("/persons", (PersonCatalog persons) => Results.Json(new JsonArray([.. persons.All.Select(person => (JsonNode?)new JsonObject
{
    ["id"] = person.Id,
    ["description"] = person.Description,
    ["broken"] = person.Broken,
    ["sub"] = new JsonObject
    {
        [SignInMethods.Itsme] = PersonCatalog.SubjectFor(SignInMethods.Itsme, person.Id),
        [SignInMethods.Eid] = PersonCatalog.SubjectFor(SignInMethods.Eid, person.Id),
    },
    ["claims"] = persons.ResolveClaims(person),
})])));

app.MapGet("/healthz", () => Results.Text("ok"));
app.MapOidcEndpoints();

app.Run();

/// <summary>The entry point; public so integration tests can host the app.</summary>
public partial class Program;
