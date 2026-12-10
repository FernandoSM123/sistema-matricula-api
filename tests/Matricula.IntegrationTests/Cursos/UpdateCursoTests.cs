using System.Net;

using Matricula.Application.Cursos;
using Matricula.Domain.Enums;
using Matricula.IntegrationTests.Infrastructure;

namespace Matricula.IntegrationTests.Cursos;

/// <summary>
/// <c>PUT /api/v1/cursos/{id}</c>: modifica un curso, también inactivo (RF-32).
/// Puede llamarlo: Administrador. Reglas: RN-13. Spec: <c>specs/SPEC-05-catalogos.md</c>. Matriz: sección B, fila 41.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class UpdateCursoTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "PUT /api/v1/cursos/{id}";

    private static string Path(int id) => $"/api/v1/cursos/{id}";

    private static UpdateCursoRequest Valid(string codigo = "PROG-102") =>
        new(codigo, "Programación II", null, 80, 90000m, NivelCurso.Intermedio);

    [Theory(DisplayName = "Actualiza el curso, también si está inactivo")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    [Trait(TestTraits.Rule, "RF-32")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Update_Valid_ChangesData(bool activo)
    {
        var curso = await Data.CreateCursoAsync(activo: activo);
        var admin = await Auth.AsAdministradorAsync();

        var actualizado = await (await admin.Client.PutJsonAsync(Path(curso.Id), Valid())).ReadAsAsync<CursoResponse>();

        Assert.Equal(("PROG-102", "Programación II", 80, NivelCurso.Intermedio), (actualizado.Codigo, actualizado.Nombre, actualizado.DuracionHoras, actualizado.Nivel));
        Assert.Equal(activo, actualizado.Activo);
    }

    [Fact(DisplayName = "Conservar su propio código no choca consigo mismo")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    public async Task Update_SameCodigo_Succeeds()
    {
        var curso = await Data.CreateCursoAsync(codigo: "PROG-101");
        var admin = await Auth.AsAdministradorAsync();

        await (await admin.Client.PutJsonAsync(Path(curso.Id), Valid(codigo: "prog-101"))).ShouldBeAsync(HttpStatusCode.OK);
    }

    [Theory(DisplayName = "Un dato inválido responde 400")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Validation)]
    [InlineData("", "N", 10, "Codigo")]       // sin código
    [InlineData("C1", "", 10, "Nombre")]      // sin nombre
    [InlineData("C1", "N", -5, "DuracionHoras")] // duración negativa
    public async Task Update_InvalidField_Returns400(string codigo, string nombre, int horas, string campo)
    {
        var curso = await Data.CreateCursoAsync();
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.PutJsonAsync(Path(curso.Id), new UpdateCursoRequest(codigo, nombre, null, horas, 1m, NivelCurso.Basico));

        await ProblemDetailsAssertions.AssertValidationAsync(response, campo);
    }

    [Theory(DisplayName = "El código de otro curso responde 409, aunque esté inactivo (RN-13)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-13")]
    [InlineData(true)]
    [InlineData(false)]   // al editar, reactivar el otro no resolvería el conflicto: también es RN-13
    public async Task Update_CodigoOfAnother_Returns409(bool otroActivo)
    {
        var curso = await Data.CreateCursoAsync();
        var otro = await Data.CreateCursoAsync(activo: otroActivo);
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.PutJsonAsync(Path(curso.Id), Valid(codigo: otro.Codigo));

        await ProblemDetailsAssertions.AssertCodeAsync(response, HttpStatusCode.Conflict, "RN-13");
    }

    [Fact(DisplayName = "Un curso inexistente responde 404")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.NotFound)]
    public async Task Update_Unknown_Returns404()
    {
        var admin = await Auth.AsAdministradorAsync();

        await ProblemDetailsAssertions.AssertProblemAsync(await admin.Client.PutJsonAsync(Path(999999), Valid()), HttpStatusCode.NotFound);
    }
}
