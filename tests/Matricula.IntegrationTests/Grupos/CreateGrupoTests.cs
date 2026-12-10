using System.Net;
using System.Text;

using Matricula.Application.Grupos;
using Matricula.Domain.Enums;
using Matricula.IntegrationTests.Infrastructure;

namespace Matricula.IntegrationTests.Grupos;

/// <summary>
/// <c>POST /api/v1/grupos</c>: abre un grupo de un curso en un periodo, en estado Planificado y sin horarios (RF-44).
/// Puede llamarlo: Administrador. Reglas: RN-09, RN-13, RN-17. Spec: <c>specs/SPEC-06-grupos.md</c>. Matriz: sección B, fila 63.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class CreateGrupoTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "POST /api/v1/grupos";
    private const string Grupos = "/api/v1/grupos";

    private sealed record Refs(int CursoId, int ProfesorId, int PeriodoId, int AulaId);

    private async Task<Refs> RefsAsync(bool cursoActivo = true, bool profesorActivo = true, bool aulaActiva = true, int capacidad = 30) =>
        new((await Data.CreateCursoAsync(activo: cursoActivo)).Id,
            (await Data.CreateProfesorAsync(activo: profesorActivo)).Id,
            (await Data.CreatePeriodoAsync()).Id,
            (await Data.CreateAulaAsync(capacidad: capacidad, activo: aulaActiva)).Id);

    private static CreateGrupoRequest Request(Refs r, string nrc = "10001", int cupo = 25, Modalidad modalidad = Modalidad.Presencial) =>
        new(nrc, r.CursoId, r.ProfesorId, r.PeriodoId, modalidad == Modalidad.Virtual ? null : r.AulaId, cupo, modalidad);

    [Fact(DisplayName = "Crea el grupo Planificado, sin horarios ni cupos ocupados, y responde 201 con Location (RF-44)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    [Trait(TestTraits.Rule, "RF-44")]
    public async Task Create_Valid_Returns201Planificado()
    {
        var refs = await RefsAsync();
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.PostJsonAsync(Grupos, Request(refs, nrc: " nrc-a1 "));

        var grupo = await response.ReadAsAsync<GrupoDetailResponse>(HttpStatusCode.Created);
        Assert.Equal(("NRC-A1", EstadoGrupo.Planificado, 25, 0, 25), (grupo.Nrc, grupo.Estado, grupo.Cupo, grupo.CuposOcupados, grupo.CuposDisponibles));
        Assert.Equal((refs.CursoId, refs.ProfesorId, refs.PeriodoId, (int?)refs.AulaId), (grupo.CursoId, grupo.ProfesorId, grupo.PeriodoId, grupo.AulaId));
        Assert.Empty(grupo.Horarios);
        await (await admin.Client.GetAsync(response.Headers.Location)).ShouldBeAsync(HttpStatusCode.OK);
    }

    [Fact(DisplayName = "Un grupo virtual no lleva aula y su cupo no tiene el límite de una capacidad (RN-09)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    [Trait(TestTraits.Rule, "RN-09")]
    public async Task Create_Virtual_HasNoAulaAndNoCapacityLimit()
    {
        var refs = await RefsAsync(capacidad: 10);
        var admin = await Auth.AsAdministradorAsync();

        var grupo = await (await admin.Client.PostJsonAsync(Grupos, Request(refs, cupo: 300, modalidad: Modalidad.Virtual)))
            .ReadAsAsync<GrupoDetailResponse>(HttpStatusCode.Created);

        Assert.Equal((Modalidad.Virtual, (int?)null, 300), (grupo.Modalidad, grupo.AulaId, grupo.Cupo));
    }

    [Theory(DisplayName = "Un dato inválido o un aula que no corresponde a la modalidad responden 400 (RN-09)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Validation)]
    [Trait(TestTraits.Rule, "RN-09")]
    [InlineData("""{ "nrc": "", "cursoId": 1, "profesorId": 1, "periodoId": 1, "cupo": 5, "modalidad": "Virtual" }""", "Nrc")]
    [InlineData("""{ "nrc": "12345678901", "cursoId": 1, "profesorId": 1, "periodoId": 1, "cupo": 5, "modalidad": "Virtual" }""", "Nrc")]   // NRC de 11
    [InlineData("""{ "nrc": "N1", "profesorId": 1, "periodoId": 1, "cupo": 5, "modalidad": "Virtual" }""", "CursoId")]
    [InlineData("""{ "nrc": "N1", "cursoId": 1, "periodoId": 1, "cupo": 5, "modalidad": "Virtual" }""", "ProfesorId")]
    [InlineData("""{ "nrc": "N1", "cursoId": 1, "profesorId": 1, "cupo": 5, "modalidad": "Virtual" }""", "PeriodoId")]
    [InlineData("""{ "nrc": "N1", "cursoId": 1, "profesorId": 1, "periodoId": 1, "modalidad": "Virtual" }""", "Cupo")]
    [InlineData("""{ "nrc": "N1", "cursoId": 1, "profesorId": 1, "periodoId": 1, "cupo": 0, "modalidad": "Virtual" }""", "Cupo")]
    [InlineData("""{ "nrc": "N1", "cursoId": 1, "profesorId": 1, "periodoId": 1, "cupo": 5 }""", "Modalidad")]
    [InlineData("""{ "nrc": "N1", "cursoId": 1, "profesorId": 1, "periodoId": 1, "cupo": 5, "modalidad": "Remota" }""", "modalidad")]
    [InlineData("""{ "nrc": "N1", "cursoId": 1, "profesorId": 1, "periodoId": 1, "cupo": 5, "modalidad": "Presencial" }""", "AulaId")]      // presencial sin aula
    [InlineData("""{ "nrc": "N1", "cursoId": 1, "profesorId": 1, "periodoId": 1, "cupo": 5, "modalidad": "Hibrida" }""", "AulaId")]         // híbrida sin aula
    [InlineData("""{ "nrc": "N1", "cursoId": 1, "profesorId": 1, "periodoId": 1, "aulaId": 1, "cupo": 5, "modalidad": "Virtual" }""", "AulaId")] // virtual con aula
    public async Task Create_InvalidField_Returns400(string cuerpo, string campo)
    {
        var admin = await Auth.AsAdministradorAsync();
        using var contenido = new StringContent(cuerpo, Encoding.UTF8, "application/json");

        await ProblemDetailsAssertions.AssertValidationAsync(await admin.Client.PostAsync(new Uri(Grupos, UriKind.Relative), contenido), campo);
    }

    [Theory(DisplayName = "Un curso, profesor, periodo o aula inexistentes responden 404")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.NotFound)]
    [InlineData("curso")]
    [InlineData("profesor")]
    [InlineData("periodo")]
    [InlineData("aula")]
    public async Task Create_UnknownReference_Returns404(string referencia)
    {
        var refs = await RefsAsync();
        var admin = await Auth.AsAdministradorAsync();
        var request = referencia switch
        {
            "curso" => Request(refs) with { CursoId = 999999 },
            "profesor" => Request(refs) with { ProfesorId = 999999 },
            "periodo" => Request(refs) with { PeriodoId = 999999 },
            _ => Request(refs) with { AulaId = 999999 },
        };

        await ProblemDetailsAssertions.AssertProblemAsync(await admin.Client.PostJsonAsync(Grupos, request), HttpStatusCode.NotFound);
    }

    [Theory(DisplayName = "Un curso, profesor o aula inactivos responden 409 (RN-17)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-17")]
    [InlineData(false, true, true)]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    public async Task Create_InactiveReference_Returns409(bool cursoActivo, bool profesorActivo, bool aulaActiva)
    {
        var refs = await RefsAsync(cursoActivo, profesorActivo, aulaActiva);
        var admin = await Auth.AsAdministradorAsync();

        await ProblemDetailsAssertions.AssertCodeAsync(await admin.Client.PostJsonAsync(Grupos, Request(refs)), HttpStatusCode.Conflict, "RN-17");
    }

    [Theory(DisplayName = "Un cupo mayor que la capacidad del aula responde 409; igual a la capacidad, 201 (RN-09)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-09")]
    [InlineData(Modalidad.Presencial, 31, false)]
    [InlineData(Modalidad.Hibrida, 31, false)]
    [InlineData(Modalidad.Presencial, 30, true)]
    public async Task Create_CupoVsCapacidad(Modalidad modalidad, int cupo, bool permitido)
    {
        var refs = await RefsAsync(capacidad: 30);
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.PostJsonAsync(Grupos, Request(refs, cupo: cupo, modalidad: modalidad));

        if (permitido)
        {
            await response.ShouldBeAsync(HttpStatusCode.Created);
        }
        else
        {
            await ProblemDetailsAssertions.AssertCodeAsync(response, HttpStatusCode.Conflict, "RN-09");
        }
    }

    [Fact(DisplayName = "Un NRC ya usado responde 409, sin distinguir mayúsculas (RN-13)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-13")]
    public async Task Create_DuplicateNrc_Returns409()
    {
        var existente = await Data.CreateGrupoAsync();
        var refs = await RefsAsync();
        var admin = await Auth.AsAdministradorAsync();

        await ProblemDetailsAssertions.AssertCodeAsync(
            await admin.Client.PostJsonAsync(Grupos, Request(refs, nrc: existente.Nrc.ToLowerInvariant())), HttpStatusCode.Conflict, "RN-13");
    }
}
