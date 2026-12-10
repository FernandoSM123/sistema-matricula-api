using System.Net;

using Matricula.Application.Profesores;
using Matricula.IntegrationTests.Infrastructure;

namespace Matricula.IntegrationTests.Profesores;

/// <summary>
/// <c>GET /api/v1/profesores/{id}</c>: detalle de un profesor (RF-22).
/// Puede llamarlo: Administrador. Spec: <c>specs/SPEC-04-profesores.md</c>. Matriz: sección B, fila 35.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class GetProfesorTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "GET /api/v1/profesores/{id}";

    [Fact(DisplayName = "Devuelve los datos personales, laborales y de la cuenta")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    public async Task Get_Existing_ReturnsDetail()
    {
        var profesor = await Data.CreateProfesorAsync(activo: false, nombre: "Elena", apellidos: "Rojas", cedula: "CED-ELENA", especialidad: "Física");
        var admin = await Auth.AsAdministradorAsync();

        var detalle = await (await admin.Client.GetPathAsync($"/api/v1/profesores/{profesor.Id}")).ReadAsAsync<ProfesorResponse>();

        Assert.Equal((profesor.Id, profesor.UsuarioId), (detalle.Id, detalle.UsuarioId));
        Assert.Equal(("CED-ELENA", "Elena", "Rojas", "Física"), (detalle.Cedula, detalle.Nombre, detalle.Apellidos, detalle.Especialidad));
        Assert.Equal(profesor.Usuario.Correo, detalle.Correo);
        Assert.False(detalle.Activo);
    }

    [Fact(DisplayName = "Un profesor inexistente responde 404")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.NotFound)]
    public async Task Get_Unknown_Returns404()
    {
        var admin = await Auth.AsAdministradorAsync();

        await ProblemDetailsAssertions.AssertProblemAsync(await admin.Client.GetPathAsync("/api/v1/profesores/999999"), HttpStatusCode.NotFound);
    }
}
