using System.Net;

using Matricula.Application.Auth;
using Matricula.Domain.Enums;
using Matricula.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Matricula.IntegrationTests.Usuarios;

/// <summary>
/// <c>POST /api/v1/usuarios/{id}/desactivar</c>: la cuenta deja de poder ingresar y sus sesiones terminan (RF-14).
/// Puede llamarlo: Administrador. Reglas: RN-29, RN-30, RN-36, RN-37, RN-38, RN-52.
/// Spec: <c>specs/SPEC-02-acceso.md</c>. Matriz: sección B, fila 8.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class DeactivateUsuarioTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "POST /api/v1/usuarios/{id}/desactivar";

    private static string Path(int usuarioId) => $"/api/v1/usuarios/{usuarioId}/desactivar";

    [Fact(DisplayName = "Desactiva la cuenta, termina sus sesiones y repetirlo responde igual (RN-38, RN-52)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    [Trait(TestTraits.Rule, "RF-14")]
    [Trait(TestTraits.Rule, "RN-38")]
    [Trait(TestTraits.Rule, "RN-52")]
    public async Task Deactivate_ActiveAccount_EndsSessionsAndIsIdempotent()
    {
        var estudiante = await Auth.AsEstudianteAsync();
        var admin = await Auth.AsAdministradorAsync();

        await (await admin.Client.PostJsonAsync(Path(estudiante.UsuarioId), null)).ShouldBeAsync(HttpStatusCode.NoContent);
        await (await admin.Client.PostJsonAsync(Path(estudiante.UsuarioId), null)).ShouldBeAsync(HttpStatusCode.NoContent);

        // La persona queda inactiva, su token y su refresh token dejan de servir y no puede volver a ingresar.
        Assert.False(await Db.QueryAsync(db => db.Usuarios.Where(u => u.Id == estudiante.UsuarioId).Select(u => u.Activo).SingleAsync()));
        await ProblemDetailsAssertions.AssertProblemAsync(await estudiante.Client.GetPathAsync("/api/v1/me"), HttpStatusCode.Unauthorized);
        var anonimo = Auth.Anonymous();
        await ProblemDetailsAssertions.AssertCodeAsync(
            await anonimo.PostJsonAsync("/api/v1/auth/refresh", new RefreshTokenRequest(estudiante.Token.RefreshToken!)),
            HttpStatusCode.Unauthorized, "RF-60");
        await ProblemDetailsAssertions.AssertCodeAsync(
            await anonimo.PostJsonAsync("/api/v1/auth/login", new LoginRequest(estudiante.Correo, TestDataBuilder.Password)),
            HttpStatusCode.Forbidden, "RN-29");
    }

    [Fact(DisplayName = "No se puede desactivar al último administrador activo (RN-30)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-30")]
    public async Task Deactivate_LastActiveAdministrador_Returns409()
    {
        // Hay otro administrador, pero inactivo: el de la sesión es el único activo e intenta desactivarse.
        await Data.CreateAdministradorAsync(activo: false);
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.PostJsonAsync(Path(admin.UsuarioId), null);

        await ProblemDetailsAssertions.AssertCodeAsync(response, HttpStatusCode.Conflict, "RN-30");
    }

    [Fact(DisplayName = "Con otro administrador activo sí se puede desactivar a un administrador (RN-30)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-30")]
    public async Task Deactivate_AdministradorWithAnotherActive_Returns204()
    {
        var otro = await Data.CreateAdministradorAsync();
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.PostJsonAsync(Path(otro.UsuarioId), null);

        await response.ShouldBeAsync(HttpStatusCode.NoContent);
    }

    [Fact(DisplayName = "No se puede desactivar a un profesor con grupos activos (RN-37)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-37")]
    public async Task Deactivate_ProfesorWithActiveGrupo_Returns409()
    {
        // Un grupo Abierto todavía necesita a su profesor.
        var profesor = await Data.CreateProfesorAsync();
        await Data.CreateGrupoAsync(EstadoGrupo.Abierto, profesorId: profesor.Id);
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.PostJsonAsync(Path(profesor.UsuarioId), null);

        await ProblemDetailsAssertions.AssertCodeAsync(response, HttpStatusCode.Conflict, "RN-37");
    }

    [Fact(DisplayName = "Un profesor cuyos grupos ya finalizaron sí se puede desactivar (RN-37)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-37")]
    public async Task Deactivate_ProfesorWithFinishedGrupos_Returns204()
    {
        var profesor = await Data.CreateProfesorAsync();
        await Data.CreateGrupoAsync(EstadoGrupo.Finalizado, profesorId: profesor.Id);
        await Data.CreateGrupoAsync(EstadoGrupo.Cancelado, profesorId: profesor.Id);
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.PostJsonAsync(Path(profesor.UsuarioId), null);

        await response.ShouldBeAsync(HttpStatusCode.NoContent);
    }

    [Fact(DisplayName = "No se puede desactivar a un estudiante con matrículas activas en un periodo en curso (RN-36)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-36")]
    public async Task Deactivate_EstudianteWithCurrentMatricula_Returns409()
    {
        // El periodo por defecto está en curso: hoy está entre el inicio de la matrícula y el fin de las clases.
        var estudiante = await Data.CreateEstudianteAsync();
        await Data.CreateMatriculaAsync(estudiante, await Data.CreateGrupoAbiertoAsync());
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.PostJsonAsync(Path(estudiante.UsuarioId), null);

        await ProblemDetailsAssertions.AssertCodeAsync(response, HttpStatusCode.Conflict, "RN-36");
    }

    [Fact(DisplayName = "Un estudiante con matrículas solo en periodos terminados sí se puede desactivar (RN-36)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-36")]
    public async Task Deactivate_EstudianteWithPastMatricula_Returns204()
    {
        // Un periodo cuyas clases terminaron hace 10 días.
        var pasado = await Data.CreatePeriodoAsync(inicioMatricula: -100, finMatricula: -90, inicioClases: -89, finClases: -10, limiteRetiro: -50);
        var estudiante = await Data.CreateEstudianteAsync();
        await Data.CreateMatriculaAsync(estudiante, await Data.CreateGrupoAbiertoAsync(periodoId: pasado.Id));
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.PostJsonAsync(Path(estudiante.UsuarioId), null);

        await response.ShouldBeAsync(HttpStatusCode.NoContent);
    }

    [Fact(DisplayName = "Una cuenta inexistente responde 404")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.NotFound)]
    public async Task Deactivate_UnknownAccount_Returns404()
    {
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.PostJsonAsync(Path(999999), null);

        await ProblemDetailsAssertions.AssertProblemAsync(response, HttpStatusCode.NotFound);
    }
}
