using Matricula.Application.Abstractions;

namespace Matricula.IntegrationTests.Infrastructure;

/// <summary>
/// Usuario vacío para el <c>AppDbContext</c> que crea la BD de pruebas fuera de la API: sin sesión, como el Sistema.
/// </summary>
internal sealed class NoCurrentUser : ICurrentUser
{
    public int? UsuarioId => null;
    public string? Rol => null;
    public int? EstudianteId => null;
    public int? ProfesorId => null;
    public bool IsAuthenticated => false;
    public bool DebeCambiarContrasena => false;
    public Guid? SessionId => null;
}
