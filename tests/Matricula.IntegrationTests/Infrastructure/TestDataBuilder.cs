using Matricula.Application.Abstractions;
using Matricula.Domain.Entities;
using Matricula.Domain.Enums;
using Matricula.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Matricula.IntegrationTests.Infrastructure;

/// <summary>
/// Prepara los datos de una prueba directamente en la BD, con las entidades del dominio y <c>SaveChangesAsync</c>: así
/// cumplen las mismas reglas que los datos reales y la auditoría los registra con autor Sistema. Los valores únicos
/// (cédula, correo, código, NRC, nombre de periodo) salen de un contador, para que una prueba pueda crear varios.
/// Cada método devuelve la entidad guardada, con su id.
/// </summary>
public sealed class TestDataBuilder(MatriculaApiFactory factory)
{
    /// <summary>Contraseña definitiva de todas las cuentas de prueba (cumple RN-26).</summary>
    public const string Password = "Prueba2026";

    /// <summary>Contraseña temporal de las cuentas creadas con <see cref="CreateUsuarioWithTemporaryPasswordAsync"/>.</summary>
    public const string TemporaryPassword = "Temporal2026";

    private static int _sequence;
    private static readonly SemaphoreSlim HashLock = new(1, 1);
    private static string? _passwordHash;
    private static string? _temporaryPasswordHash;

    /// <summary>Hoy en la zona del instituto (<c>ILocalClock</c>), según el reloj de la API.</summary>
    public DateOnly Today => factory.Services.GetRequiredService<ILocalClock>().Today();

    public async Task<Administrador> CreateAdministradorAsync(
        bool activo = true,
        string? correo = null,
        string? nombre = null,
        string apellidos = "Prueba",
        string? cedula = null,
        ProteccionCuenta proteccion = ProteccionCuenta.Ninguna)
    {
        var n = Next();
        var usuario = await NewUsuarioAsync(correo ?? $"admin{n}@pruebas.local", Rol.Administrador, activo, proteccion);
        var administrador = new Administrador(usuario, cedula ?? $"A{n}", nombre ?? $"Admin{n}", apellidos, "88880000");
        await SaveAsync(db => db.Administradores.Add(administrador));
        return administrador;
    }

    public async Task<Profesor> CreateProfesorAsync(
        bool activo = true,
        string? correo = null,
        string? especialidad = "Programación",
        string? nombre = null,
        string apellidos = "Prueba",
        string? cedula = null,
        ProteccionCuenta proteccion = ProteccionCuenta.Ninguna)
    {
        var n = Next();
        var usuario = await NewUsuarioAsync(correo ?? $"profesor{n}@pruebas.local", Rol.Profesor, activo, proteccion);
        var profesor = new Profesor(usuario, cedula ?? $"P{n}", nombre ?? $"Profesor{n}", apellidos, "88880000", especialidad, null);
        await SaveAsync(db => db.Profesores.Add(profesor));
        return profesor;
    }

    public async Task<Estudiante> CreateEstudianteAsync(
        bool activo = true,
        string? correo = null,
        string? nombre = null,
        string apellidos = "Prueba",
        string? cedula = null,
        ProteccionCuenta proteccion = ProteccionCuenta.Ninguna)
    {
        var n = Next();
        var usuario = await NewUsuarioAsync(correo ?? $"estudiante{n}@pruebas.local", Rol.Estudiante, activo, proteccion);
        var estudiante = new Estudiante(usuario, cedula ?? $"E{n}", nombre ?? $"Estudiante{n}", apellidos, "88880000", null, null, Today);
        await SaveAsync(db => db.Estudiantes.Add(estudiante));
        return estudiante;
    }

    /// <summary>
    /// Una persona del rol indicado cuya cuenta solo tiene una contraseña temporal vigente (<see cref="TemporaryPassword"/>),
    /// como una cuenta recién creada por un administrador (RN-22). Devuelve la cuenta.
    /// </summary>
    public async Task<Usuario> CreateUsuarioWithTemporaryPasswordAsync(Rol rol, MotivoTemporal motivo = MotivoTemporal.CuentaNueva)
    {
        var n = Next();
        var usuario = new Usuario($"temporal{n}@pruebas.local", rol, OrigenRegistro.Administrador);
        usuario.SetTemporaryPassword(await TemporaryPasswordHashAsync(), motivo, factory.Clock.GetUtcNow());
        await SaveAsync(db =>
        {
            switch (rol)
            {
                case Rol.Administrador:
                    db.Administradores.Add(new Administrador(usuario, $"A{n}", $"Admin{n}", "Prueba", "88880000"));
                    break;
                case Rol.Profesor:
                    db.Profesores.Add(new Profesor(usuario, $"P{n}", $"Profesor{n}", "Prueba", "88880000", null, null));
                    break;
                default:
                    db.Estudiantes.Add(new Estudiante(usuario, $"E{n}", $"Estudiante{n}", "Prueba", "88880000", null, null, Today));
                    break;
            }
        });
        return usuario;
    }

