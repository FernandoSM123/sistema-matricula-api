using System.Net;

using Matricula.Application.Aulas;
using Matricula.IntegrationTests.Infrastructure;

namespace Matricula.IntegrationTests.Aulas;

/// <summary>
/// <c>POST /api/v1/aulas</c>: registra un aula (RF-34).
/// Puede llamarlo: Administrador. Reglas: RN-13, RN-39. Spec: <c>specs/SPEC-05-catalogos.md</c>. Matriz: sección B, fila 47.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class CreateAulaTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "POST /api/v1/aulas";
    private const string Aulas = "/api/v1/aulas";

    [Fact(DisplayName = "Crea el aula activa con el código en mayúsculas y responde 201 con Location")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    [Trait(TestTraits.Rule, "RF-34")]
    public async Task Create_Valid_Returns201()
    {
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.PostJsonAsync(Aulas, new CreateAulaRequest(" lab-1 ", "Edificio B, piso 2", 25));

        var aula = await response.ReadAsAsync<AulaResponse>(HttpStatusCode.Created);
        Assert.Equal(("LAB-1", "Edificio B, piso 2", 25, true), (aula.Codigo, aula.Ubicacion, aula.Capacidad, aula.Activo));
        await (await admin.Client.GetAsync(response.Headers.Location)).ShouldBeAsync(HttpStatusCode.OK);
    }

    [Theory(DisplayName = "Un dato inválido responde 400")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Validation)]
    [InlineData("", 0, 10, "Codigo")]                       // sin código
    [InlineData("XXXXXXXXXXXXXXXXXXXXX", 0, 10, "Codigo")]  // código de 21
    [InlineData("A1", 151, 10, "Ubicacion")]                // ubicación de 151
    [InlineData("A1", 0, 0, "Capacidad")]                   // capacidad 0
    public async Task Create_InvalidField_Returns400(string codigo, int largoUbicacion, int capacidad, string campo)
    {
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.PostJsonAsync(Aulas,
            new CreateAulaRequest(codigo, largoUbicacion == 0 ? null : new string('u', largoUbicacion), capacidad));

        await ProblemDetailsAssertions.AssertValidationAsync(response, campo);
    }

    [Fact(DisplayName = "El código de un aula activa responde 409, sin distinguir mayúsculas (RN-13)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-13")]
    public async Task Create_DuplicateCodigo_Returns409()
    {
        await Data.CreateAulaAsync(codigo: "LAB-1");
        var admin = await Auth.AsAdministradorAsync();

        await ProblemDetailsAssertions.AssertCodeAsync(
            await admin.Client.PostJsonAsync(Aulas, new CreateAulaRequest("lab-1", null, 20)), HttpStatusCode.Conflict, "RN-13");
    }

    [Fact(DisplayName = "El código de un aula inactiva responde 409 con su aulaId para reactivarla (RN-39)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-39")]
    public async Task Create_CodigoOfInactive_Returns409WithAulaId()
    {
        var inactiva = await Data.CreateAulaAsync(activo: false, codigo: "LAB-1");
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.PostJsonAsync(Aulas, new CreateAulaRequest("LAB-1", null, 20));

        var problem = await ProblemDetailsAssertions.AssertCodeAsync(response, HttpStatusCode.Conflict, "RN-39");
        Assert.Equal(inactiva.Id, problem.GetProperty("aulaId").GetInt32());
    }
}
