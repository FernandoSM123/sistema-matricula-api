namespace Matricula.Application.Abstractions;

/// <summary>
/// Datos del usuario autenticado en la petición actual, leídos de los claims del token.
/// </summary>
public interface ICurrentUser
{
    int? UsuarioId { get; }
    string? Rol { get; }
    int? EstudianteId { get; }
    int? ProfesorId { get; }
    bool IsAuthenticated { get; }

    /// <summary>Ingresó con una temporal y aún no define su nueva contraseña (RN-24).</summary>
    bool DebeCambiarContrasena { get; }

    /// <summary>Sesión del token: la familia de su refresh token (claim sid). Null en un ingreso con temporal.</summary>
    Guid? SessionId { get; }
}