    public async Task<Curso> CreateCursoAsync(
        bool activo = true, NivelCurso nivel = NivelCurso.Basico, string? nombre = null, string? codigo = null)
    {
        var n = Next();
        var curso = new Curso(codigo ?? $"CUR{n}", nombre ?? $"Curso {n}", null, 40, 50000m, nivel);
        if (!activo)
        {
            curso.Deactivate();
        }

        await SaveAsync(db => db.Cursos.Add(curso));
        return curso;
    }

    public async Task<Aula> CreateAulaAsync(
        int capacidad = 30, bool activo = true, string? codigo = null, string? ubicacion = "Edificio de pruebas")
    {
        var n = Next();
        var aula = new Aula(codigo ?? $"AULA{n}", ubicacion, capacidad);
        if (!activo)
        {
            aula.Deactivate();
        }

        await SaveAsync(db => db.Aulas.Add(aula));
        return aula;
    }

    /// <summary>
    /// Un periodo con fechas relativas a hoy. Por defecto es el vigente con la matrícula abierta: matrícula de hace 10
    /// días a dentro de 10, clases desde dentro de 11 días hasta dentro de 90, retiro hasta dentro de 30. Cada fecha
    /// se puede cambiar con su desplazamiento en días, por ejemplo <c>limiteRetiro: -1</c> para que ya haya pasado.
    /// </summary>
    public async Task<Periodo> CreatePeriodoAsync(
        int inicioMatricula = -10,
        int finMatricula = 10,
        int inicioClases = 11,
        int finClases = 90,
        int limiteRetiro = 30,
        string? nombre = null)
    {
        var hoy = Today;
        var periodo = new Periodo(
            nombre ?? $"Periodo {Next()}",
            hoy.AddDays(inicioClases),
            hoy.AddDays(finClases),
            hoy.AddDays(inicioMatricula),
            hoy.AddDays(finMatricula),
            hoy.AddDays(limiteRetiro));
        await SaveAsync(db => db.Periodos.Add(periodo));
        return periodo;
    }

    /// <summary>
    /// Un grupo con sus referencias; las que no se indican se crean nuevas (curso, profesor, el periodo vigente y, si
    /// la modalidad lo pide, un aula con capacidad para el cupo). Si no se indican horarios, recibe un bloque el lunes
    /// de 08:00 a 10:00. Llega a <paramref name="estado"/> recorriendo el flujo de RF-47 con <c>ChangeEstado</c>.
    /// </summary>
    public async Task<Grupo> CreateGrupoAsync(
        EstadoGrupo estado = EstadoGrupo.Planificado,
        int cupo = 20,
        Modalidad modalidad = Modalidad.Presencial,
        int? cursoId = null,
        int? profesorId = null,
        int? periodoId = null,
        int? aulaId = null,
        IReadOnlyList<HorarioData>? horarios = null)
    {
        cursoId ??= (await CreateCursoAsync()).Id;
        profesorId ??= (await CreateProfesorAsync()).Id;
        periodoId ??= (await CreatePeriodoAsync()).Id;
        if (aulaId is null && Grupo.RequiresAula(modalidad))
        {
            aulaId = (await CreateAulaAsync(capacidad: Math.Max(cupo, 30))).Id;
        }

        var grupo = new Grupo($"NRC{Next()}", cursoId.Value, profesorId.Value, periodoId.Value, aulaId, cupo, modalidad);
        foreach (var bloque in horarios ?? [HorarioData.LunesTemprano])
        {
            grupo.AddHorario(bloque.Dia, bloque.Inicio, bloque.Fin);
        }

        foreach (var paso in PathTo(estado))
        {
            grupo.ChangeEstado(paso);
        }

        await SaveAsync(db => db.Grupos.Add(grupo));
        return grupo;
    }

    public Task<Grupo> CreateGrupoAbiertoAsync(int cupo = 20, int? periodoId = null, int? cursoId = null, IReadOnlyList<HorarioData>? horarios = null) =>
        CreateGrupoAsync(EstadoGrupo.Abierto, cupo, periodoId: periodoId, cursoId: cursoId, horarios: horarios);

    /// <summary>
    /// Una matrícula activa, ocupando un cupo del grupo como lo hace la matrícula real (<c>Grupo.TakeCupo</c>), en
    /// el mismo guardado. No valida las reglas de RF-51: sirve para preparar el estado previo de una prueba.
    /// </summary>
    public Task<Matricula.Domain.Entities.Matricula> CreateMatriculaAsync(Estudiante estudiante, Grupo grupo)
    {
        ArgumentNullException.ThrowIfNull(estudiante);
        return CreateMatriculaAsync(estudiante.Id, grupo);
    }

