using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Unicode;

namespace BelgianOidcMock.Pages;

/// <summary>Plain server-rendered HTML. Every value is encoded: some test persons carry markup on purpose.</summary>
public static class HtmlPages
{
    private static readonly HtmlEncoder Encoder = HtmlEncoder.Create(UnicodeRanges.All);

    public static string E(string? value) => Encoder.Encode(value ?? "");

    public static IResult Html(HttpContext http, string html, int status = StatusCodes.Status200OK, string? scriptNonce = null)
    {
        var policy = "default-src 'none'; style-src 'unsafe-inline'; img-src 'self' data:; frame-ancestors 'none'; base-uri 'none'";
        if (scriptNonce is not null)
        {
            policy += $"; script-src 'nonce-{scriptNonce}'";
        }

        http.Response.Headers.ContentSecurityPolicy = policy;
        http.Response.Headers.XContentTypeOptions = "nosniff";
        http.Response.Headers.CacheControl = "no-store";
        return Results.Content(html, "text/html; charset=utf-8", Encoding.UTF8, status);
    }

    public static IResult Error(HttpContext http, string title, string message) =>
        Html(http, Layout(http, title, $"<h1>{E(title)}</h1><p class=\"error\">{E(message)}</p>"), StatusCodes.Status400BadRequest);

    /// <summary>The <c>form_post</c> response: a form that posts itself to the client's redirect URI.</summary>
    public static IResult FormPost(HttpContext http, string action, IEnumerable<KeyValuePair<string, string?>> values)
    {
        var nonce = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(16));
        var body = new StringBuilder();
        body.Append($"<p>Returning to the application…</p><form method=\"post\" action=\"{E(action)}\">");
        foreach (var (name, value) in values)
        {
            body.Append($"<input type=\"hidden\" name=\"{E(name)}\" value=\"{E(value)}\">");
        }

        body.Append("<button type=\"submit\">Continue</button></form>");
        body.Append($"<script nonce=\"{nonce}\">document.forms[0].submit();</script>");
        return Html(http, Layout(http, "Signing in", body.ToString()), StatusCodes.Status200OK, nonce);
    }

    public static string Layout(HttpContext http, string title, string body) => $$"""
        <!DOCTYPE html>
        <html lang="en">
        <head>
        <meta charset="utf-8">
        <meta name="viewport" content="width=device-width, initial-scale=1">
        <meta name="robots" content="noindex">
        <title>{{E(title)}} · Belgian OIDC mock</title>
        <style>
        :root { color-scheme: light dark; --fg:#1d2330; --muted:#5d6676; --line:#d9dde4; --bg:#f6f7f9; --card:#fff; --accent:#2f5fd0; --warn:#9a5b00; --warnbg:#fff4e0; }
        @media (prefers-color-scheme: dark) { :root { --fg:#e7eaf0; --muted:#9aa3b2; --line:#343a46; --bg:#14171c; --card:#1c2027; --accent:#7aa2ff; --warn:#ffcf80; --warnbg:#3a2c12; } }
        * { box-sizing: border-box; }
        body { margin:0; font:15px/1.5 system-ui, -apple-system, "Segoe UI", sans-serif; color:var(--fg); background:var(--bg); }
        .banner { background:var(--warnbg); color:var(--warn); padding:.5rem 1rem; text-align:center; font-weight:600; border-bottom:1px solid var(--line); }
        main { max-width:960px; margin:0 auto; padding:1.5rem 1rem 3rem; }
        h1 { font-size:1.6rem; margin:.5rem 0 .25rem; } h2 { font-size:1.1rem; margin:2rem 0 .5rem; }
        .muted { color:var(--muted); } .error { color:#c0392b; }
        code, pre { font-family: ui-monospace, Menlo, Consolas, monospace; font-size:.85em; }
        pre { background:var(--card); border:1px solid var(--line); border-radius:8px; padding:.75rem 1rem; overflow-x:auto; }
        fieldset { border:1px solid var(--line); border-radius:8px; background:var(--card); padding:.75rem 1rem; margin:1rem 0; }
        legend { font-weight:600; padding:0 .25rem; }
        .methods label { margin-right:1.5rem; cursor:pointer; }
        .grid { display:grid; grid-template-columns:repeat(auto-fill, minmax(260px, 1fr)); gap:.5rem; }
        button { font:inherit; cursor:pointer; }
        button.person { text-align:left; background:var(--card); color:var(--fg); border:1px solid var(--line); border-radius:8px; padding:.6rem .75rem; display:flex; flex-direction:column; gap:.1rem; overflow-wrap:anywhere; }
        button.person:hover, button.person:focus-visible { border-color:var(--accent); outline:none; box-shadow:0 0 0 2px color-mix(in srgb, var(--accent) 25%, transparent); }
        button.person .id { font-size:.75rem; color:var(--muted); } button.person .note { font-size:.8rem; color:var(--muted); }
        button.primary { background:var(--accent); color:#fff; border:0; border-radius:6px; padding:.5rem 1rem; }
        button.secondary { background:transparent; color:var(--fg); border:1px solid var(--line); border-radius:6px; padding:.5rem 1rem; }
        .row { display:flex; flex-wrap:wrap; gap:.5rem 1rem; align-items:end; }
        .row label { display:flex; flex-direction:column; font-size:.85rem; color:var(--muted); }
        input, select { font:inherit; padding:.35rem .5rem; border:1px solid var(--line); border-radius:6px; background:var(--bg); color:var(--fg); }
        table { width:100%; border-collapse:collapse; background:var(--card); border:1px solid var(--line); border-radius:8px; font-size:.9rem; }
        th, td { text-align:left; padding:.4rem .6rem; border-bottom:1px solid var(--line); vertical-align:top; overflow-wrap:anywhere; }
        th { font-size:.8rem; color:var(--muted); font-weight:600; }
        .table-wrap { overflow-x:auto; }
        </style>
        </head>
        <body>
        <div class="banner">Mock identity provider · fake test data only · not itsme, not the Belgian eID, not affiliated with either</div>
        <main>
        {{body}}
        </main>
        </body>
        </html>
        """;
}
