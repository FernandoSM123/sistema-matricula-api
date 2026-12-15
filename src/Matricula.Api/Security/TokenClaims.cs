namespace Matricula.Api.Security;

/// <summary>
/// Nombres de los claims del token. Se leen tal cual se emiten (MapInboundClaims = false).
/// </summary>
public static class TokenClaims
{
    public const string UsuarioId = "sub";
    public const string Correo = "email";
    public const string Rol = "role";
    public const string SecurityStamp = "security_stamp";

    // RN-24: solo existe en los tokens emitidos al ingresar con una temporal.
    public const string DebeCambiarContrasena = "must_change_password";

    // Los añaden los módulos estudiantes y profesores al login.
    public const string EstudianteId = "estudiante_id";
    public const string ProfesorId = "profesor_id";

    // Familia del refresh token emitido con el token (RF-60). El logout de una cuenta de demostración anula solo
    // esa sesión (RN-52). No existe en los tokens de un ingreso con temporal.
    public const string SessionId = "sid";
}