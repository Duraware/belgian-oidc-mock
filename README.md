# belgian-oidc-mock

A mock OpenID Connect identity provider with **fake Belgian test persons**, for local development, CI and test environments.

It behaves like an identity broker that offers **itsme** and the **Belgian eID** behind one standard OIDC connection. You pick a sign-in method and a test person, and your app receives:

| Claim | Example |
|---|---|
| `sub` | `40ef67b87370fc1a27916a89b496a803`, stable per person and per method |
| `name` | `Wout Van der Meulen-Claes` |
| `given_name` | `Wout` |
| `family_name` | `Van der Meulen-Claes` |
| `birthdate` | `1987-11-11` |
| `gender` | `male` |
| `acr` | `itsme` or `eid` |

> **Not affiliated** with itsme, Belgian Mobile ID, or the Belgian government. Every person here is fake. Anyone can sign in as anyone, so **never trust this issuer in production**.

## Why

Real itsme and eID integrations need a contract, onboarding and real people. This mock lets you build and test the sign-in path of your app, including the hard cases, with no contract and no real people:

- **The same person gets a different `sub` for itsme and for the eID**, as with a real broker, so you can test how your app links two sign-in methods to one person.
- **44 test persons**: 17 women and 17 men with valid Belgian names and dates (most of them tricky, some plain and common), plus 10 with **broken data** to test how your app rejects it.
- **No sign-in page in automated tests**: `login_hint=p03` signs in at once.

## Quick start

With Docker:

```bash
docker run --rm -p 8080:8080 ghcr.io/duraware/belgian-oidc-mock:latest
```

