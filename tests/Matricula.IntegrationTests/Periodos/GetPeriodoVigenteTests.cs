using System.Net;

using Matricula.Application.Periodos;
using Matricula.IntegrationTests.Infrastructure;

namespace Matricula.IntegrationTests.Periodos;

/// <summary>
/// <c>GET /api/v1/periodos/vigente</c>: el periodo que contiene hoy, desde el inicio de la matrícula hasta el fin de
/// clases, con la fecha local del instituto (RF-40, decisión 9 del mapa). Es anónimo.
/// Spec: <c>specs/SPEC-05-catalogos.md</c>. Matriz: sección B, fila 57.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class GetPeriodoVigenteTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "GET /api/v1/periodos/vigente";
    private const string Vigente = "/api/v1/periodos/vigente";

    [Theory(DisplayName = "Es vigente desde el día que abre la matrícula hasta el último día de clases, inclusive")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    [InlineData(0, 90, true)]     // abre la matrícula hoy
    [InlineData(-90, 0, true)]    // hoy terminan las clases
    [InlineData(-90, -1, false)]  // las clases terminaron ayer
    [InlineData(1, 90, false)]    // la matrícula abre mañana
    public async Task Get_Boundaries_AreInclusive(int inicioMatricula, int finClases, bool vigente)
    {
        var periodo = await Data.CreatePeriodoAsync(
            inicioMatricula: inicioMatricula, finMatricula: inicioMatricula + 1, inicioClases: inicioMatricula + 1, finClases: finClases, limiteRetiro: inicioMatricula + 1);

        var response = await Auth.Anonymous().GetPathAsync(Vigente);

        if (vigente)
        {
            Assert.Equal(periodo.Id, (await response.ReadAsAsync<PeriodoResponse>()).Id);
        }
        else
        {
            await ProblemDetailsAssertions.AssertProblemAsync(response, HttpStatusCode.NotFound);
        }
    }

    [Fact(DisplayName = "Si dos periodos contienen hoy, gana el que abrió la matrícula más tarde")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    public async Task Get_TwoCandidates_ReturnsLatestMatricula()
    {
        // El periodo anterior todavía tiene clases mientras abre la matrícula del siguiente.
        await Data.CreatePeriodoAsync(inicioMatricula: -60, finMatricula: -50, inicioClases: -49, finClases: 20, limiteRetiro: -30);
        var siguiente = await Data.CreatePeriodoAsync(inicioMatricula: -2, finMatricula: 10, inicioClases: 21, finClases: 100, limiteRetiro: 40);

        Assert.Equal(siguiente.Id, (await (await Auth.Anonymous().GetPathAsync(Vigente)).ReadAsAsync<PeriodoResponse>()).Id);
    }

    [Theory(DisplayName = "Usa la fecha de Costa Rica, no la UTC: a las 20:00 locales todavía es hoy (decisión 9)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    [Trait(TestTraits.Rule, "Decision-9")]
    [InlineData(0, true)]    // abre hoy según Costa Rica
    [InlineData(1, false)]   // abre "mañana" en Costa Rica, aunque en UTC ya sea ese día
    public async Task Get_UsesLocalDate(int inicioMatricula, bool vigente)
    {
        // Lleva el reloj a las 02:00 UTC del próximo día UTC: en Costa Rica (UTC-6) son las 20:00 del día anterior.
        var ahora = Clock.GetUtcNow();
        Clock.Advance(ahora.UtcDateTime.Date.AddDays(1).AddHours(2) - ahora.UtcDateTime);
        var periodo = await Data.CreatePeriodoAsync(
            inicioMatricula: inicioMatricula, finMatricula: inicioMatricula + 1, inicioClases: inicioMatricula + 1, finClases: 90, limiteRetiro: inicioMatricula + 1);
        Assert.NotEqual(DateOnly.FromDateTime(Clock.GetUtcNow().UtcDateTime), Data.Today);

        var response = await Auth.Anonymous().GetPathAsync(Vigente);

        if (vigente)
        {
            Assert.Equal(periodo.Id, (await response.ReadAsAsync<PeriodoResponse>()).Id);
        }
        else
        {
            await ProblemDetailsAssertions.AssertProblemAsync(response, HttpStatusCode.NotFound);
        }
    }

    [Fact(DisplayName = "Sin periodos responde 404")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.NotFound)]
    public async Task Get_NoPeriodos_Returns404()
    {
        await ProblemDetailsAssertions.AssertProblemAsync(await Auth.Anonymous().GetPathAsync(Vigente), HttpStatusCode.NotFound);
    }
}
