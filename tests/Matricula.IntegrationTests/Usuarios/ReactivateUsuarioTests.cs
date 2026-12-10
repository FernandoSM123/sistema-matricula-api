using System.Net;

using Matricula.Application.Auth;
using Matricula.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Matricula.IntegrationTests.Usuarios;

/// <summary>
/// <c>POST /api/v1/usuarios/{id}/reactivar</c>: la cuenta vuelve a poder ingresar (RF-14, RN-39).
/// Puede llamarlo: Administrador. Spec: <c>specs/SPEC-02-acceso.md</c>. Matriz: sección B, fila 9.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class ReactivateUsuarioTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "POST /api/v1/usuarios/{id}/reactivar";

    private static string Path(int usuarioId) => $"/api/v1/usuarios/{usuarioId}/reactivar";

    [Fact(DisplayName = "Reactiva la cuenta, que vuelve a poder ingresar, y repetirlo responde igual")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    [Trait(TestTraits.Rule, "RF-14")]
    public async Task Reactivate_InactiveAccount_CanLoginAndIsIdempotent()
    {
        var estudiante = await Data.CreateEstudianteAsync(activo: false);
        var admin = await Auth.AsAdministradorAsync();

        await (await admin.Client.PostJsonAsync(Path(estudiante.UsuarioId), null)).ShouldBeAsync(HttpStatusCode.NoContent);
        await (await admin.Client.PostJsonAsync(Path(estudiante.UsuarioId), null)).ShouldBeAsync(HttpStatusCode.NoContent);

        Assert.True(await Db.QueryAsync(db => db.Usuarios.Where(u => u.Id == estudiante.UsuarioId).Select(u => u.Activo).SingleAsync()));
        var login = await Auth.Anonymous().PostJsonAsync(
            "/api/v1/auth/login", new LoginRequest(estudiante.Usuario.Correo, TestDataBuilder.Password));
        await login.ShouldBeAsync(HttpStatusCode.OK);
    }

    [Fact(DisplayName = "Una cuenta inexistente responde 404")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.NotFound)]
    public async Task Reactivate_UnknownAccount_Returns404()
    {
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.PostJsonAsync(Path(999999), null);

        await ProblemDetailsAssertions.AssertProblemAsync(response, HttpStatusCode.NotFound);
    }
}
