using System.Net;

using Matricula.Application.Aulas;
using Matricula.Domain.Enums;
using Matricula.IntegrationTests.Infrastructure;

namespace Matricula.IntegrationTests.Aulas;

/// <summary>
/// <c>PUT /api/v1/aulas/{id}</c>: modifica un aula, también inactiva (RF-36).
/// Puede llamarlo: Administrador. Reglas: RN-09, RN-13. Spec: <c>specs/SPEC-05-catalogos.md</c>. Matriz: sección B, fila 49.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class UpdateAulaTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "PUT /api/v1/aulas/{id}";

    private static string Path(int id) => $"/api/v1/aulas/{id}";

    [Theory(DisplayName = "Actualiza el aula, también si está inactiva")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    [Trait(TestTraits.Rule, "RF-36")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Update_Valid_ChangesData(bool activo)
    {
        var aula = await Data.CreateAulaAsync(activo: activo);
        var admin = await Auth.AsAdministradorAsync();

        var actualizada = await (await admin.Client.PutJsonAsync(Path(aula.Id), new UpdateAulaRequest("lab-9", null, 40))).ReadAsAsync<AulaResponse>();

        Assert.Equal(("LAB-9", (string?)null, 40, activo), (actualizada.Codigo, actualizada.Ubicacion, actualizada.Capacidad, actualizada.Activo));
    }

    [Theory(DisplayName = "Un dato inválido responde 400")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Validation)]
    [InlineData("", 10, "Codigo")]
    [InlineData("A1", -1, "Capacidad")]
    public async Task Update_InvalidField_Returns400(string codigo, int capacidad, string campo)
    {
        var aula = await Data.CreateAulaAsync();
        var admin = await Auth.AsAdministradorAsync();

        await ProblemDetailsAssertions.AssertValidationAsync(
            await admin.Client.PutJsonAsync(Path(aula.Id), new UpdateAulaRequest(codigo, null, capacidad)), campo);
    }

    [Theory(DisplayName = "El código de otra aula responde 409, aunque esté inactiva (RN-13)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-13")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Update_CodigoOfAnother_Returns409(bool otraActiva)
    {
        var aula = await Data.CreateAulaAsync();
        var otra = await Data.CreateAulaAsync(activo: otraActiva);
        var admin = await Auth.AsAdministradorAsync();

        await ProblemDetailsAssertions.AssertCodeAsync(
            await admin.Client.PutJsonAsync(Path(aula.Id), new UpdateAulaRequest(otra.Codigo, null, 30)), HttpStatusCode.Conflict, "RN-13");
    }

    [Fact(DisplayName = "Bajar la capacidad por debajo del cupo de un grupo activo responde 409 (RN-09)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-09")]
    public async Task Update_CapacidadBelowActiveCupo_Returns409()
    {
        var aula = await Data.CreateAulaAsync(capacidad: 30);
        await Data.CreateGrupoAsync(EstadoGrupo.Abierto, cupo: 25, aulaId: aula.Id);
        var admin = await Auth.AsAdministradorAsync();

        await ProblemDetailsAssertions.AssertCodeAsync(
            await admin.Client.PutJsonAsync(Path(aula.Id), new UpdateAulaRequest(aula.Codigo, null, 24)), HttpStatusCode.Conflict, "RN-09");
    }

    [Fact(DisplayName = "La capacidad puede bajar hasta el cupo exacto, y los grupos finalizados o cancelados no cuentan (RN-09)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-09")]
    public async Task Update_CapacidadEqualToCupoOrInactiveGrupos_Returns200()
    {
        var aula = await Data.CreateAulaAsync(capacidad: 30);
        await Data.CreateGrupoAsync(EstadoGrupo.Abierto, cupo: 25, aulaId: aula.Id);
        await Data.CreateGrupoAsync(EstadoGrupo.Finalizado, cupo: 30, aulaId: aula.Id);
        await Data.CreateGrupoAsync(EstadoGrupo.Cancelado, cupo: 30, aulaId: aula.Id);
        var admin = await Auth.AsAdministradorAsync();

        await (await admin.Client.PutJsonAsync(Path(aula.Id), new UpdateAulaRequest(aula.Codigo, null, 25))).ShouldBeAsync(HttpStatusCode.OK);
    }

    [Fact(DisplayName = "Un aula inexistente responde 404")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.NotFound)]
    public async Task Update_Unknown_Returns404()
    {
        var admin = await Auth.AsAdministradorAsync();

        await ProblemDetailsAssertions.AssertProblemAsync(
            await admin.Client.PutJsonAsync(Path(999999), new UpdateAulaRequest("X1", null, 10)), HttpStatusCode.NotFound);
    }
}
