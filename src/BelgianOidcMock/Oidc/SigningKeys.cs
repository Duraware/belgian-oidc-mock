namespace BelgianOidcMock.Oidc;

using System.Text.Json.Nodes;
using System.Security.Cryptography;
using BelgianOidcMock.Constants.Oidc;
using BelgianOidcMock.Constants.Web;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

/// <summary>The RSA key that signs every token, and its public JWK.</summary>
internal sealed class SigningKeys
{
    private const int KeySize = 2048;

    public SigningKeys(IOptions<MockOptions> options, ILogger<SigningKeys> logger)
    {
        RSA rsa = RSA.Create(KeySize);
        if (!string.IsNullOrWhiteSpace(options.Value.SigningKeyPem))
        {
            rsa.ImportFromPem(options.Value.SigningKeyPem);
        }
        else
        {
#pragma warning disable CA2254 // The template is a constant from the constants project.
            logger.LogWarning(Messages.LogNoSigningKey);
#pragma warning restore CA2254
        }

        Key = new RsaSecurityKey(rsa);
        JsonWebKey jwk = JsonWebKeyConverter.ConvertFromRSASecurityKey(Key);
        Key.KeyId = Base64UrlEncoder.Encode(jwk.ComputeJwkThumbprint());
        Credentials = new SigningCredentials(Key, SecurityAlgorithms.RsaSha256);
        PublicJwk = new JsonObject
        {
            [DiscoveryNames.KeyType] = ProtocolValues.KeyTypeRsa,
            [DiscoveryNames.KeyUse] = ProtocolValues.KeyUseSignature,
            [DiscoveryNames.Algorithm] = ProtocolValues.SigningAlgorithm,
            [DiscoveryNames.KeyId] = Key.KeyId,
            [DiscoveryNames.Modulus] = jwk.N,
            [DiscoveryNames.Exponent] = jwk.E,
        };
    }

    public RsaSecurityKey Key { get; }

    public SigningCredentials Credentials { get; }

    public JsonObject PublicJwk { get; }
}
