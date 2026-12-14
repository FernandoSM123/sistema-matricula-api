using Matricula.Application.Abstractions;
using Matricula.Domain.Entities;
using Matricula.Domain.Enums;
using Matricula.Domain.Rules;
using Matricula.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Matricula.Infrastructure.Seed;

/// <summary>
/// Cuentas de demostración (RF-62): con <c>Demo:Enabled</c>, crea al arrancar una cuenta por rol con su persona, la
/// contraseña definitiva de <c>Demo:Password</c> y la protección <c>Demo</c> (RN-53). Es idempotente: si la cuenta ya
/// existe, solo vuelve a aplicar la contraseña cuando cambió en la configuración. Va después de los datos de prueba,
/// que solo se siembran sin estudiantes ni profesores.
/// </summary>
public partial class DemoSeedService(
    AppDbContext db,
    IOptions<DemoOptions> options,
    IPasswordHashService hasher,
    ILocalClock localClock,
    TimeProvider timeProvider,
    ILogger<DemoSeedService> logger)
{
    private readonly DemoOptions _options = options.Value;

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        if (!_options.Enabled)
        {
            return;
        }

        var password = _options.Password;
        if (!PasswordPolicy.IsValid(password))
        {
            throw new InvalidOperationException(
                "'Demo:Enabled' está activo pero falta 'Demo:Password' o no cumple la política de contraseñas (" +
                PasswordPolicy.Message + "). Defínala en user-secrets o en la variable de entorno Demo__Password.");
        }

        // El propietario figura como creador de las cuentas de demostración; sin él, quedan sin creador.
        var propietarioId = await db.Usuarios
            .Where(u => u.Proteccion == ProteccionCuenta.Propietario)
            .Select(u => (int?)u.Id)
            .SingleOrDefaultAsync(cancellationToken);

        var contexto = new SeedContext(password!, propietarioId, timeProvider.GetUtcNow());
        await SeedAsync(Rol.Administrador, nameof(DemoOptions.Administrador), _options.Administrador, contexto, cancellationToken);
        await SeedAsync(Rol.Profesor, nameof(DemoOptions.Profesor), _options.Profesor, contexto, cancellationToken);
        await SeedAsync(Rol.Estudiante, nameof(DemoOptions.Estudiante), _options.Estudiante, contexto, cancellationToken);

        // Un solo guardado: la auditoría registra las cuentas creadas o actualizadas con autor Sistema.
        if (db.ChangeTracker.HasChanges())
        {
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    private async Task SeedAsync(
        Rol rol, string clave, DemoPersonaOptions persona, SeedContext contexto, CancellationToken cancellationToken)
    {
        var correo = Usuario.NormalizeCorreo(persona.Correo);
        var usuario = await db.Usuarios.SingleOrDefaultAsync(u => u.Correo == correo, cancellationToken);

        if (usuario is null)
        {
            await EnsureCedulaAvailableAsync(rol, clave, persona.Cedula, cancellationToken);
            Create(rol, correo, persona, contexto);
            LogCreated(logger, rol, correo);
            return;
        }

        if (usuario.Proteccion != ProteccionCuenta.Demo)
        {
            // Alguien registró ese correo antes de activar la demo: no se toca una cuenta real.
            LogSkipped(logger, correo, usuario.Proteccion);
            return;
        }

        // Solo si la contraseña cambió en la configuración, para que un arranque normal no deje auditoría ni cierre las
        // sesiones de los visitantes (SetPassword regenera el stamp).
        if (usuario.PasswordHash is null || hasher.Verify(usuario.PasswordHash, contexto.Password) == PasswordCheckResult.Failed)
        {
            usuario.SetPassword(contexto.Hash(hasher), contexto.Ahora);
            LogPasswordUpdated(logger, correo);
        }
    }

    private void Create(Rol rol, string correo, DemoPersonaOptions persona, SeedContext contexto)
    {
        var usuario = new Usuario(correo, rol, OrigenRegistro.Administrador, contexto.PropietarioId);
        usuario.SetPassword(contexto.Hash(hasher), contexto.Ahora);
        usuario.Protect(ProteccionCuenta.Demo);

        switch (rol)
        {
            case Rol.Administrador:
                db.Administradores.Add(new Administrador(usuario, persona.Cedula, persona.Nombre, persona.Apellidos, persona.Telefono));
                break;
            case Rol.Profesor:
                db.Profesores.Add(new Profesor(
                    usuario, persona.Cedula, persona.Nombre, persona.Apellidos, persona.Telefono, "Programación", null));
                break;
            default:
                db.Estudiantes.Add(new Estudiante(
                    usuario, persona.Cedula, persona.Nombre, persona.Apellidos, persona.Telefono, null, null, localClock.Today()));
                break;
        }
    }

    // RN-13: la cédula es única dentro de cada tipo de persona. Mejor un mensaje que nombre la clave que un error del
    // índice único al arrancar.
    private async Task EnsureCedulaAvailableAsync(Rol rol, string clave, string cedula, CancellationToken cancellationToken)
    {
        var enUso = rol switch
        {
            Rol.Administrador => await db.Administradores.AnyAsync(a => a.Cedula == cedula, cancellationToken),
            Rol.Profesor => await db.Profesores.AnyAsync(p => p.Cedula == cedula, cancellationToken),
            _ => await db.Estudiantes.AnyAsync(e => e.Cedula == cedula, cancellationToken),
        };

        if (enUso)
        {
            throw new InvalidOperationException(
                $"La cédula {cedula} de la cuenta de demostración ya está registrada. Cambie 'Demo:{clave}:Cedula'.");
        }
    }

    // Un solo hash para las cuentas de una ejecución: incluye su sal y verifica igual.
    private sealed class SeedContext(string password, int? propietarioId, DateTimeOffset ahora)
    {
        private string? _hash;

        public string Password { get; } = password;
        public int? PropietarioId { get; } = propietarioId;
        public DateTimeOffset Ahora { get; } = ahora;

        public string Hash(IPasswordHashService hasher) => _hash ??= hasher.Hash(Password);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Cuenta de demostración {Rol} creada con el correo {Correo}")]
    private static partial void LogCreated(ILogger logger, Rol rol, string correo);

    [LoggerMessage(Level = LogLevel.Information, Message = "Contraseña de la cuenta de demostración {Correo} actualizada desde la configuración")]
    private static partial void LogPasswordUpdated(ILogger logger, string correo);

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "El correo de demostración {Correo} ya pertenece a una cuenta con protección {Proteccion}; no se modifica")]
    private static partial void LogSkipped(ILogger logger, string correo, ProteccionCuenta proteccion);
}
