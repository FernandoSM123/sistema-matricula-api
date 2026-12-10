using System.Net;

using Matricula.Application.Periodos;
using Matricula.IntegrationTests.Infrastructure;

namespace Matricula.IntegrationTests.Periodos;

/// <summary>
/// <c>POST /api/v1/periodos</c>: registra un periodo académico con sus fechas (RF-39).
/// Puede llamarlo: Administrador. Reglas: RN-13, RN-16. Spec: <c>specs/SPEC-05-catalogos.md</c>. Matriz: sección B, fila 55.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class CreatePeriodoTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "POST /api/v1/periodos";
    private const string Periodos = "/api/v1/periodos";

    // Matrícula del 1 al 20 de enero, clases del 15 de enero al 30 de abril y retiro hasta el 15 de febrero.
    private static CreatePeriodoRequest Valid(string nombre = "2027-I") =>
        new(nombre, new DateOnly(2027, 1, 15), new DateOnly(2027, 4, 30), new DateOnly(2027, 1, 1), new DateOnly(2027, 1, 20), new DateOnly(2027, 2, 15));

    [Fact(DisplayName = "Crea el periodo con el nombre en mayúsculas y responde 201 con Location; la matrícula tardía se permite (RN-16)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    [Trait(TestTraits.Rule, "RN-16")]
    public async Task Create_Valid_Returns201()
    {
        // La matrícula termina el 20 de enero, después del inicio de clases (15 de enero): matrícula tardía.
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.PostJsonAsync(Periodos, Valid(nombre: " 2027-i "));

        var periodo = await response.ReadAsAsync<PeriodoResponse>(HttpStatusCode.Created);
        Assert.Equal(("2027-I", new DateOnly(2027, 1, 15), new DateOnly(2027, 2, 15)), (periodo.Nombre, periodo.InicioClases, periodo.FechaLimiteRetiro));
        await (await admin.Client.GetAsync(response.Headers.Location)).ShouldBeAsync(HttpStatusCode.OK);
    }

    [Theory(DisplayName = "Los extremos permitidos de RN-16 se aceptan")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    [Trait(TestTraits.Rule, "RN-16")]
    [InlineData("2027-04-30", "2027-02-15")]   // la matrícula termina el mismo día que las clases
    [InlineData("2027-01-20", "2027-01-01")]   // retiro el día que abre la matrícula
    [InlineData("2027-01-20", "2027-04-30")]   // retiro el último día de clases
    public async Task Create_BoundaryDates_Returns201(string finMatricula, string limiteRetiro)
    {
        var admin = await Auth.AsAdministradorAsync();

        var request = Valid() with { FinMatricula = DateOnly.Parse(finMatricula, System.Globalization.CultureInfo.InvariantCulture), FechaLimiteRetiro = DateOnly.Parse(limiteRetiro, System.Globalization.CultureInfo.InvariantCulture) };

        await (await admin.Client.PostJsonAsync(Periodos, request)).ShouldBeAsync(HttpStatusCode.Created);
    }

    [Theory(DisplayName = "Un nombre vacío o largo, o una fecha que falta, responden 400")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Validation)]
    [InlineData("Nombre")]
    [InlineData("NombreLargo")]
    [InlineData("InicioClases")]
    [InlineData("FinClases")]
    [InlineData("InicioMatricula")]
    [InlineData("FinMatricula")]
    [InlineData("FechaLimiteRetiro")]
    public async Task Create_MissingField_Returns400(string caso)
    {
        var admin = await Auth.AsAdministradorAsync();
        var request = caso switch
        {
            "Nombre" => Valid(nombre: ""),
            "NombreLargo" => Valid(nombre: new string('P', 51)),
            "InicioClases" => Valid() with { InicioClases = null },
            "FinClases" => Valid() with { FinClases = null },
            "InicioMatricula" => Valid() with { InicioMatricula = null },
            "FinMatricula" => Valid() with { FinMatricula = null },
            _ => Valid() with { FechaLimiteRetiro = null },
        };

        await ProblemDetailsAssertions.AssertValidationAsync(
            await admin.Client.PostJsonAsync(Periodos, request), caso == "NombreLargo" ? "Nombre" : caso);
    }

    [Theory(DisplayName = "Unas fechas incoherentes responden 400 en el campo que fallan (RN-16)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Validation)]
    [Trait(TestTraits.Rule, "RN-16")]
    [InlineData("matricula-invertida", "FinMatricula")]   // la matrícula termina antes de empezar
    [InlineData("matricula-un-dia", "FinMatricula")]      // inicio y fin de la matrícula el mismo día
    [InlineData("clases-invertidas", "FinClases")]        // las clases terminan antes de empezar
    [InlineData("matricula-tras-clases", "FinMatricula")] // la matrícula termina después de las clases
    [InlineData("retiro-antes", "FechaLimiteRetiro")]     // retiro antes de abrir la matrícula
    [InlineData("retiro-despues", "FechaLimiteRetiro")]   // retiro después de las clases
    public async Task Create_IncoherentDates_Returns400(string caso, string campo)
    {
        var admin = await Auth.AsAdministradorAsync();
        var request = caso switch
        {
            "matricula-invertida" => Valid() with { FinMatricula = new DateOnly(2026, 12, 20) },
            "matricula-un-dia" => Valid() with { FinMatricula = new DateOnly(2027, 1, 1) },
            "clases-invertidas" => Valid() with { FinClases = new DateOnly(2027, 1, 10) },
            "matricula-tras-clases" => Valid() with { FinMatricula = new DateOnly(2027, 5, 1) },
            "retiro-antes" => Valid() with { FechaLimiteRetiro = new DateOnly(2026, 12, 31) },
            _ => Valid() with { FechaLimiteRetiro = new DateOnly(2027, 5, 1) },
        };

        await ProblemDetailsAssertions.AssertValidationAsync(await admin.Client.PostJsonAsync(Periodos, request), campo);
    }

    [Fact(DisplayName = "Un nombre ya usado responde 409, sin distinguir mayúsculas (RN-13)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-13")]
    public async Task Create_DuplicateNombre_Returns409()
    {
        await Data.CreatePeriodoAsync(nombre: "2027-I");
        var admin = await Auth.AsAdministradorAsync();

        await ProblemDetailsAssertions.AssertCodeAsync(
            await admin.Client.PostJsonAsync(Periodos, Valid(nombre: "2027-i")), HttpStatusCode.Conflict, "RN-13");
    }
}
