namespace Matricula.IntegrationTests.Permisos;

/// <summary>
/// Quién puede llamar a cada endpoint: la sección A de <c>tasks/14-pruebas-integracion/cobertura.md</c> (y §2.2 de
/// <c>docs/requerimientos.md</c>), fila por fila y con el mismo número. Si cambia el acceso de un endpoint, se cambian
/// las dos en el mismo commit. La recorre <see cref="AuthorizationMatrixTests"/>.
/// <para>
/// Valores: <see cref="Ok"/> la autorización deja pasar (la respuesta no es <c>401</c> ni <c>403</c>; puede ser
/// <c>400</c> o <c>404</c>, porque la petición no lleva datos válidos), <see cref="Unauthorized"/> <c>401</c>,
/// <see cref="Forbidden"/> <c>403</c>, <see cref="NotApplicable"/> no se prueba (endpoint anónimo: el token no se mira).
/// </para>
/// </summary>
public static class AccessMatrix
{
    public const string Ok = "ok";
    public const string Unauthorized = "401";
    public const string Forbidden = "403";
    public const string NotApplicable = "-";

    // Los anónimos: con token se comportan igual, así que las columnas de las cuentas no aplican.
    private static AccessRow Anonymous(int n, string endpoint, string? body = null) =>
        new(n, endpoint, Ok, NotApplicable, NotApplicable, NotApplicable, NotApplicable, body);

    // Solo el administrador; la cuenta temporal recibe 403 RN-24 como en todo endpoint protegido.
    private static AccessRow AdminOnly(int n, string endpoint) =>
        new(n, endpoint, Unauthorized, Ok, Forbidden, Forbidden, Forbidden);

    private static AccessRow Row(int n, string endpoint, string admin, string profesor, string estudiante, string temporal = Forbidden, string? body = null) =>
        new(n, endpoint, Unauthorized, admin, profesor, estudiante, temporal, body);

