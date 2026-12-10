using System.Net;

using Matricula.Application.Periodos;
using Matricula.IntegrationTests.Infrastructure;

namespace Matricula.IntegrationTests.Periodos;

/// <summary>
/// <c>PUT /api/v1/periodos/{id}</c>: corrige el nombre o las fechas de un periodo, también pasado (RF-39).
/// Puede llamarlo: Administrador. Reglas: RN-13, RN-16. Spec: <c>specs/SPEC-05-catalogos.md</c>. Matriz: sección B, fila 59.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class UpdatePeriodoTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "PUT /api/v1/periodos/{id}";

    private static string Path(int id) => $"/api/v1/periodos/{id}";

    private static UpdatePeriodoRequest Valid(string nombre = "2025-II") =>
        new(nombre, new DateOnly(2025, 7, 15), new DateOnly(2025, 11, 30), new DateOnly(2025, 7, 1), new DateOnly(2025, 7, 20), new DateOnly(2025, 8, 15));

    [Fact(DisplayName = "Actualiza un periodo pasado")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    public async Task Update_PastPeriodo_ChangesData()
    {
        var periodo = await Data.CreatePeriodoAsync(inicioMatricula: -400, finMatricula: -390, inicioClases: -389, finClases: -300, limiteRetiro: -350);
        var admin = await Auth.AsAdministradorAsync();

        var actualizado = await (await admin.Client.PutJsonAsync(Path(periodo.Id), Valid(nombre: "2025-ii"))).ReadAsAsync<PeriodoResponse>();

        Assert.Equal(("2025-II", new DateOnly(2025, 7, 15), new DateOnly(2025, 8, 15)), (actualizado.Nombre, actualizado.InicioClases, actualizado.FechaLimiteRetiro));
    }

    [Fact(DisplayName = "Conservar su propio nombre no choca consigo mismo")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    public async Task Update_SameNombre_Succeeds()
    {
        var periodo = await Data.CreatePeriodoAsync(nombre: "2025-II");
        var admin = await Auth.AsAdministradorAsync();

        await (await admin.Client.PutJsonAsync(Path(periodo.Id), Valid())).ShouldBeAsync(HttpStatusCode.OK);
    }

    [Theory(DisplayName = "Un dato inválido o unas fechas incoherentes responden 400 (RN-16)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Validation)]
    [Trait(TestTraits.Rule, "RN-16")]
    [InlineData("nombre", "Nombre")]
    [InlineData("sin-fin-clases", "FinClases")]
    [InlineData("clases-invertidas", "FinClases")]
    [InlineData("retiro-despues", "FechaLimiteRetiro")]
    public async Task Update_Invalid_Returns400(string caso, string campo)
    {
        var periodo = await Data.CreatePeriodoAsync();
        var admin = await Auth.AsAdministradorAsync();
        var request = caso switch
        {
            "nombre" => Valid(nombre: " "),
            "sin-fin-clases" => Valid() with { FinClases = null },
            "clases-invertidas" => Valid() with { FinClases = new DateOnly(2025, 7, 10) },
            _ => Valid() with { FechaLimiteRetiro = new DateOnly(2025, 12, 1) },
        };

        await ProblemDetailsAssertions.AssertValidationAsync(await admin.Client.PutJsonAsync(Path(periodo.Id), request), campo);
    }

    [Fact(DisplayName = "El nombre de otro periodo responde 409 (RN-13)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-13")]
    public async Task Update_NombreOfAnother_Returns409()
    {
        var periodo = await Data.CreatePeriodoAsync();
        await Data.CreatePeriodoAsync(nombre: "2025-II");
        var admin = await Auth.AsAdministradorAsync();

        await ProblemDetailsAssertions.AssertCodeAsync(
            await admin.Client.PutJsonAsync(Path(periodo.Id), Valid(nombre: "2025-ii")), HttpStatusCode.Conflict, "RN-13");
    }

    [Fact(DisplayName = "Un periodo inexistente responde 404")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.NotFound)]
    public async Task Update_Unknown_Returns404()
    {
        var admin = await Auth.AsAdministradorAsync();

        await ProblemDetailsAssertions.AssertProblemAsync(await admin.Client.PutJsonAsync(Path(999999), Valid()), HttpStatusCode.NotFound);
    }
}
