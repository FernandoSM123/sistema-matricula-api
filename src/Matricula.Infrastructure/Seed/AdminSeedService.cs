using Matricula.Application.Abstractions;
using Matricula.Domain.Entities;
using Matricula.Domain.Enums;
using Matricula.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Matricula.Infrastructure.Seed;

/// <summary>
/// Crea el primer administrador al arrancar si no existe ninguno: es el propietario (RN-53), con la contraseña
/// definitiva de <c>AdminSeed:Password</c>, que solo se usa al crearlo (decisión 4 de SPEC-15). En una BD de antes de
/// la protección de cuentas, marca como propietario al administrador inicial.
/// </summary>
public partial class AdminSeedService(
    AppDbContext db,
    IOptions<AdminSeedOptions> options,
    IPasswordHashService hasher,
    TimeProvider timeProvider,
    ILogger<AdminSeedService> logger)
{
    private readonly AdminSeedOptions _options = options.Value;

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        bool hayAdministradores;
        try
        {
            hayAdministradores = await db.Usuarios.AnyAsync(u => u.Rol == Rol.Administrador, cancellationToken);
        }
        catch (PostgresException e) when (e.SqlState == PostgresErrorCodes.UndefinedTable)
        {
            throw new InvalidOperationException(
                "La base de datos no tiene las tablas del sistema. Aplique las migraciones con " +
                "'dotnet ef database update --project src/Matricula.Infrastructure --startup-project src/Matricula.Api'.", e);
        }

        if (!hayAdministradores)
        {
            await CreatePropietarioAsync(cancellationToken);
            return;
        }

        await MarkExistingPropietarioAsync(cancellationToken);
    }

    private async Task CreatePropietarioAsync(CancellationToken cancellationToken)
    {
        var password = RequirePassword(
            "No existe ningún administrador y falta la contraseña del administrador inicial.");

        var correo = Usuario.NormalizeCorreo(_options.Correo);
        var usuario = new Usuario(correo, Rol.Administrador, OrigenRegistro.Administrador);
        usuario.SetPassword(hasher.Hash(password), timeProvider.GetUtcNow());
        usuario.Protect(ProteccionCuenta.Propietario);

        db.Administradores.Add(new Administrador(usuario, _options.Cedula, _options.Nombre, _options.Apellidos, _options.Telefono));
        await db.SaveChangesAsync(cancellationToken);

        LogPropietarioCreated(logger, correo);
    }

    // Una BD creada antes de la protección de cuentas: el administrador inicial es el único sin creador. Si aún no tenía
    // contraseña definitiva (solo la temporal de antes), recibe la de AdminSeed:Password, como hacía la renovación de la
    // temporal que esto reemplaza. Si ya hay un propietario, no hace nada.
    private async Task MarkExistingPropietarioAsync(CancellationToken cancellationToken)
    {
        if (await db.Usuarios.AnyAsync(u => u.Proteccion == ProteccionCuenta.Propietario, cancellationToken))
        {
            return;
        }

        var inicial = await db.Usuarios
            .Where(u => u.Rol == Rol.Administrador && u.CreadoPorId == null && u.Proteccion == ProteccionCuenta.Ninguna)
            .OrderBy(u => u.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (inicial is null)
        {
            LogNoPropietarioFound(logger);
            return;
        }

        inicial.Protect(ProteccionCuenta.Propietario);
        if (inicial.PasswordHash is null)
        {
            var password = RequirePassword(
                $"El administrador inicial {inicial.Correo} no tiene contraseña definitiva y falta la contraseña del administrador inicial.");
            inicial.SetPassword(hasher.Hash(password), timeProvider.GetUtcNow());
        }

        await db.SaveChangesAsync(cancellationToken);
        LogPropietarioMarked(logger, inicial.Correo);
    }

    private string RequirePassword(string motivo)
    {
        if (string.IsNullOrWhiteSpace(_options.Password))
        {
            throw new InvalidOperationException(
                motivo + " Defina 'AdminSeed:Password' en user-secrets o en la variable de entorno AdminSeed__Password.");
        }

        return _options.Password;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Administrador inicial (propietario) creado con el correo {Correo}")]
    private static partial void LogPropietarioCreated(ILogger logger, string correo);

    [LoggerMessage(Level = LogLevel.Information, Message = "Administrador inicial {Correo} marcado como propietario")]
    private static partial void LogPropietarioMarked(ILogger logger, string correo);

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "Hay administradores pero ninguno es el inicial sin protección; no se marcó ningún propietario")]
    private static partial void LogNoPropietarioFound(ILogger logger);
}
