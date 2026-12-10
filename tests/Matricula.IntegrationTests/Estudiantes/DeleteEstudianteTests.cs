using System.Net;

using Matricula.Application.Estudiantes;
using Matricula.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Matricula.IntegrationTests.Estudiantes;

/// <summary>
/// <c>DELETE /api/v1/estudiantes/{id}</c>: elimina a un estudiante que nunca tuvo matrículas, con su cuenta (RF-19).
/// Puede llamarlo: Administrador. Reglas: RN-34, RN-35. Spec: <c>specs/SPEC-03-estudiantes.md</c>. Matriz: sección B, fila 27.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class DeleteEstudianteTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "DELETE /api/v1/estudiantes/{id}";

    private static string Path(int id) => $"/api/v1/estudiantes/{id}";

    [Fact(DisplayName = "Borra al estudiante, su cuenta y sus refresh tokens, y el correo se puede volver a registrar (RN-35)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    [Trait(TestTraits.Rule, "RF-19")]
    [Trait(TestTraits.Rule, "RN-35")]
    public async Task Delete_WithoutMatriculas_RemovesAccountAndSessions()
    {
        // El estudiante inició sesión, así que tiene un refresh token guardado.
        var estudiante = await Auth.AsEstudianteAsync();
        var admin = await Auth.AsAdministradorAsync();

        await (await admin.Client.DeletePathAsync(Path(estudiante.PersonaId))).ShouldBeAsync(HttpStatusCode.NoContent);

        Assert.False(await Db.QueryAsync(db => db.Estudiantes.AnyAsync(e => e.Id == estudiante.PersonaId)));
        Assert.False(await Db.QueryAsync(db => db.Usuarios.AnyAsync(u => u.Id == estudiante.UsuarioId)));
        Assert.False(await Db.QueryAsync(db => db.RefreshTokens.AnyAsync(t => t.UsuarioId == estudiante.UsuarioId)));
        // Su token ya no sirve y su correo queda libre para un registro nuevo.
        await ProblemDetailsAssertions.AssertProblemAsync(await estudiante.Client.GetPathAsync("/api/v1/me"), HttpStatusCode.Unauthorized);
        var registro = await Auth.Anonymous().PostJsonAsync("/api/v1/estudiantes/registro",
            new SignUpRequest("9-9999-9999", "Otra", "Persona", "88889999", estudiante.Correo, null, null, "MiClave2026", "MiClave2026"));
        await registro.ShouldBeAsync(HttpStatusCode.Created);
    }

    [Theory(DisplayName = "Un estudiante que tuvo matrículas, aunque estén retiradas, no se elimina (RN-34)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-34")]
    [InlineData(false)]   // matrícula activa
    [InlineData(true)]    // matrícula retirada: el historial también cuenta
    public async Task Delete_WithMatriculas_Returns409(bool retirada)
    {
        var estudiante = await Data.CreateEstudianteAsync();
        var matricula = await Data.CreateMatriculaAsync(estudiante, await Data.CreateGrupoAbiertoAsync());
        if (retirada)
        {
            await Data.WithdrawMatriculaAsync(matricula);
        }

        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.DeletePathAsync(Path(estudiante.Id));

        await ProblemDetailsAssertions.AssertCodeAsync(response, HttpStatusCode.Conflict, "RN-34");
        Assert.True(await Db.QueryAsync(db => db.Estudiantes.AnyAsync(e => e.Id == estudiante.Id)));
    }

    [Fact(DisplayName = "Un estudiante inexistente responde 404")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.NotFound)]
    public async Task Delete_Unknown_Returns404()
    {
        var admin = await Auth.AsAdministradorAsync();

        await ProblemDetailsAssertions.AssertProblemAsync(await admin.Client.DeletePathAsync(Path(999999)), HttpStatusCode.NotFound);
    }
}
