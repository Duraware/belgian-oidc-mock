namespace BelgianOidcMock.Oidc;

using BelgianOidcMock.Constants.Mock;
using Microsoft.Extensions.Primitives;

/// <summary>The parameters of an authorization request, from the query string or a form post.</summary>
internal sealed class AuthorizeParameters
{
    /// <summary>Fields of the sign-in page itself; they are not part of the original request.</summary>
    private static readonly string[] PageFields = [MockParameterNames.Person, MockParameterNames.Method];

    private readonly Dictionary<string, string> values;

    public AuthorizeParameters(IEnumerable<KeyValuePair<string, StringValues>> source) =>
        values = source.ToDictionary(pair => pair.Key, pair => pair.Value.ToString(), StringComparer.Ordinal);

    public string? this[string name] => values.TryGetValue(name, out string? value) ? value : null;

    /// <summary>The original request parameters, to carry through the sign-in page as hidden fields.</summary>
    public IReadOnlyList<KeyValuePair<string, string>> RequestValues =>
    [
        .. values.Where(pair => !PageFields.Contains(pair.Key)
            && !pair.Key.StartsWith(MockParameterNames.CustomPrefix, StringComparison.Ordinal)),
    ];

    public static async Task<AuthorizeParameters> ReadAsync(HttpRequest request)
    {
        if (HttpMethods.IsPost(request.Method) && request.HasFormContentType)
        {
            return new AuthorizeParameters(await request.ReadFormAsync());
        }

        return new AuthorizeParameters(request.Query);
    }
}
