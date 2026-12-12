namespace BelgianOidcMock.Startup;

using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;
using BelgianOidcMock.Access;
using BelgianOidcMock.Constants.Mock;
using BelgianOidcMock.Constants.Web;
using BelgianOidcMock.Oidc;
using BelgianOidcMock.Persons;

/// <summary>Registers the mock's options and services.</summary>
internal static class MockServices
{
    public static WebApplicationBuilder AddMockServices(this WebApplicationBuilder builder)
    {
        builder.Services
            .AddOptions<MockOptions>()
            .Bind(builder.Configuration.GetSection(ConfigurationNames.Section))
            .PostConfigure(AddClientsFromJson)
            .Validate(options => options.Clients.All(IsComplete), Messages.ClientsInvalid)
            .Validate(options => options.TokenLifetimeMinutes > 0 && options.CodeLifetimeSeconds > 0, Messages.LifetimesInvalid)
            .ValidateOnStart();

        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddSingleton<PersonCatalog>();
        builder.Services.AddSingleton<SigningKeys>();
        builder.Services.AddSingleton<ClientRegistry>();
        builder.Services.AddSingleton<AuthorizationCodeStore>();
        builder.Services.AddSingleton<TokenFactory>();
        builder.Services.AddAccessGate();

        // Pages are Razor components rendered from the endpoints (static server rendering, no Blazor interactivity).
        builder.Services.AddRazorComponents();
        builder.Services.AddHttpContextAccessor();

        // Razor encodes all output; let letters such as é and ı through as they are instead of as &#xE9;.
        builder.Services.AddSingleton(HtmlEncoder.Create(UnicodeRanges.All));
        return builder;
    }

    private static void AddClientsFromJson(MockOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.ClientsJson))
        {
            return;
        }

        JsonSerializerOptions json = new(JsonSerializerDefaults.Web);
        options.Clients.AddRange(JsonSerializer.Deserialize<List<MockClient>>(options.ClientsJson, json) ?? []);
    }

    private static bool IsComplete(MockClient client) =>
        !string.IsNullOrWhiteSpace(client.ClientId) && client.RedirectUris.Count > 0;
}