For anything you want to reproduce, use a version tag instead of `latest`: see [Releases and image tags](#releases-and-image-tags).

Or from source (.NET 11 SDK):

```bash
dotnet run --project src/BelgianOidcMock --launch-profile https
```

Then open https://localhost:5443 (or http://localhost:8080 with Docker) for the endpoints and the list of test persons.

## Connect an ASP.NET Core app

```csharp
builder.Services
    .AddAuthentication(o => { o.DefaultScheme = "Cookies"; o.DefaultChallengeScheme = "oidc"; })
    .AddCookie("Cookies")
    .AddOpenIdConnect("oidc", o =>
    {
        o.Authority = "https://localhost:5443";
        o.ClientId = "local-dev";
        o.ClientSecret = "local-dev-secret";
        o.ResponseType = "code";
        o.Scope.Add("profile");
        o.MapInboundClaims = false;
        o.ClaimActions.Remove("acr"); // ASP.NET Core drops acr by default; keep it to know itsme from eid
    });
```

The built-in client `local-dev` accepts any `http(s)://localhost:<port>/signin-oidc`, and after sign-out `http(s)://localhost:<port>/signout-callback-oidc` (the ASP.NET Core default). The public client `local-public` (no secret, PKCE required) accepts `http(s)://localhost:<port>/callback`, and after sign-out `http(s)://localhost:<port>/`.

Over plain HTTP (Docker without TLS), also set `o.RequireHttpsMetadata = false`, in development only.

Any other OIDC client library works the same way: discovery is at `/.well-known/openid-configuration`.

## Skip the sign-in page and control the result

The browser, not your app, makes the authorization request, so you control the mock through **parameters on that request**, not HTTP headers. In ASP.NET Core, set them in `OnRedirectToIdentityProvider`:

```csharp
o.Events.OnRedirectToIdentityProvider = context =>
{
    context.ProtocolMessage.LoginHint = "p03";  // test person
    context.ProtocolMessage.AcrValues = "eid";  // itsme (default) or eid
    context.ProtocolMessage.SetParameter("mock_birthdate", "2001-01-31");
    return Task.CompletedTask;
};
```

| Parameter | Effect |
|---|---|
| `login_hint=p03` | Signs in test person `p03` without showing the page |
| `acr_values=eid` | Method `itsme` (default) or `eid`, returned in `acr`; changes `sub` |
| `mock_sub`, `mock_name`, `mock_given_name`, `mock_family_name`, `mock_birthdate`, `mock_gender` | Overrides that claim. Changing a given or family name also updates `name`, unless you set `mock_name` |
| `mock_omit=gender,birthdate` | Leaves claims out |
| `login_hint=custom` with `custom_given_name`, `custom_family_name`, `custom_birthdate`, `custom_gender` | A person made up on the spot |
| `mock_error=access_denied` | Returns that error to your app instead of signing in |

Overrides can be turned off with `Mock:AllowClaimOverrides=false`.

## Test persons

Birthdates marked *relative* move with the calendar, so those persons keep their age.

| Id | Name | Birthdate | Gender | Why it is there |
|---|---|---|---|---|
| p01 | An Peeters | 1985-04-17 | female | Short Flemish name |
| p02 | Françoise Lefèvre | 1962-11-03 | female | Diacritics |
| p03 | Marie-Claire Dubois | 1978-06-21 | female | Hyphenated given name |
| p04 | Sofie Van den Broeck | 1990-09-09 | female | Particles in the family name |
| p05 | Hélène d'Hondt | 1955-02-28 | female | Apostrophe |
| p06 | Elif Yılmaz | 1996-12-31 | female | Turkish dotless ı |
| p07 | Nathalie Peeters-Janssens | 1983-07-14 | female | Double family name |
| p08 | Lotte De Smet | *relative* | female | Minor: always 17 |
| p09 | Zoë Maes | 2000-02-29 | female | Leap day |
| p10 | Ingrid Wouters | 1929-05-05 | female | Over 95 |
| p11 | Jan Peters | 1980-03-12 | male | Near-namesake of p20 |
| p12 | Jean-Pierre Lambert | 1958-08-30 | male | Hyphenated French given name |
| p13 | Pieter De Vos | 1975-01-01 | male | 1 January, a common placeholder date |
| p14 | Mohamed El Amrani | 1992-10-10 | male | Space in the family name |
| p15 | Luc Vandenberghe | 1969-04-04 | male | Particle written as one word |
| p16 | Thomas Willems | *relative* | male | Turns 18 today |
| p17 | Wout Van der Meulen-Claes | 1987-11-11 | male | Particles and a hyphen |
| p18 | Gérard Lefèvre | 1948-01-20 | male | Same family name as p02 |
| p19 | Maximiliaan Alexander Frederik Vanderstraeten-Verhaegen | 1972-08-08 | male | Several given names |
| p20 | Jan Peeters | 1981-03-12 | male | Near-namesake of p11 |
| p21 | Els Maes | 1975-06-15 | female | Short common Flemish names |
| p22 | Tom Claes | 1980-01-01 | male | Placeholder birthdate (1 January) |
| p23 | Sofie Wouters | 1990-09-20 | female | Short common Flemish names |
| p24 | Jan Willems | 1992-02-11 | male | Same family name as p16 |
| p25 | Mia Jacobs | 1983-11-05 | female | Short common names |
| p26 | Bart Janssens | 1990-06-30 | male | Short common Flemish names |
| p27 | Wim Claessens | 1980-01-15 | male | Role: Director |
| p28 | Bram Vercruysse | 1972-03-17 | male | Role: Director |
| p29 | Jonas Verlinden | 1988-10-24 | male | Role: Founder (sole trader) |
| p30 | Stef Goethals | 1984-11-25 | male | Role: Founder (sole trader) |
| p31 | Ine Callewaert | 1975-05-19 | female | Role: Chair |
| p32 | Femke Vandecasteele | 1986-06-20 | female | Role: Director |
| p33 | Amira Haddad | 1977-07-21 | female | Role: Director |
| p34 | Liesbeth Dierickx | 1987-12-26 | female | Role: Curator |

Broken data:

| Id | What is wrong |
|---|---|
| b01 | `birthdate` missing |
| b02 | `birthdate` as `17/04/1985` |
| b03 | `birthdate` in the future |
| b04 | `birthdate` 30 February |
| b05 | `birthdate` is a JSON number |
| b06 | `given_name` missing |
| b07 | `family_name` empty |
| b08 | `gender` outside the standard (`X`) |
| b09 | `<script>` in the family name |
| b10 | Names of over 200 characters |

`GET /persons` returns all of them as JSON, with each person's `sub` per method. To use your own persons, point `Mock:PersonsFile` to a file in the same format as [persons.json](src/BelgianOidcMock/persons.json). A person may have an optional `role`, shown on the sign-in page and in `/persons`; it is not a claim in any token.

## Configuration

Settings live in the `Mock` section (`appsettings.json`, or environment variables such as `Mock__Issuer`).

| Setting | Default | Example | Meaning |
|---|---|---|---|
| `Issuer` | from the request | `https://mock.example.com` | Public URL of the mock. Set it behind a proxy, and keep it fixed once apps use it |
| `Clients` | `local-dev`, `local-public`, `open-dev` | see [Clients](#clients) | Allowed clients: `ClientId`, optional `ClientSecret`, `RedirectUris`, optional `PostLogoutRedirectUris` |
| `ClientsJson` | — | `[{"clientId":"my-app","clientSecret":"change-me","redirectUris":["https://my-app.example/signin-oidc"]}]` | Extra clients as one JSON array, handy in containers |
| `SigningKeyPem` | new key per start | `-----BEGIN PRIVATE KEY-----` … | RSA private key (PEM). Set it so tokens survive restarts |
| `AllowClaimOverrides` | `true` | `false` | Allow the `mock_*` parameters |
| `TokenLifetimeMinutes` | `60` | `15` | Lifetime of ID and access tokens |
| `CodeLifetimeSeconds` | `120` | `300` | Lifetime of an authorization code |
| `PersonsFile` | built-in list | `/data/persons.json` | Your own persons file |
| `EnvironmentLabel` | — (no banner) | `TST test identities` | Text shown as a banner on every page. Written as plain text, never as markup |

As environment variables, use `Mock__` and the setting name, for example `Mock__EnvironmentLabel="TST test identities"`.

Supported: authorization code flow, PKCE (`S256`, `plain`), `query` and `form_post` response modes, `client_secret_basic`, `client_secret_post`, public clients, RS256-signed ID tokens and JWT access tokens, `/userinfo`, RP-initiated logout (`end_session_endpoint`). Not supported: implicit and hybrid flows, refresh tokens, `private_key_jwt`, encrypted tokens.

### Clients

Each client has a `ClientId`, an optional `ClientSecret` (leave it out for a public client, which must then use PKCE), its `RedirectUris` and, optionally, its `PostLogoutRedirectUris` (see [Sign-out](#sign-out)). In `appsettings.json` they go under `Mock:Clients`. In a container, set them as one JSON array in `Mock__ClientsJson`; these are added to the clients from `appsettings.json` (the built-in `local-dev`, `local-public` and `open-dev` stay). Property names are case-insensitive:

```json
[
  {
    "clientId": "my-app",
    "clientSecret": "change-me",
    "redirectUris": [
      "https://my-app.example/signin-oidc"
    ],
    "postLogoutRedirectUris": [
      "https://my-app.example/signout-callback-oidc"
    ]
  },
  {
    "clientId": "my-spa",
    "redirectUris": [ "https://spa.example/callback" ]
  }
]
```

A redirect URI or post-logout redirect URI must match one of the listed ones exactly. A `*` matches one run of letters, digits and hyphens only, so it fits a port (`http://localhost:*/callback`) or one host label, but never a dot, a slash or a path. A `**` matches a whole host name with an optional port (`https://**/signin-oidc` fits `https://app.example.com:8443/signin-oidc`), but never a slash, `@`, `?` or `#`, so the path stays fixed. On your own instance, list the exact URIs of deployed apps, for example `https://my-app.example/signin-oidc`, rather than relying on wildcards.

### Sign-out

The discovery document names an `end_session_endpoint` (`/end-session`, GET or POST) for [RP-initiated logout](https://openid.net/specs/openid-connect-rpinitiated-1_0.html). It reads `id_token_hint`, `client_id`, `post_logout_redirect_uri` and `state`.

**What logout means here:** the mock keeps no session (every sign-in starts at the sign-in page), so there is nothing to end. The endpoint confirms the sign-out and, when it may, sends the browser back to the app, which clears its own cookie. That is the same round trip a real broker makes, so your app's sign-out code runs as it will in production.

The browser is sent to `post_logout_redirect_uri` (with `state`, when given) only when that URI is listed in the client's `PostLogoutRedirectUris`. The client is taken from `id_token_hint` (an ID token signed by this mock with its issuer; an expired one is accepted) or, without a hint, from `client_id`. In every other case the mock shows a "Signed out" page and does not redirect:

- the URI is not registered for the client, or the client has no `PostLogoutRedirectUris`;
- the hint is not a valid ID token from this mock (then a `client_id` does not help either);
- there is neither a hint nor a `client_id`.

When `client_id` and the hint name different clients, the mock refuses with an error page.

In ASP.NET Core, set `o.SaveTokens = true` so the handler sends `id_token_hint`, register `https://<your-app>/signout-callback-oidc`, and sign out of both schemes:

```csharp
app.MapGet("/signout", () => Results.SignOut(
    new AuthenticationProperties { RedirectUri = "/" },
    ["Cookies", "oidc"]));
```

## Hosting on Azure Container Apps (free tier)

The monthly free grant of Container Apps (Consumption plan) covers a mock that is used now and then, as long as it may scale to zero. What matters:

- **Set `Mock__Issuer` to the public URL and never change it.** An app identifies a user by the pair *(issuer, `sub`)*: when the issuer changes, every user link the app stored breaks. The generated hostname, `https://<app>.<random-name>.<region>.azurecontainerapps.io`, belongs to the Container Apps *environment*. Deleting the app and creating it again under the same name in the same environment keeps the hostname; deleting the environment gives a new one. A custom domain avoids that, if you have one.
- **Set `Mock__SigningKeyPem` from a secret** (`secretref:` in Container Apps). Without it, the mock makes a new key at every start, and with scale to zero it starts often: tokens issued before no longer validate. Generate the key once (`openssl genpkey -algorithm RSA -pkeyopt rsa_keygen_bits:2048 -out signing-key.pem`) and keep it out of Git.
- **Keep max replicas at 1.** Authorization codes live in memory, so a second replica would not know a code issued by the first.
- **Keep min replicas at 0.** A replica that never stops counts against the free grant around the clock, and a small one (0.25 vCPU, 0.5 GiB) can use it all up in about a week and a half. Instead, wake the mock before automated tests, because the first request after idle can take about 20 seconds:

  ```bash
  curl --silent --fail --retry 10 --retry-all-errors --max-time 60 https://<your-mock>/healthz
  ```

- **A restart or a new revision drops authorization codes not yet redeemed.** A sign-in in progress at that moment fails with `invalid_grant`; start it again.
- **Pin the image by digest** (see [Releases and image tags](#releases-and-image-tags)), so the mock changes only when you choose.
- **Set a small budget with an alert** on the resource group, for example 1 in your billing currency. A budget only warns; it does not stop anything.
- **Put `Mock__ClientsJson` in a secret too**: it holds client secrets. For example, a client with a sign-in and a sign-out callback:

  ```json
  [{"clientId":"my-app","clientSecret":"change-me","redirectUris":["https://my-app.example/signin-oidc"],"postLogoutRedirectUris":["https://my-app.example/signout-callback-oidc"]}]
  ```

  Property names are case-insensitive. Every client needs a `clientId` and at least one redirect URI, or the mock refuses to start. These clients are added to the built-in `local-dev` and `local-public`.

## Public instance

The mock runs at https://belgian-oidc-mock.agreeabledesert-b2e75833.belgiumcentral.azurecontainerapps.io on the Azure Container Apps free tier. Every merge into `main` deploys it. It sleeps when idle, so the first request can take up to 20 seconds.

Any app can use it without asking anyone, through one of the built-in clients:

| Client | Secret | Sign-in callback | Sign-out callback |
|---|---|---|---|
| `open-dev` | `open-dev-secret` | `https://<any host>/signin-oidc`, `http://localhost:<port>/signin-oidc` | `https://<any host>/signout-callback-oidc`, `http://localhost:<port>/signout-callback-oidc` |
| `local-dev` | `local-dev-secret` | `http(s)://localhost:<port>/signin-oidc` | `http(s)://localhost:<port>/signout-callback-oidc` |
| `local-public` | none (PKCE) | `http(s)://localhost:<port>/callback` | `http(s)://localhost:<port>/` |

`open-dev` fits a deployed ASP.NET Core app with the default callback paths, on any HTTPS host and port. An app with other paths sets them to these (in ASP.NET Core: `CallbackPath` and `SignedOutCallbackPath`), or runs its own instance with its own clients.

Everyone shares `open-dev`, its secret is public and its tokens all have the audience `open-dev`, so an app cannot tell its tokens from another app's. That is fine for a mock, where anyone can sign in as anyone anyway, but it is one more reason never to trust this issuer in production.

## Development

```bash
dotnet test
```

The tests include a sign-in through ASP.NET Core's own OpenID Connect handler, for both methods.

### Code conventions

The build checks these (`.editorconfig`, `Directory.Build.props`) and fails when one is broken:

- Every class is `internal sealed`. A type is `public` only where a framework needs it: Razor components and the types of their parameters, xUnit test classes and fixtures, `Program` (for `WebApplicationFactory`), and the constants project.
- The file-scoped `namespace` comes first, the `using` directives after it.
- Explicit types, never `var`.
- One type per file, and the file is named after it.
- A value that is one of several shapes is a C# 15 `union` (for example `PersonChoice`, `ClaimsOutcome`), handled with an exhaustive `switch`, so a forgotten case fails the build.
- Constants, literals and enums live in `src/BelgianOidcMock.Constants`: protocol names, parameter names, paths, error codes, messages. Test-only values are in `tests/…/TestValues.cs`.

Not checked by the build: `public` classes that could be `internal`, and literals in new code. Look for those in review.

### Branches

```
feature/… or bugfix/…  ──PR──►  dev  ──PR──►  main  ──►  Docker image on ghcr.io
```

- Start a `feature/…` or `bugfix/…` branch from `dev` and open a pull request into `dev`.
- `main` takes pull requests from `dev` only. A merge into `main` publishes `latest` and `sha-<short sha>`.
- `dev` and `main` accept changes through pull requests only, and only after the tests pass.

### Releases and image tags

| Event | Tags published to `ghcr.io/duraware/belgian-oidc-mock` |
|---|---|
| Merge into `main` | `latest`, `sha-<short sha>`; the public instance is then updated to `sha-<short sha>` |
| Tag `vMAJOR.MINOR.PATCH` (for example `v1.4.0`) | `1.4.0`, `1.4`, `sha-<short sha>`, and `latest` when the tagged commit is on `main` |
| Pull request | Built for both architectures, not published |

To release, after the changes are merged into `main` and its build has passed:

```bash
git switch main && git pull
git tag -a v1.4.0 -m "v1.4.0"
git push origin v1.4.0
```

Then, optionally, create a GitHub release from the tag. Only tags of the form `vMAJOR.MINOR.PATCH` publish; others (`v1.4`, `v1.4.0-rc.1`) do not. Tag commits on `main`. A tag on a commit that is not on `main` publishes only its version tags, never `latest` (the job log says so). A tag on an older commit of `main` does move `latest` back to it, so tag the latest release.

For a reproducible environment, pin a version, or better, its digest, which never changes even if a tag is moved:

```bash
docker buildx imagetools inspect ghcr.io/duraware/belgian-oidc-mock:1.4.0
# Digest: sha256:…  → use the image as:
#   ghcr.io/duraware/belgian-oidc-mock:1.4.0@sha256:…
```

The `1.4.0@sha256:…` form keeps the version readable while the digest decides what is pulled.

## License

[MIT](LICENSE)
