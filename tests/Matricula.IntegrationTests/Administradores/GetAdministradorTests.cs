using System.Net;

using Matricula.Application.Administradores;
using Matricula.IntegrationTests.Infrastructure;

namespace Matricula.IntegrationTests.Administradores;

/// <summary>
/// <c>GET /api/v1/administradores/{id}</c>: detalle de un administrador (RF-55).
/// Puede llamarlo: Administrador. Spec: <c>specs/SPEC-02-acceso.md</c>. Matriz: sección B, fila 13.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class GetAdministradorTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "GET /api/v1/administradores/{id}";

    [Fact(DisplayName = "Devuelve los datos personales y de la cuenta, también de un inactivo")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    public async Task Get_Existing_ReturnsDetail()
    {
        var otro = await Data.CreateAdministradorAsync(activo: false, nombre: "Elena", apellidos: "Rojas", cedula: "CED-ELENA");
        var admin = await Auth.AsAdministradorAsync();

        var detalle = await (await admin.Client.GetPathAsync($"/api/v1/administradores/{otro.Id}")).ReadAsAsync<AdministradorResponse>();

        Assert.Equal(otro.Id, detalle.Id);
        Assert.Equal(otro.UsuarioId, detalle.UsuarioId);
        Assert.Equal(("CED-ELENA", "Elena", "Rojas"), (detalle.Cedula, detalle.Nombre, detalle.Apellidos));
        Assert.Equal(otro.Usuario.Correo, detalle.Correo);
        Assert.False(detalle.Activo);
    }

    [Fact(DisplayName = "Un administrador inexistente responde 404")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.NotFound)]
    public async Task Get_Unknown_Returns404()
    {
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.GetPathAsync("/api/v1/administradores/999999");

        await ProblemDetailsAssertions.AssertProblemAsync(response, HttpStatusCode.NotFound);
    }
}
