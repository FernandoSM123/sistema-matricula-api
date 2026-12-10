using System.Net.Sockets;
using System.Security.Authentication;
using Bogus;
using MailKit.Net.Smtp;
using Matricula.Domain.Entities;
using Matricula.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Matricula.Infrastructure.Seed.TestData;

/// <summary>Cuenta de prueba que puede figurar como usuario de un error de prueba.</summary>
public sealed record SeedAccount(int UsuarioId, Rol Rol, string Correo);

/// <summary>
/// Errores de prueba para desarrollar el listado de errores (RF-59, COR-07 C-03). Todos se marcan como tales en la
/// descripción y el mensaje: no son errores reales. Sin BD: el servicio de siembra los guarda.
/// </summary>
public sealed class RegistroErrorSeeder(Faker faker, IReadOnlyList<SeedAccount> cuentas, DateTimeOffset ahora)
{
    public const string Marca = "[DATO DE PRUEBA]";

    /// <summary>Más viejos que la retención (90 días): la depuración los borra al arrancar (RN-49).</summary>
    public const int ExpiredCount = 3;

    /// <summary>Los vigentes quedan dentro de los últimos 85 días, con margen sobre la retención.</summary>
    private const int MaxDiasVigentes = 85;

    private const double CorreoRatio = 1.0 / 3;
    private const double AnonymousRatio = 0.25;

    // Rutas reales de la API, sin query string (RN-47). La de login es anónima.
    private static readonly (string Metodo, string Ruta)[] Peticiones =
    [
        ("GET", "/api/v1/grupos"),
        ("GET", "/api/v1/oferta-academica"),
        ("GET", "/api/v1/estudiantes"),
        ("GET", "/api/v1/me/horario"),
        ("GET", "/api/v1/auditoria"),
        ("POST", "/api/v1/me/matriculas"),
        ("POST", "/api/v1/grupos/3/estado"),
        ("PUT", "/api/v1/cursos/2"),
        ("DELETE", "/api/v1/aulas/4"),
        ("POST", "/api/v1/auth/login"),
    ];

    private static readonly string[] TiposCorreo = ["temporal", "aviso de cambio"];

    /// <summary><paramref name="cantidad"/> errores vigentes y, si hay alguno, <see cref="ExpiredCount"/> vencidos.</summary>
    public List<RegistroError> Generate(int cantidad)
    {
        var registros = new List<RegistroError>();
        for (var i = 0; i < cantidad; i++)
        {
            registros.Add(Create(ahora.AddMinutes(-faker.Random.Int(1, MaxDiasVigentes * 24 * 60))));
        }

        if (cantidad > 0)
        {
            for (var i = 0; i < ExpiredCount; i++)
            {
                registros.Add(Create(ahora.AddDays(-faker.Random.Int(91, 120))));
            }
        }

        return registros;
    }

    private RegistroError Create(DateTimeOffset fecha) =>
        faker.Random.Bool((float)CorreoRatio) ? CreateCorreo(fecha) : CreatePeticion(fecha);

    private RegistroError CreatePeticion(DateTimeOffset fecha)
    {
        var (metodo, ruta) = faker.PickRandom(Peticiones);
        var cuenta = ruta.EndsWith("/login", StringComparison.Ordinal) || faker.Random.Bool((float)AnonymousRatio)
            ? null
            : faker.PickRandom(cuentas.ToList());

        return new RegistroError(
            fecha,
            OrigenError.Peticion,
            $"{Marca} No es un error real. Error no controlado en {metodo} {ruta}",
            PeticionException(),
            metodo,
            ruta,
            cuenta?.UsuarioId,
            cuenta?.Rol,
            TraceId());
    }

    private RegistroError CreateCorreo(DateTimeOffset fecha)
    {
        var destinatario = faker.PickRandom(cuentas.ToList());
        // Quien provocó el envío: un administrador al crear la cuenta o reenviar la temporal, la propia persona al
        // cambiar su contraseña, o nadie en un olvido. Aquí basta con variar entre con y sin usuario.
        var autor = faker.Random.Bool((float)AnonymousRatio) ? null : faker.PickRandom(cuentas.ToList());

        return new RegistroError(
            fecha,
            OrigenError.Correo,
            $"{Marca} No es un error real. No se pudo enviar el correo de {faker.PickRandom(TiposCorreo)} a "
            + destinatario.Correo,
            CorreoException(),
            metodo: null,
            ruta: null,
            autor?.UsuarioId,
            autor?.Rol,
            TraceId());
    }

    private Exception PeticionException() => faker.Random.Int(0, 3) switch
    {
        0 => Thrown(new InvalidOperationException($"{Marca} Sequence contains no elements.")),
        1 => Thrown(new TimeoutException($"{Marca} The operation has timed out.")),
        2 => Thrown(new DbUpdateException(
            $"{Marca} An error occurred while saving the entity changes. See the inner exception for details.",
            Thrown(new NpgsqlException($"{Marca} Exception while reading from stream")))),
        _ => Thrown(new NpgsqlException($"{Marca} Failed to connect to 127.0.0.1:5432")),
    };

    private Exception CorreoException() => faker.Random.Int(0, 2) switch
    {
        0 => Thrown(new SmtpCommandException(
            SmtpErrorCode.RecipientNotAccepted,
            SmtpStatusCode.MailboxUnavailable,
            $"{Marca} 550 5.1.1 Mailbox unavailable")),
        1 => Thrown(new AuthenticationException($"{Marca} 535 5.7.8 Authentication credentials invalid")),
        _ => Thrown(new IOException(
            $"{Marca} Unable to connect to the SMTP server.",
            Thrown(new SocketException((int)SocketError.ConnectionRefused)))),
    };

    // 32 caracteres hexadecimales en minúscula, como Activity.TraceId.ToHexString(). Con el Faker, la semilla los
    // reproduce. No coinciden con ninguna operación de la auditoría.
    private string TraceId() => faker.Random.Hexadecimal(32, prefix: string.Empty);

    // Lanzada y capturada, para que el detalle (ToString) traiga un stack trace como el de un error real.
    private static T Thrown<T>(T excepcion)
        where T : Exception
    {
        try
        {
            throw excepcion;
        }
        catch (T capturada)
        {
            return capturada;
        }
    }
}
