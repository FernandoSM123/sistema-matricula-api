using System.Net;
using System.Text.Json;

using Matricula.Application.Auth;
using Matricula.Application.Cursos;
using Matricula.Application.Estudiantes;
using Matricula.Application.Grupos;
using Matricula.Domain.Entities;
using Matricula.Domain.Enums;
using Matricula.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Matricula.IntegrationTests.Auditoria;

/// <summary>
/// Captura automática de la auditoría en <c>AppDbContext.SaveChangesAsync</c> (RF-59, RN-42 a RN-46): qué se registra
/// al crear, modificar y eliminar, cómo se enmascaran los secretos, qué cambios técnicos no se registran y quién queda
/// como autor. No es un endpoint: se observa por la base de datos después de operaciones reales de la API.
/// Spec: <c>specs/SPEC-08-auditoria.md</c>. Matriz: sección C, "Captura de la auditoría".
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class AuditoriaCaptureTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "AppDbContext.SaveChangesAsync";

    private Task<List<RegistroAuditoria>> RegistrosAsync(string entidad, int entidadId) =>
        Db.QueryAsync(db => db.Set<RegistroAuditoria>().Where(r => r.Entidad == entidad && r.EntidadId == entidadId).OrderBy(r => r.Id).ToListAsync());

    [Fact(DisplayName = "Crear, modificar y eliminar dejan un registro cada uno: valores completos, solo lo que cambió y los valores eliminados (RN-42)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.SideEffect)]
    [Trait(TestTraits.Rule, "RN-42")]
    public async Task Capture_CreateUpdateDelete()
    {
        var admin = await Auth.AsAdministradorAsync();
        var curso = await (await admin.Client.PostJsonAsync("/api/v1/cursos", new CreateCursoRequest("AUD-1", "Auditoría", null, 20, 1000m, NivelCurso.Basico)))
            .ReadAsAsync<CursoResponse>(HttpStatusCode.Created);
        await (await admin.Client.PutJsonAsync($"/api/v1/cursos/{curso.Id}", new UpdateCursoRequest("AUD-1", "Auditoría II", null, 20, 1000m, NivelCurso.Basico)))
            .ShouldBeAsync(HttpStatusCode.OK);
        await (await admin.Client.DeletePathAsync($"/api/v1/cursos/{curso.Id}")).ShouldBeAsync(HttpStatusCode.NoContent);

        var registros = await RegistrosAsync(nameof(Curso), curso.Id);

        Assert.Equal([AccionAuditoria.Creacion, AccionAuditoria.Modificacion, AccionAuditoria.Eliminacion], registros.Select(r => r.Accion));
        Assert.All(registros, r => Assert.Equal((admin.UsuarioId, Rol.Administrador), (r.UsuarioId!.Value, r.UsuarioRol!.Value)));
        using var creacion = JsonDocument.Parse(registros[0].Cambios);
        Assert.Equal("AUD-1", creacion.RootElement.GetProperty("codigo").GetString());
        // RN-46: el id y las fechas técnicas no se repiten en los cambios.
        Assert.False(creacion.RootElement.TryGetProperty("id", out _));
        Assert.False(creacion.RootElement.TryGetProperty("fechaCreacion", out _));
        using var modificacion = JsonDocument.Parse(registros[1].Cambios);
        Assert.Equal(["nombre"], modificacion.RootElement.EnumerateObject().Select(p => p.Name));
        Assert.Equal(("Auditoría", "Auditoría II"),
            (modificacion.RootElement.GetProperty("nombre").GetProperty("antes").GetString(), modificacion.RootElement.GetProperty("nombre").GetProperty("despues").GetString()));
        using var eliminacion = JsonDocument.Parse(registros[2].Cambios);
        Assert.Equal("Auditoría II", eliminacion.RootElement.GetProperty("nombre").GetString());
    }

    [Fact(DisplayName = "Las contraseñas se registran como \"***\", nunca el hash (RN-44)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.SideEffect)]
    [Trait(TestTraits.Rule, "RN-44")]
    public async Task Capture_Secrets_AreMasked()
    {
        var cuenta = await Auth.AsEstudianteAsync();
        var hashAnterior = await Db.QueryAsync(db => db.Usuarios.Where(u => u.Id == cuenta.UsuarioId).Select(u => u.PasswordHash).SingleAsync());

        await (await cuenta.Client.PostJsonAsync("/api/v1/auth/cambiar-contrasena", new ChangePasswordRequest(TestDataBuilder.Password, "OtraClave2026", "OtraClave2026")))
            .ShouldBeAsync(HttpStatusCode.OK);

        var registro = (await RegistrosAsync(nameof(Usuario), cuenta.UsuarioId)).Last(r => r.Accion == AccionAuditoria.Modificacion);
        using var cambios = JsonDocument.Parse(registro.Cambios);
        var hash = cambios.RootElement.GetProperty("passwordHash");
        Assert.Equal(("***", "***"), (hash.GetProperty("antes").GetString(), hash.GetProperty("despues").GetString()));
        Assert.DoesNotContain(hashAnterior!, registro.Cambios, StringComparison.Ordinal);
        Assert.False(cambios.RootElement.TryGetProperty("securityStamp", out _));
    }

    [Fact(DisplayName = "Iniciar sesión solo cambia datos técnicos de la cuenta y no deja registro (RN-46)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.SideEffect)]
    [Trait(TestTraits.Rule, "RN-46")]
    public async Task Capture_TechnicalChangesOnly_NoRecord()
    {
        var estudiante = await Data.CreateEstudianteAsync();
        var antes = (await RegistrosAsync(nameof(Usuario), estudiante.UsuarioId)).Count;

        await (await Auth.Anonymous().PostJsonAsync("/api/v1/auth/login", new LoginRequest(estudiante.Usuario.Correo, TestDataBuilder.Password)))
            .ShouldBeAsync(HttpStatusCode.OK);

        Assert.NotNull(await Db.QueryAsync(db => db.Usuarios.Where(u => u.Id == estudiante.UsuarioId).Select(u => u.UltimoIngreso).SingleAsync()));
        Assert.Equal(antes, (await RegistrosAsync(nameof(Usuario), estudiante.UsuarioId)).Count);
    }

    [Fact(DisplayName = "Sin sesión, el autor es el Sistema (RN-45)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.SideEffect)]
    [Trait(TestTraits.Rule, "RN-45")]
    public async Task Capture_Anonymous_AuthorIsSistema()
    {
        await (await Auth.Anonymous().PostJsonAsync("/api/v1/estudiantes/registro",
                new SignUpRequest("CED-AUD", "Ana", "Auditada", "8888-0000", "auditada@pruebas.local", null, null, "MiClave2026", "MiClave2026")))
            .ShouldBeAsync(HttpStatusCode.Created);

        var estudianteId = await Db.QueryAsync(db => db.Estudiantes.Where(e => e.Cedula == "CED-AUD").Select(e => e.Id).SingleAsync());
        var registro = Assert.Single(await RegistrosAsync(nameof(Estudiante), estudianteId));
        Assert.Equal(((int?)null, (string?)null, (Rol?)null), (registro.UsuarioId, registro.UsuarioCorreo, registro.UsuarioRol));
    }

    [Fact(DisplayName = "Una operación rechazada después de modificar la entidad en memoria no deja registro (RN-42)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.SideEffect)]
    [Trait(TestTraits.Rule, "RN-42")]
    public async Task Capture_RejectedOperation_NoRecord()
    {
        // El servicio aplica el cambio al grupo y luego rechaza el choque del profesor (RN-07): no se guarda nada.
        var periodo = await Data.CreatePeriodoAsync();
        var grupo = await Data.CreateGrupoAsync(periodoId: periodo.Id);
        var otro = await Data.CreateGrupoAsync(periodoId: periodo.Id);
        var admin = await Auth.AsAdministradorAsync();
        var total = await Db.QueryAsync(db => db.Set<RegistroAuditoria>().CountAsync());

        await ProblemDetailsAssertions.AssertCodeAsync(
            await admin.Client.PutJsonAsync($"/api/v1/grupos/{grupo.Id}",
                new UpdateGrupoRequest(grupo.Nrc, grupo.CursoId, otro.ProfesorId, grupo.PeriodoId, grupo.AulaId, 15, grupo.Modalidad)),
            HttpStatusCode.Conflict, "RN-07");

        Assert.Equal(total, await Db.QueryAsync(db => db.Set<RegistroAuditoria>().CountAsync()));
        Assert.Equal(20, await Db.QueryAsync(db => db.Grupos.Where(g => g.Id == grupo.Id).Select(g => g.Cupo).SingleAsync()));
    }
}