    /// <summary>Igual que la anterior, con el id del estudiante (por ejemplo, <c>TestAccount.PersonaId</c>).</summary>
    public async Task<Matricula.Domain.Entities.Matricula> CreateMatriculaAsync(int estudianteId, Grupo grupo)
    {
        ArgumentNullException.ThrowIfNull(grupo);

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var grupoRastreado = await db.Grupos.SingleAsync(g => g.Id == grupo.Id);
        grupoRastreado.TakeCupo();
        var matricula = new Matricula.Domain.Entities.Matricula(estudianteId, grupo.Id, Today);
        db.Matriculas.Add(matricula);
        await db.SaveChangesAsync();
        return matricula;
    }

    /// <summary>Reemplaza el hash de la contraseña de una cuenta, por ejemplo por uno con parámetros antiguos.</summary>
    public async Task SetPasswordHashAsync(int usuarioId, string hash)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        (await db.Usuarios.SingleAsync(u => u.Id == usuarioId)).RehashPassword(hash);
        await db.SaveChangesAsync();
    }

    /// <summary>
    /// Un registro de error con la fecha indicada, para los listados de <c>/errores</c>. Los errores reales los registra
    /// <c>IErrorRecorder</c>; aquí solo se prepara el estado previo de una prueba.
    /// </summary>
    public async Task<RegistroError> CreateRegistroErrorAsync(
        DateTimeOffset fecha,
        OrigenError origen = OrigenError.Peticion,
        string mensaje = "Fallo de prueba",
        string? ruta = "/api/v1/pruebas",
        string? traceId = null)
    {
        var error = new RegistroError(
            fecha,
            origen,
            $"Error de prueba {Next()}",
            new InvalidOperationException(mensaje),
            ruta is null ? null : "GET",
            ruta,
            usuarioId: null,
            usuarioRol: null,
            traceId ?? Guid.NewGuid().ToString("N"));
        await SaveAsync(db => db.Set<RegistroError>().Add(error));
        return error;
    }

    /// <summary>
    /// Retira una matrícula hoy, liberando su cupo, como lo hace el retiro real (<c>Matricula.Withdraw</c> y
    /// <c>Grupo.ReleaseCupo</c>). Sin validar RN-10: prepara el estado previo de una prueba.
    /// </summary>
    public async Task WithdrawMatriculaAsync(Matricula.Domain.Entities.Matricula matricula, MotivoRetiro motivo = MotivoRetiro.RetiroVoluntario)
    {
        ArgumentNullException.ThrowIfNull(matricula);

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var rastreada = await db.Matriculas.SingleAsync(m => m.Id == matricula.Id);
        rastreada.Withdraw(Today, motivo);
        (await db.Grupos.SingleAsync(g => g.Id == matricula.GrupoId)).ReleaseCupo();
        await db.SaveChangesAsync();
    }

    private static int Next() => Interlocked.Increment(ref _sequence);

    private static IEnumerable<EstadoGrupo> PathTo(EstadoGrupo estado)
    {
        if (estado == EstadoGrupo.Cancelado)
        {
            yield return EstadoGrupo.Cancelado;
            yield break;
        }

        EstadoGrupo[] flujo = [EstadoGrupo.Abierto, EstadoGrupo.Cerrado, EstadoGrupo.EnCurso, EstadoGrupo.Finalizado];
        foreach (var paso in flujo.TakeWhile(p => p <= estado))
        {
            yield return paso;
        }
    }

    private async Task<Usuario> NewUsuarioAsync(string correo, Rol rol, bool activo, ProteccionCuenta proteccion)
    {
        var usuario = new Usuario(correo, rol, OrigenRegistro.Administrador);
        usuario.SetPassword(await PasswordHashAsync(), factory.Clock.GetUtcNow());
        usuario.Protect(proteccion);
        if (!activo)
        {
            usuario.Deactivate();
        }

        return usuario;
    }

    private async Task SaveAsync(Action<AppDbContext> add)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        add(db);
        await db.SaveChangesAsync();
    }

    // PasswordHasher es lento a propósito: el hash se calcula una vez por corrida y lo comparten todas las cuentas.
    private Task<string> PasswordHashAsync() => CachedHashAsync(() => _passwordHash, h => _passwordHash = h, Password);

    private Task<string> TemporaryPasswordHashAsync() =>
        CachedHashAsync(() => _temporaryPasswordHash, h => _temporaryPasswordHash = h, TemporaryPassword);

    private async Task<string> CachedHashAsync(Func<string?> get, Action<string> set, string contrasena)
    {
        if (get() is { } listo)
        {
            return listo;
        }

        await HashLock.WaitAsync();
        try
        {
            if (get() is null)
            {
                set(factory.Services.GetRequiredService<IPasswordHashService>().Hash(contrasena));
            }

            return get()!;
        }
        finally
        {
            HashLock.Release();
        }
    }
}

/// <summary>Un bloque de horario para <see cref="TestDataBuilder.CreateGrupoAsync"/>.</summary>
public sealed record HorarioData(DiaSemana Dia, TimeOnly Inicio, TimeOnly Fin)
{
    public static HorarioData LunesTemprano { get; } = new(DiaSemana.Lunes, new TimeOnly(8, 0), new TimeOnly(10, 0));
}
