using System.Net;

using Matricula.Application.Profesores;
using Matricula.Domain.Enums;
using Matricula.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Matricula.IntegrationTests.Profesores;

/// <summary>
/// <c>DELETE /api/v1/profesores/{id}</c>: elimina a un profesor que nunca tuvo grupos, con su cuenta (RF-23).
/// Puede llamarlo: Administrador. Reglas: RN-34, RN-35. Spec: <c>specs/SPEC-04-profesores.md</c>. Matriz: sección B, fila 36.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class DeleteProfesorTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "DELETE /api/v1/profesores/{id}";

    private static string Path(int id) => $"/api/v1/profesores/{id}";

    [Fact(DisplayName = "Borra al profesor, su cuenta y sus refresh tokens, y el correo se puede volver a usar (RN-35)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    [Trait(TestTraits.Rule, "RN-35")]
    public async Task Delete_WithoutGrupos_RemovesAccountAndSessions()
    {
        var profesor = await Auth.AsProfesorAsync();
        var admin = await Auth.AsAdministradorAsync();

        await (await admin.Client.DeletePathAsync(Path(profesor.PersonaId))).ShouldBeAsync(HttpStatusCode.NoContent);

        Assert.False(await Db.QueryAsync(db => db.Profesores.AnyAsync(p => p.Id == profesor.PersonaId)));
        Assert.False(await Db.QueryAsync(db => db.Usuarios.AnyAsync(u => u.Id == profesor.UsuarioId)));
        Assert.False(await Db.QueryAsync(db => db.RefreshTokens.AnyAsync(t => t.UsuarioId == profesor.UsuarioId)));
        await ProblemDetailsAssertions.AssertProblemAsync(await profesor.Client.GetPathAsync("/api/v1/me"), HttpStatusCode.Unauthorized);
        // El mismo correo y la misma cédula sirven para registrar otro profesor.
        await (await admin.Client.PostJsonAsync("/api/v1/profesores",
                new CreateProfesorRequest("CED-NUEVO", "Otro", "Profesor", "88889999", profesor.Correo, null, null)))
            .ShouldBeAsync(HttpStatusCode.Created);
    }

    [Theory(DisplayName = "Un profesor que tuvo grupos, aunque estén cancelados, no se elimina (RN-34)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-34")]
    [InlineData(EstadoGrupo.Planificado)]
    [InlineData(EstadoGrupo.Cancelado)]   // el historial también cuenta
    public async Task Delete_WithGrupos_Returns409(EstadoGrupo estado)
    {
        var profesor = await Data.CreateProfesorAsync();
        await Data.CreateGrupoAsync(estado, profesorId: profesor.Id);
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.DeletePathAsync(Path(profesor.Id));

        await ProblemDetailsAssertions.AssertCodeAsync(response, HttpStatusCode.Conflict, "RN-34");
    }

    [Fact(DisplayName = "Un profesor inexistente responde 404")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.NotFound)]
    public async Task Delete_Unknown_Returns404()
    {
        var admin = await Auth.AsAdministradorAsync();

        await ProblemDetailsAssertions.AssertProblemAsync(await admin.Client.DeletePathAsync(Path(999999)), HttpStatusCode.NotFound);
    }
}
