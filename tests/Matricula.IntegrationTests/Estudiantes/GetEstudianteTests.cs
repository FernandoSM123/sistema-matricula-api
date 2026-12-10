using System.Net;

using Matricula.Application.Estudiantes;
using Matricula.IntegrationTests.Infrastructure;

namespace Matricula.IntegrationTests.Estudiantes;

/// <summary>
/// <c>GET /api/v1/estudiantes/{id}</c>: detalle de un estudiante, con el estado de su cuenta (RF-16, RN-38).
/// Puede llamarlo: Administrador. Spec: <c>specs/SPEC-03-estudiantes.md</c>. Matriz: sección B, fila 29.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class GetEstudianteTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "GET /api/v1/estudiantes/{id}";

    [Theory(DisplayName = "Devuelve los datos y el estado derivado de la cuenta (RN-38)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    [Trait(TestTraits.Rule, "RN-38")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Get_Existing_ReturnsDetailWithEstado(bool activo)
    {
        var estudiante = await Data.CreateEstudianteAsync(activo: activo, nombre: "Elena", apellidos: "Rojas", cedula: "CED-ELENA");
        var admin = await Auth.AsAdministradorAsync();

        var detalle = await (await admin.Client.GetPathAsync($"/api/v1/estudiantes/{estudiante.Id}")).ReadAsAsync<EstudianteResponse>();

        Assert.Equal((estudiante.Id, estudiante.UsuarioId), (detalle.Id, detalle.UsuarioId));
        Assert.Equal(("CED-ELENA", "Elena", "Rojas"), (detalle.Cedula, detalle.Nombre, detalle.Apellidos));
        Assert.Equal(estudiante.Usuario.Correo, detalle.Correo);
        Assert.Equal(activo, detalle.Activo);
    }

    [Fact(DisplayName = "Un estudiante inexistente responde 404")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.NotFound)]
    public async Task Get_Unknown_Returns404()
    {
        var admin = await Auth.AsAdministradorAsync();

        await ProblemDetailsAssertions.AssertProblemAsync(await admin.Client.GetPathAsync("/api/v1/estudiantes/999999"), HttpStatusCode.NotFound);
    }
}
