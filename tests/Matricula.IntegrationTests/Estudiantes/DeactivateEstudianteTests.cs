using System.Net;

using Matricula.Application.Estudiantes;
using Matricula.IntegrationTests.Infrastructure;

namespace Matricula.IntegrationTests.Estudiantes;

/// <summary>
/// <c>POST /api/v1/estudiantes/{id}/desactivar</c>: desactiva la cuenta del estudiante (RF-19, RN-38).
/// Puede llamarlo: Administrador. Reglas: RN-36, RN-38. Las mismas reglas por <c>/usuarios/{id}/desactivar</c> están en
/// <c>DeactivateUsuarioTests</c>. Spec: <c>specs/SPEC-03-estudiantes.md</c>. Matriz: sección B, fila 26.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class DeactivateEstudianteTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "POST /api/v1/estudiantes/{id}/desactivar";

    private static string Path(int id) => $"/api/v1/estudiantes/{id}/desactivar";

    [Fact(DisplayName = "Desactiva al estudiante y termina sus sesiones (RN-38)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    [Trait(TestTraits.Rule, "RF-19")]
    [Trait(TestTraits.Rule, "RN-38")]
    public async Task Deactivate_Estudiante_IsInactiveAndSessionEnds()
    {
        var estudiante = await Auth.AsEstudianteAsync();
        var admin = await Auth.AsAdministradorAsync();

        await (await admin.Client.PostJsonAsync(Path(estudiante.PersonaId), null)).ShouldBeAsync(HttpStatusCode.NoContent);

        // El estado del estudiante es el de su cuenta.
        var detalle = await (await admin.Client.GetPathAsync($"/api/v1/estudiantes/{estudiante.PersonaId}")).ReadAsAsync<EstudianteResponse>();
        Assert.False(detalle.Activo);
        await ProblemDetailsAssertions.AssertProblemAsync(await estudiante.Client.GetPathAsync("/api/v1/me"), HttpStatusCode.Unauthorized);
    }

    [Fact(DisplayName = "Con matrículas activas en un periodo en curso responde 409 (RN-36)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-36")]
    public async Task Deactivate_WithCurrentMatricula_Returns409()
    {
        var estudiante = await Data.CreateEstudianteAsync();
        await Data.CreateMatriculaAsync(estudiante, await Data.CreateGrupoAbiertoAsync());
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.PostJsonAsync(Path(estudiante.Id), null);

        await ProblemDetailsAssertions.AssertCodeAsync(response, HttpStatusCode.Conflict, "RN-36");
    }

    [Fact(DisplayName = "Con la matrícula del periodo en curso ya retirada sí se desactiva (RN-36)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-36")]
    public async Task Deactivate_WithWithdrawnMatricula_Returns204()
    {
        // Solo cuentan las matrículas activas.
        var estudiante = await Data.CreateEstudianteAsync();
        await Data.WithdrawMatriculaAsync(await Data.CreateMatriculaAsync(estudiante, await Data.CreateGrupoAbiertoAsync()));
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.PostJsonAsync(Path(estudiante.Id), null);

        await response.ShouldBeAsync(HttpStatusCode.NoContent);
    }

    [Fact(DisplayName = "Un estudiante inexistente responde 404")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.NotFound)]
    public async Task Deactivate_Unknown_Returns404()
    {
        var admin = await Auth.AsAdministradorAsync();

        await ProblemDetailsAssertions.AssertProblemAsync(await admin.Client.PostJsonAsync(Path(999999), null), HttpStatusCode.NotFound);
    }
}
