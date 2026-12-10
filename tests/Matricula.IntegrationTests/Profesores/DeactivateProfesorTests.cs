using System.Net;

using Matricula.Application.Profesores;
using Matricula.Domain.Enums;
using Matricula.IntegrationTests.Infrastructure;

namespace Matricula.IntegrationTests.Profesores;

/// <summary>
/// <c>POST /api/v1/profesores/{id}/desactivar</c>: desactiva la cuenta del profesor (RF-23, RN-38).
/// Puede llamarlo: Administrador. Reglas: RN-37, RN-38. Spec: <c>specs/SPEC-04-profesores.md</c>. Matriz: sección B, fila 33.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class DeactivateProfesorTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "POST /api/v1/profesores/{id}/desactivar";

    private static string Path(int id) => $"/api/v1/profesores/{id}/desactivar";

    [Fact(DisplayName = "Desactiva al profesor y termina sus sesiones (RN-38)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    [Trait(TestTraits.Rule, "RN-38")]
    public async Task Deactivate_Profesor_IsInactiveAndSessionEnds()
    {
        var profesor = await Auth.AsProfesorAsync();
        var admin = await Auth.AsAdministradorAsync();

        await (await admin.Client.PostJsonAsync(Path(profesor.PersonaId), null)).ShouldBeAsync(HttpStatusCode.NoContent);

        var detalle = await (await admin.Client.GetPathAsync($"/api/v1/profesores/{profesor.PersonaId}")).ReadAsAsync<ProfesorResponse>();
        Assert.False(detalle.Activo);
        await ProblemDetailsAssertions.AssertProblemAsync(await profesor.Client.GetPathAsync("/api/v1/me"), HttpStatusCode.Unauthorized);
    }

    [Theory(DisplayName = "Con un grupo que todavía lo usa responde 409 (RN-37)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-37")]
    [InlineData(EstadoGrupo.Planificado)]
    [InlineData(EstadoGrupo.Abierto)]
    [InlineData(EstadoGrupo.Cerrado)]
    [InlineData(EstadoGrupo.EnCurso)]
    public async Task Deactivate_WithActiveGrupo_Returns409(EstadoGrupo estado)
    {
        var profesor = await Data.CreateProfesorAsync();
        await Data.CreateGrupoAsync(estado, profesorId: profesor.Id);
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.PostJsonAsync(Path(profesor.Id), null);

        await ProblemDetailsAssertions.AssertCodeAsync(response, HttpStatusCode.Conflict, "RN-37");
    }

    [Fact(DisplayName = "Un profesor inexistente responde 404")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.NotFound)]
    public async Task Deactivate_Unknown_Returns404()
    {
        var admin = await Auth.AsAdministradorAsync();

        await ProblemDetailsAssertions.AssertProblemAsync(await admin.Client.PostJsonAsync(Path(999999), null), HttpStatusCode.NotFound);
    }
}
