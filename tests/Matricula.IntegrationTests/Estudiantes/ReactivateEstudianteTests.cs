using System.Net;

using Matricula.Application.Auth;
using Matricula.IntegrationTests.Infrastructure;

namespace Matricula.IntegrationTests.Estudiantes;

/// <summary>
/// <c>POST /api/v1/estudiantes/{id}/reactivar</c>: el estudiante que regresa se reactiva (RF-19, RN-38, RN-39).
/// Puede llamarlo: Administrador. Spec: <c>specs/SPEC-03-estudiantes.md</c>. Matriz: sección B, fila 28.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class ReactivateEstudianteTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "POST /api/v1/estudiantes/{id}/reactivar";

    [Fact(DisplayName = "Reactiva la cuenta del estudiante, que vuelve a poder ingresar (RN-39)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    [Trait(TestTraits.Rule, "RF-19")]
    [Trait(TestTraits.Rule, "RN-39")]
    public async Task Reactivate_Inactive_CanLogin()
    {
        var estudiante = await Data.CreateEstudianteAsync(activo: false);
        var admin = await Auth.AsAdministradorAsync();

        await (await admin.Client.PostJsonAsync($"/api/v1/estudiantes/{estudiante.Id}/reactivar", null)).ShouldBeAsync(HttpStatusCode.NoContent);

        await (await Auth.Anonymous().PostJsonAsync("/api/v1/auth/login", new LoginRequest(estudiante.Usuario.Correo, TestDataBuilder.Password)))
            .ShouldBeAsync(HttpStatusCode.OK);
    }

    [Fact(DisplayName = "Un estudiante inexistente responde 404")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.NotFound)]
    public async Task Reactivate_Unknown_Returns404()
    {
        var admin = await Auth.AsAdministradorAsync();

        await ProblemDetailsAssertions.AssertProblemAsync(
            await admin.Client.PostJsonAsync("/api/v1/estudiantes/999999/reactivar", null), HttpStatusCode.NotFound);
    }
}
