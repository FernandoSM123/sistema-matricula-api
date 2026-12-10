using System.Net;

using Matricula.Application.Cursos;
using Matricula.Domain.Enums;
using Matricula.IntegrationTests.Infrastructure;

namespace Matricula.IntegrationTests.Cursos;

/// <summary>
/// <c>POST /api/v1/cursos/{id}/desactivar</c>: retira el curso del catálogo (RF-33).
/// Puede llamarlo: Administrador. Reglas: RN-37; que no se use en grupos nuevos (RN-17) está en <c>CreateGrupoTests</c>.
/// Spec: <c>specs/SPEC-05-catalogos.md</c>. Matriz: sección B, fila 42.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class DeactivateCursoTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "POST /api/v1/cursos/{id}/desactivar";

    private static string Path(int id) => $"/api/v1/cursos/{id}/desactivar";

    [Fact(DisplayName = "Desactiva el curso y repetirlo responde igual")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    [Trait(TestTraits.Rule, "RF-33")]
    public async Task Deactivate_Curso_IsIdempotent()
    {
        var curso = await Data.CreateCursoAsync();
        var admin = await Auth.AsAdministradorAsync();

        await (await admin.Client.PostJsonAsync(Path(curso.Id), null)).ShouldBeAsync(HttpStatusCode.NoContent);
        await (await admin.Client.PostJsonAsync(Path(curso.Id), null)).ShouldBeAsync(HttpStatusCode.NoContent);

        Assert.False((await (await admin.Client.GetPathAsync($"/api/v1/cursos/{curso.Id}")).ReadAsAsync<CursoResponse>()).Activo);
    }

    [Theory(DisplayName = "Con un grupo que todavía lo usa responde 409 (RN-37)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-37")]
    [InlineData(EstadoGrupo.Planificado)]
    [InlineData(EstadoGrupo.EnCurso)]
    public async Task Deactivate_WithActiveGrupo_Returns409(EstadoGrupo estado)
    {
        var curso = await Data.CreateCursoAsync();
        await Data.CreateGrupoAsync(estado, cursoId: curso.Id);
        var admin = await Auth.AsAdministradorAsync();

        await ProblemDetailsAssertions.AssertCodeAsync(await admin.Client.PostJsonAsync(Path(curso.Id), null), HttpStatusCode.Conflict, "RN-37");
    }

    [Fact(DisplayName = "Con grupos solo finalizados o cancelados sí se desactiva (RN-37)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-37")]
    public async Task Deactivate_WithFinishedGrupos_Returns204()
    {
        var curso = await Data.CreateCursoAsync();
        await Data.CreateGrupoAsync(EstadoGrupo.Finalizado, cursoId: curso.Id);
        await Data.CreateGrupoAsync(EstadoGrupo.Cancelado, cursoId: curso.Id);
        var admin = await Auth.AsAdministradorAsync();

        await (await admin.Client.PostJsonAsync(Path(curso.Id), null)).ShouldBeAsync(HttpStatusCode.NoContent);
    }

    [Fact(DisplayName = "Un curso inexistente responde 404")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.NotFound)]
    public async Task Deactivate_Unknown_Returns404()
    {
        var admin = await Auth.AsAdministradorAsync();

        await ProblemDetailsAssertions.AssertProblemAsync(await admin.Client.PostJsonAsync(Path(999999), null), HttpStatusCode.NotFound);
    }
}
