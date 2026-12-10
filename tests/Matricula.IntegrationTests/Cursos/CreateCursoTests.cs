using System.Net;
using System.Text;

using Matricula.Application.Cursos;
using Matricula.Domain.Entities;
using Matricula.Domain.Enums;
using Matricula.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Matricula.IntegrationTests.Cursos;

/// <summary>
/// <c>POST /api/v1/cursos</c>: registra un curso del catálogo (RF-30).
/// Puede llamarlo: Administrador. Reglas: RN-13, RN-39, RN-42. Spec: <c>specs/SPEC-05-catalogos.md</c>. Matriz: sección B, fila 39.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class CreateCursoTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "POST /api/v1/cursos";
    private const string Cursos = "/api/v1/cursos";

    private static CreateCursoRequest Valid(string codigo = "PROG-101") =>
        new(codigo, "Programación I", "Fundamentos", 60, 85000.50m, NivelCurso.Basico);

    [Fact(DisplayName = "Crea el curso activo con el código en mayúsculas y responde 201 con Location")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    [Trait(TestTraits.Rule, "RF-30")]
    public async Task Create_Valid_Returns201()
    {
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.PostJsonAsync(Cursos, Valid(codigo: "  prog-101 "));

        var curso = await response.ReadAsAsync<CursoResponse>(HttpStatusCode.Created);
        Assert.Equal(("PROG-101", 60, 85000.50m, NivelCurso.Basico), (curso.Codigo, curso.DuracionHoras, curso.Costo, curso.Nivel));
        Assert.True(curso.Activo);
        await (await admin.Client.GetAsync(response.Headers.Location)).ShouldBeAsync(HttpStatusCode.OK);
    }

    [Fact(DisplayName = "La creación queda en la auditoría (RN-42)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.SideEffect)]
    [Trait(TestTraits.Rule, "RN-42")]
    public async Task Create_Valid_IsAudited()
    {
        var admin = await Auth.AsAdministradorAsync();

        var curso = await (await admin.Client.PostJsonAsync(Cursos, Valid())).ReadAsAsync<CursoResponse>(HttpStatusCode.Created);

        var registro = await Db.QueryAsync(db => db.Set<RegistroAuditoria>().SingleAsync(r => r.Entidad == nameof(Curso) && r.EntidadId == curso.Id));
        Assert.Equal(AccionAuditoria.Creacion, registro.Accion);
        Assert.Equal(admin.UsuarioId, registro.UsuarioId);
    }

    [Theory(DisplayName = "Un dato inválido responde 400")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Validation)]
    [InlineData("""{ "codigo": "", "nombre": "N", "duracionHoras": 1, "costo": 1, "nivel": "Basico" }""", "Codigo")]                       // sin código
    [InlineData("""{ "codigo": "XXXXXXXXXXXXXXXXXXXXX", "nombre": "N", "duracionHoras": 1, "costo": 1, "nivel": "Basico" }""", "Codigo")]  // código de 21
    [InlineData("""{ "codigo": "C1", "nombre": "", "duracionHoras": 1, "costo": 1, "nivel": "Basico" }""", "Nombre")]                     // sin nombre
    [InlineData("""{ "codigo": "C1", "nombre": "N", "duracionHoras": 0, "costo": 1, "nivel": "Basico" }""", "DuracionHoras")]             // duración 0
    [InlineData("""{ "codigo": "C1", "nombre": "N", "duracionHoras": 1, "nivel": "Basico" }""", "Costo")]                                 // sin costo
    [InlineData("""{ "codigo": "C1", "nombre": "N", "duracionHoras": 1, "costo": -1, "nivel": "Basico" }""", "Costo")]                    // costo negativo
    [InlineData("""{ "codigo": "C1", "nombre": "N", "duracionHoras": 1, "costo": 1.005, "nivel": "Basico" }""", "Costo")]                 // tres decimales
    [InlineData("""{ "codigo": "C1", "nombre": "N", "duracionHoras": 1, "costo": 123456789, "nivel": "Basico" }""", "Costo")]             // nueve dígitos enteros
    [InlineData("""{ "codigo": "C1", "nombre": "N", "duracionHoras": 1, "costo": 1 }""", "Nivel")]                                        // sin nivel
    [InlineData("""{ "codigo": "C1", "nombre": "N", "duracionHoras": 1, "costo": 1, "nivel": "Experto" }""", "nivel")]                    // nivel desconocido
    public async Task Create_InvalidField_Returns400(string cuerpo, string campo)
    {
        var admin = await Auth.AsAdministradorAsync();
        using var contenido = new StringContent(cuerpo, Encoding.UTF8, "application/json");

        var response = await admin.Client.PostAsync(new Uri(Cursos, UriKind.Relative), contenido);

        await ProblemDetailsAssertions.AssertValidationAsync(response, campo);
    }

    [Fact(DisplayName = "Un código de un curso activo responde 409, sin distinguir mayúsculas (RN-13)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-13")]
    public async Task Create_DuplicateCodigo_Returns409()
    {
        await Data.CreateCursoAsync(codigo: "PROG-101");
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.PostJsonAsync(Cursos, Valid(codigo: "prog-101"));

        await ProblemDetailsAssertions.AssertCodeAsync(response, HttpStatusCode.Conflict, "RN-13");
    }

    [Fact(DisplayName = "El código de un curso inactivo responde 409 con su cursoId para reactivarlo (RN-39)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-39")]
    public async Task Create_CodigoOfInactive_Returns409WithCursoId()
    {
        var inactivo = await Data.CreateCursoAsync(activo: false, codigo: "PROG-101");
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.PostJsonAsync(Cursos, Valid());

        var problem = await ProblemDetailsAssertions.AssertCodeAsync(response, HttpStatusCode.Conflict, "RN-39");
        Assert.Equal(inactivo.Id, problem.GetProperty("cursoId").GetInt32());
    }
}
