using System.Globalization;
using System.Net;
using System.Net.Http.Headers;

using Matricula.Api.Security;
using Matricula.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Matricula.IntegrationTests.Sesiones;

/// <summary>
/// Validación del token de acceso en cada petición (<c>SecurityStampValidation</c>, RN-29, RN-52): un token con firma
/// válida pero sin el usuario o el stamp de la sesión se rechaza. Los tokens de una sesión cerrada están en
/// <c>LogoutTests</c> y <c>ChangePasswordTests</c>. Spec: <c>specs/SPEC-12-sesiones.md</c>. Matriz: T12 (cobertura de código).
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class AccessTokenTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "GET /api/v1/me";

    // Firma un token con la clave de la API y solo los claims indicados.
    private string SignedToken(Dictionary<string, object> claims)
    {
        var options = Factory.Services.GetRequiredService<IOptions<JwtOptions>>().Value;
        var ahora = DateTime.UtcNow;
        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = options.Issuer,
            Audience = options.Audience,
            Claims = claims,
            IssuedAt = ahora,
            NotBefore = ahora,
            Expires = ahora.AddMinutes(5),
            SigningCredentials = new SigningCredentials(JwtTokenGenerator.CreateSigningKey(options), SecurityAlgorithms.HmacSha256),
        });
    }

    [Theory(DisplayName = "Un token bien firmado sin el usuario o sin el stamp de la sesión responde 401 (RN-52)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Unauthenticated)]
    [Trait(TestTraits.Rule, "RN-52")]
    [InlineData("sin-stamp")]
    [InlineData("sin-usuario")]
    [InlineData("usuario-no-numerico")]
    public async Task Request_TokenWithoutSessionClaims_Returns401(string caso)
    {
        var cuenta = await Auth.AsEstudianteAsync();
        var stamp = await Db.QueryAsync(db => db.Usuarios.Where(u => u.Id == cuenta.UsuarioId).Select(u => u.SecurityStamp).SingleAsync());
        var claims = new Dictionary<string, object>
        {
            [TokenClaims.UsuarioId] = caso == "usuario-no-numerico" ? "abc" : cuenta.UsuarioId.ToString(CultureInfo.InvariantCulture),
            [TokenClaims.Correo] = cuenta.Correo,
            [TokenClaims.Rol] = "Estudiante",
            [TokenClaims.SecurityStamp] = stamp,
        };
        claims.Remove(caso switch { "sin-stamp" => TokenClaims.SecurityStamp, "sin-usuario" => TokenClaims.UsuarioId, _ => "ninguno" });
        using var client = Factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", SignedToken(claims));

        await ProblemDetailsAssertions.AssertProblemAsync(await client.GetAsync(new Uri("/api/v1/me", UriKind.Relative)), HttpStatusCode.Unauthorized);
    }

    [Fact(DisplayName = "El mismo token con todos los datos de la sesión es aceptado")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    public async Task Request_TokenWithSessionClaims_Returns200()
    {
        // Control del caso anterior: el token armado a mano es válido cuando trae el usuario y el stamp.
        var cuenta = await Auth.AsEstudianteAsync();
        var stamp = await Db.QueryAsync(db => db.Usuarios.Where(u => u.Id == cuenta.UsuarioId).Select(u => u.SecurityStamp).SingleAsync());
        using var client = Factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", SignedToken(new Dictionary<string, object>
        {
            [TokenClaims.UsuarioId] = cuenta.UsuarioId.ToString(CultureInfo.InvariantCulture),
            [TokenClaims.Correo] = cuenta.Correo,
            [TokenClaims.Rol] = "Estudiante",
            [TokenClaims.SecurityStamp] = stamp,
        }));

        await (await client.GetAsync(new Uri("/api/v1/me", UriKind.Relative))).ShouldBeAsync(HttpStatusCode.OK);
    }
}