    public static IReadOnlyList<AccessRow> Rows { get; } =
    [
        // Auth
        Anonymous(1, "POST /api/v1/auth/login"),
        Anonymous(2, "POST /api/v1/auth/refresh"),
        Anonymous(3, "POST /api/v1/auth/olvido-contrasena"),
        // Nota 1: la política PasswordChangePending admite cualquier token; el 403 de una cuenta sin cambio
        // pendiente lo da AuthService.RequiredPasswordChangeAsync. Por eso lleva un cuerpo válido: con uno inválido
        // respondería 400 antes de llegar al servicio.
        Row(4, "POST /api/v1/auth/cambio-obligatorio", Forbidden, Forbidden, Forbidden, temporal: Ok,
            body: """{ "nuevaContrasena": "NuevaClave2026", "confirmacion": "NuevaClave2026" }"""),
        Row(5, "POST /api/v1/auth/cambiar-contrasena", Ok, Ok, Ok),
        Row(6, "POST /api/v1/auth/logout", Ok, Ok, Ok, temporal: Ok),

        // Cuentas y administradores
        AdminOnly(7, "POST /api/v1/usuarios/{id}/reenviar-temporal"),
        AdminOnly(8, "POST /api/v1/usuarios/{id}/desactivar"),
        AdminOnly(9, "POST /api/v1/usuarios/{id}/reactivar"),
        AdminOnly(10, "POST /api/v1/administradores"),
        AdminOnly(11, "GET /api/v1/administradores"),
        AdminOnly(12, "PUT /api/v1/administradores/{id}"),
        AdminOnly(13, "GET /api/v1/administradores/{id}"),

        // Perfil propio
        Row(14, "GET /api/v1/me", Ok, Ok, Ok),
        Row(15, "PUT /api/v1/me/datos-contacto", Forbidden, Forbidden, Ok),
        Row(16, "GET /api/v1/me/matriculas", Forbidden, Forbidden, Ok),
        Row(17, "POST /api/v1/me/matriculas", Forbidden, Forbidden, Ok),
        Row(18, "GET /api/v1/me/grupos", Forbidden, Ok, Forbidden),
        Row(19, "GET /api/v1/me/horario", Forbidden, Ok, Ok),

        // Estudiantes
        AdminOnly(20, "GET /api/v1/estudiantes/{id}/horario"),
        AdminOnly(21, "GET /api/v1/estudiantes/{id}/matriculas"),
        AdminOnly(22, "POST /api/v1/estudiantes"),
        Anonymous(23, "POST /api/v1/estudiantes/registro"),
        AdminOnly(24, "GET /api/v1/estudiantes"),
        AdminOnly(25, "PUT /api/v1/estudiantes/{id}"),
        AdminOnly(26, "POST /api/v1/estudiantes/{id}/desactivar"),
        AdminOnly(27, "DELETE /api/v1/estudiantes/{id}"),
        AdminOnly(28, "POST /api/v1/estudiantes/{id}/reactivar"),
        AdminOnly(29, "GET /api/v1/estudiantes/{id}"),

        // Profesores
        AdminOnly(30, "POST /api/v1/profesores"),
        AdminOnly(31, "GET /api/v1/profesores"),
        AdminOnly(32, "PUT /api/v1/profesores/{id}"),
        AdminOnly(33, "POST /api/v1/profesores/{id}/desactivar"),
        AdminOnly(34, "POST /api/v1/profesores/{id}/reactivar"),
        AdminOnly(35, "GET /api/v1/profesores/{id}"),
        AdminOnly(36, "DELETE /api/v1/profesores/{id}"),
        AdminOnly(37, "GET /api/v1/profesores/{id}/grupos"),
        AdminOnly(38, "GET /api/v1/profesores/{id}/horario"),

        // Cursos
        AdminOnly(39, "POST /api/v1/cursos"),
        Row(40, "GET /api/v1/cursos", Ok, Ok, Ok),
        AdminOnly(41, "PUT /api/v1/cursos/{id}"),
        AdminOnly(42, "POST /api/v1/cursos/{id}/desactivar"),
        AdminOnly(43, "POST /api/v1/cursos/{id}/reactivar"),
        AdminOnly(44, "DELETE /api/v1/cursos/{id}"),
        Row(45, "GET /api/v1/cursos/{id}", Ok, Ok, Ok),
        Row(46, "GET /api/v1/cursos/{id}/grupos", Ok, Ok, Ok),

        // Aulas
        AdminOnly(47, "POST /api/v1/aulas"),
        Row(48, "GET /api/v1/aulas", Ok, Ok, Forbidden),
        AdminOnly(49, "PUT /api/v1/aulas/{id}"),
        AdminOnly(50, "POST /api/v1/aulas/{id}/desactivar"),
        AdminOnly(51, "POST /api/v1/aulas/{id}/reactivar"),
        AdminOnly(52, "DELETE /api/v1/aulas/{id}"),
        Row(53, "GET /api/v1/aulas/{id}", Ok, Ok, Forbidden),
        AdminOnly(54, "GET /api/v1/aulas/{id}/ocupacion"),

        // Periodos
        AdminOnly(55, "POST /api/v1/periodos"),
        Row(56, "GET /api/v1/periodos", Ok, Ok, Ok),
        Anonymous(57, "GET /api/v1/periodos/vigente"),
        Row(58, "GET /api/v1/periodos/{id}", Ok, Ok, Ok),
        AdminOnly(59, "PUT /api/v1/periodos/{id}"),
        AdminOnly(60, "DELETE /api/v1/periodos/{id}"),
        AdminOnly(61, "GET /api/v1/periodos/{id}/cambios-estado/{proceso}"),
        AdminOnly(62, "POST /api/v1/periodos/{id}/cambios-estado/{proceso}"),

        // Grupos
        AdminOnly(63, "POST /api/v1/grupos"),
        AdminOnly(64, "PUT /api/v1/grupos/{id}"),
        AdminOnly(65, "POST /api/v1/grupos/{id}/estado"),
        AdminOnly(66, "POST /api/v1/grupos/{id}/horarios"),
        AdminOnly(67, "DELETE /api/v1/grupos/{id}/horarios/{horarioId}"),
        Row(68, "GET /api/v1/grupos", Ok, Ok, Ok),
        // Nota 2: profesor y estudiante, solo sobre lo propio (RN-18); lo ajeno se prueba en la clase del endpoint.
        Row(69, "GET /api/v1/grupos/{id}", Ok, Ok, Ok),
        AdminOnly(70, "DELETE /api/v1/grupos/{id}"),
        Row(71, "GET /api/v1/grupos/{id}/estudiantes", Ok, Ok, Forbidden),   // nota 2, profesor
        Anonymous(72, "GET /api/v1/oferta-academica"),

        // Matrículas
        AdminOnly(73, "POST /api/v1/matriculas"),
        Row(74, "GET /api/v1/matriculas/{id}", Ok, Forbidden, Ok),            // nota 2, estudiante
        Row(75, "POST /api/v1/matriculas/{id}/retiro", Ok, Forbidden, Ok),    // nota 2, estudiante
        Row(76, "POST /api/v1/matriculas/{id}/cambio-grupo", Ok, Forbidden, Ok), // nota 2, estudiante

        // Auditoría y errores
        AdminOnly(77, "GET /api/v1/auditoria"),
        AdminOnly(78, "GET /api/v1/errores"),
        AdminOnly(79, "GET /api/v1/errores/{id}"),
    ];

    public static AccessRow Find(string endpoint) => Rows.Single(r => r.Endpoint == endpoint);
}

/// <summary>
/// Una fila de la matriz. <see cref="Endpoint"/> es el método y la ruta con sus parámetros (<c>{id}</c>), como en
/// los traits. <see cref="Body"/> es el JSON que se envía en POST y PUT; si falta, <c>{}</c>.
/// </summary>
public sealed record AccessRow(
    int Numero,
    string Endpoint,
    string Anonimo,
    string Administrador,
    string Profesor,
    string Estudiante,
    string Temporal,
    string? Body = null)
{
    public string Method => Endpoint[..Endpoint.IndexOf(' ', StringComparison.Ordinal)];

    public string Template => Endpoint[(Endpoint.IndexOf(' ', StringComparison.Ordinal) + 1)..];

    /// <summary>
    /// La ruta con ids de ejemplo que no existen: la autorización se decide antes de buscar el recurso, y así una
    /// petición permitida no modifica nada (responde 404 o 400).
    /// </summary>
    public string Path => Template
        .Replace("{id}", "999999", StringComparison.Ordinal)
        .Replace("{horarioId}", "999999", StringComparison.Ordinal)
        .Replace("{proceso}", "apertura", StringComparison.Ordinal);

    public string Expected(Cuenta cuenta) => cuenta switch
    {
        Cuenta.Anonimo => Anonimo,
        Cuenta.Administrador => Administrador,
        Cuenta.Profesor => Profesor,
        Cuenta.Estudiante => Estudiante,
        _ => Temporal
    };
}

/// <summary>Los tipos de cuenta de las columnas de la matriz.</summary>
public enum Cuenta
{
    Anonimo,
    Administrador,
    Profesor,
    Estudiante,
    Temporal
}
