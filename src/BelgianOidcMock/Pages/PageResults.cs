namespace BelgianOidcMock.Pages;

using System.Buffers.Text;
using System.Globalization;
using System.Security.Cryptography;
using BelgianOidcMock.Constants.Web;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Http.HttpResults;

/// <summary>Renders a page component as the response, with the security headers every page gets.</summary>
internal static class PageResults
{
    private const int NonceBytes = 16;

    public static IResult Page<TComponent>(
        HttpContext http,
        IReadOnlyDictionary<string, object?> parameters,
        int status = StatusCodes.Status200OK,
        string? scriptNonce = null)
        where TComponent : IComponent
    {
        string policy = HttpValues.ContentSecurityPolicy;
        if (scriptNonce is not null)
        {
            policy += string.Format(CultureInfo.InvariantCulture, HttpValues.ScriptNoncePolicyFormat, scriptNonce);
        }

        http.Response.Headers.ContentSecurityPolicy = policy;
        http.Response.Headers.XContentTypeOptions = HttpValues.NoSniff;
        http.Response.Headers.CacheControl = HttpValues.NoStore;
        return new RazorComponentResult<TComponent>(parameters)
        {
            StatusCode = status,
            ContentType = HttpValues.HtmlContentType,
        };
    }

    public static IResult Error(HttpContext http, string title, string message) =>
        Page<ErrorPage>(
            http,
            new Dictionary<string, object?> { [nameof(ErrorPage.Title)] = title, [nameof(ErrorPage.Message)] = message },
            StatusCodes.Status400BadRequest);

    /// <summary>The <c>form_post</c> response: a page that posts the values to the client's redirect URI.</summary>
    public static IResult FormPost(HttpContext http, string action, IEnumerable<KeyValuePair<string, string?>> values)
    {
        string nonce = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(NonceBytes));
        return Page<FormPostPage>(
            http,
            new Dictionary<string, object?>
            {
                [nameof(FormPostPage.Action)] = action,
                [nameof(FormPostPage.Values)] = values.ToList(),
                [nameof(FormPostPage.Nonce)] = nonce,
            },
            StatusCodes.Status200OK,
            nonce);
    }
}
