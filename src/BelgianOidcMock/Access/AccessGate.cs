namespace BelgianOidcMock.Access;

using System.Buffers.Text;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using BelgianOidcMock.Constants.Web;
using Microsoft.Extensions.Options;

/// <summary>
/// The optional password gate in front of the pages where someone picks an identity. A correct password earns an
/// HttpOnly cookie holding only an expiry and an HMAC of it, keyed with a hash of the password: it cannot be
/// forged without the password, survives restarts, and stops working when the password changes.
/// </summary>
internal sealed class AccessGate(IOptions<MockOptions> options, TimeProvider time)
{
    private static readonly string[] GatedPaths =
        [EndpointPaths.Home, EndpointPaths.Persons, EndpointPaths.Authorize, EndpointPaths.AuthorizeComplete];

    public bool IsEnabled => !string.IsNullOrEmpty(options.Value.AccessPassword);

    public static bool IsGated(PathString path) =>
        GatedPaths.Any(gated => path.Equals(gated, StringComparison.OrdinalIgnoreCase));

    public bool PasswordMatches(string? candidate) =>
        candidate is not null
        && CryptographicOperations.FixedTimeEquals(
            SHA256.HashData(Encoding.UTF8.GetBytes(candidate)),
            SHA256.HashData(Encoding.UTF8.GetBytes(options.Value.AccessPassword ?? string.Empty)));

    public bool HasAccess(HttpContext http)
    {
        string? value = http.Request.Cookies[AccessGateValues.CookieName];
        int separator = value?.IndexOf(AccessGateValues.CookieSeparator, StringComparison.Ordinal) ?? -1;
        if (value is null || separator <= 0
            || !long.TryParse(value[..separator], NumberStyles.None, CultureInfo.InvariantCulture, out long expires)
            || expires <= time.GetUtcNow().ToUnixTimeSeconds())
        {
            return false;
        }

        byte[] expected = Mac(expires);
        byte[] actual = new byte[expected.Length];
        return Base64Url.TryDecodeFromChars(value.AsSpan(separator + 1), actual, out int written)
            && written == expected.Length
            && CryptographicOperations.FixedTimeEquals(expected, actual);
    }

    public void GrantAccess(HttpContext http)
    {
        DateTimeOffset expires = time.GetUtcNow().AddHours(AccessGateValues.CookieLifetimeHours);
        long seconds = expires.ToUnixTimeSeconds();
        http.Response.Cookies.Append(
            AccessGateValues.CookieName,
            seconds.ToString(CultureInfo.InvariantCulture) + AccessGateValues.CookieSeparator + Base64Url.EncodeToString(Mac(seconds)),
            new CookieOptions
            {
                HttpOnly = true,
                SameSite = SameSiteMode.Lax,
                Secure = http.Request.IsHttps,
                Path = http.Request.PathBase.HasValue ? http.Request.PathBase.Value : EndpointPaths.Home,
                Expires = expires,
            });
    }

    /// <summary>
    /// Where to continue after the password: the gated request itself. A form-posted authorization request comes
    /// back as a GET with the same parameters; a sign-in page post cannot be replayed and starts at the home page.
    /// </summary>
    public static async Task<string> ReturnUrlForAsync(HttpRequest request)
    {
        if (HttpMethods.IsGet(request.Method))
        {
            return request.PathBase + request.Path + request.QueryString;
        }

        if (request.Path.Equals(EndpointPaths.Authorize, StringComparison.OrdinalIgnoreCase) && request.HasFormContentType)
        {
            IFormCollection form = await request.ReadFormAsync();
            return request.PathBase + EndpointPaths.Authorize + QueryString.Create(form);
        }

        return request.PathBase + EndpointPaths.Home;
    }

    /// <summary>The return URL when it stays on this site (a path starting with one slash), otherwise the home page.</summary>
    public static string SafeReturnUrl(string? candidate, PathString pathBase)
    {
        bool local = candidate is { Length: > 0 }
            && candidate[0] == '/'
            && (candidate.Length == 1 || (candidate[1] != '/' && candidate[1] != '\\'))
            && !candidate.Any(char.IsControl);
        return local ? candidate! : pathBase + EndpointPaths.Home;
    }

    private byte[] Mac(long expires)
    {
        byte[] key = SHA256.HashData(Encoding.UTF8.GetBytes(AccessGateValues.CookieKeyContext + options.Value.AccessPassword));
        string payload = string.Format(CultureInfo.InvariantCulture, AccessGateValues.CookiePayloadFormat, expires);
        return HMACSHA256.HashData(key, Encoding.UTF8.GetBytes(payload));
    }
}
