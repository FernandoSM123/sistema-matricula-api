using Matricula.Application.Abstractions;
using Matricula.Application.Auth;
using Matricula.Application.Common.Exceptions;
using Matricula.Application.Common.Pagination;
using Matricula.Application.Cuentas;
using Matricula.Application.Email;
using Matricula.Domain.Entities;
using Matricula.Domain.Enums;
using Matricula.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Matricula.Application.Estudiantes;

public class EstudianteService(
    IAppDbContext db,
    CuentaService cuentaService,
    UsuarioService usuarioService,
    ICurrentUser currentUser,
    ILocalClock localClock)
{
    /// <summary>
    /// RF-02: crea la cuenta (rol Estudiante, temporal de 72 horas) y el registro del estudiante en un solo
    /// guardado, y después envía la temporal.
    /// </summary>
    public async Task<EstudianteCreatedResponse> CreateAsync(CreateEstudianteRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        await EnsureCedulaAvailableAsync(request.Cedula, cancellationToken);
        var cuenta = await cuentaService.CreateWithTemporaryPasswordAsync(request.Correo, Rol.Estudiante, cancellationToken);

        var estudiante = new Estudiante(
            cuenta.Usuario,
            request.Cedula,
            request.Nombre,
            request.Apellidos,
            request.Telefono,
            request.FechaNacimiento,
            request.Direccion,
            localClock.Today());
        db.Estudiantes.Add(estudiante);
        await db.SaveChangesAsync(cancellationToken);

        var correo = await cuentaService.SendTemporaryPasswordAsync(cuenta, cancellationToken);
        return new EstudianteCreatedResponse(estudiante.ToResponse(), correo == EmailSendResult.Sent, correo == EmailSendResult.QuotaExceeded);
    }

    /// <summary>
    /// RF-01: la persona define su contraseña y la cuenta siempre es de estudiante (RN-19). Cuenta y estudiante
    /// en un solo guardado; no se envía correo ni se inicia sesión.
    /// </summary>
    public async Task<MessageResponse> SignUpAsync(SignUpRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        // RN-21. Se valida antes que CuentaService, que respondería RN-13 por el correo. No se dice si el registro
        // existente está inactivo ni se dan sus ids: solo un administrador reactiva (RN-39).
        var cedula = request.Cedula.Trim();
        var correo = Usuario.NormalizeCorreo(request.Correo);
        if (await db.Estudiantes.AnyAsync(e => e.Cedula == cedula, cancellationToken)
            || await db.Usuarios.AnyAsync(u => u.Correo == correo, cancellationToken))
        {
            throw new BusinessRuleException(
                "RN-21",
                "Ya existe una cuenta con esa cédula o ese correo. Inicie sesión, solicite una contraseña temporal si "
                + "olvidó la suya o contacte a la administración.");
        }

        var usuario = await cuentaService.CreatePublicAsync(request.Correo, request.Contrasena, cancellationToken);
        db.Estudiantes.Add(new Estudiante(
            usuario,
            request.Cedula,
            request.Nombre,
            request.Apellidos,
            request.Telefono,
            request.FechaNacimiento,
            request.Direccion,
            localClock.Today()));
        await db.SaveChangesAsync(cancellationToken);

        return new MessageResponse("Registro completado. Ya puede iniciar sesión con su correo y contraseña.");
    }

    /// <summary>
    /// RF-16 y consulta 1: listado paginado, filtrado por estado: por defecto solo los activos (RN-41, COR-07).
    /// </summary>
    public Task<PagedResult<EstudianteResponse>> ListAsync(ListEstudiantesRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var query = db.Estudiantes.AsNoTracking();

        query = query.WhereEstado(request.Estado, e => e.Usuario.Activo);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
#pragma warning disable CA1304, CA1311, CA1862 // ToLower se traduce a lower() en SQL; la cultura no aplica.
            var termino = request.Search.Trim().ToLower();
            query = query.Where(e =>
                e.Nombre.ToLower().Contains(termino)
                || e.Apellidos.ToLower().Contains(termino)
                || e.Cedula.ToLower().Contains(termino)
                || e.Usuario.Correo.Contains(termino));
#pragma warning restore CA1304, CA1311, CA1862
        }

        return query
            .OrderBy(e => e.Apellidos)
            .ThenBy(e => e.Nombre)
            .ThenBy(e => e.Id)
            .Select(EstudianteProjections.ToResponseExpression)
            .ToPagedResultAsync(request, cancellationToken);
    }

    /// <summary>
    /// RF-18: datos personales y correo de un estudiante. El correo se cambia en la cuenta (RN-31).
    /// La fecha de registro no se edita.
    /// </summary>
    public async Task<EstudianteResponse> UpdateAsync(int id, UpdateEstudianteRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var estudiante = await db.Estudiantes
            .Include(e => e.Usuario)
            .SingleOrDefaultAsync(e => e.Id == id, cancellationToken)
            ?? throw new NotFoundException($"No existe el estudiante {id}.");
        estudiante.Usuario.EnsureCanBeChanged(currentUser);

        var cedula = request.Cedula.Trim();
        if (cedula != estudiante.Cedula
            && await db.Estudiantes.AnyAsync(e => e.Cedula == cedula && e.Id != id, cancellationToken))
        {
            throw new BusinessRuleException("RN-13", $"Ya existe un estudiante con la cédula {cedula}.");
        }

        await cuentaService.ChangeCorreoAsync(estudiante.Usuario, request.Correo, cancellationToken);
        estudiante.Update(
            request.Cedula, request.Nombre, request.Apellidos, request.Telefono, request.FechaNacimiento, request.Direccion);
        await db.SaveChangesAsync(cancellationToken);

        return estudiante.ToResponse();
    }

    public async Task<EstudianteResponse> GetAsync(int id, CancellationToken cancellationToken) =>
        await db.Estudiantes.AsNoTracking()
            .Where(e => e.Id == id)
            .Select(EstudianteProjections.ToResponseExpression)
            .SingleOrDefaultAsync(cancellationToken)
        ?? throw new NotFoundException($"No existe el estudiante {id}.");

    /// <summary>
    /// El estudiante actual edita su teléfono y su dirección (matriz §2.2). Se identifica por el claim
    /// estudiante_id, no por un id que envíe el cliente (RN-18).
    /// </summary>
    public async Task UpdateContactoAsync(UpdateContactoRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        // Un token emitido antes de que existiera el claim no lo trae: basta con iniciar sesión de nuevo.
        var estudianteId = currentUser.EstudianteId
            ?? throw new ForbiddenException("Su sesión no identifica a un estudiante. Inicie sesión de nuevo.");

        var estudiante = await db.Estudiantes
            .Include(e => e.Usuario)
            .SingleOrDefaultAsync(e => e.Id == estudianteId, cancellationToken)
            ?? throw new NotFoundException("El estudiante ya no existe.");
        estudiante.Usuario.EnsureCanBeChanged(currentUser); // RN-53: el estudiante de demostración no edita sus datos.

        estudiante.UpdateContacto(request.Telefono, request.Direccion);
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// RF-19 y RN-38: el estado del estudiante es el de su cuenta, así que se desactiva la cuenta. RN-36 vive en
    /// UsuarioService, para que aplique también a /usuarios/{id}/desactivar.
    /// </summary>
    public async Task DeactivateAsync(int id, CancellationToken cancellationToken) =>
        await usuarioService.DeactivateAsync(await GetUsuarioIdAsync(id, cancellationToken), cancellationToken);

    /// <summary>
    /// RF-19 y RN-34: solo un estudiante que nunca tuvo matrículas, ni siquiera retiradas; si no, se desactiva. Su
    /// cuenta se elimina con él en el mismo guardado (RN-35, decisión 10 del mapa), así el correo y la cédula se pueden
    /// volver a registrar. Sus tokens dejan de valer porque la cuenta ya no existe.
    /// </summary>
    public async Task DeleteAsync(int id, CancellationToken cancellationToken)
    {
        var estudiante = await db.Estudiantes
            .Include(e => e.Usuario)
            .SingleOrDefaultAsync(e => e.Id == id, cancellationToken)
            ?? throw new NotFoundException($"No existe el estudiante {id}.");
        estudiante.Usuario.EnsureCanBeChanged(currentUser);

        if (await db.Matriculas.AnyAsync(m => m.EstudianteId == id, cancellationToken))
        {
            throw new BusinessRuleException(
                "RN-34",
                $"{estudiante.Nombre} {estudiante.Apellidos} tiene matrículas y no se puede eliminar. Desactívelo en su lugar.");
        }

        // Sin cascada: se eliminan de forma explícita las sesiones de la cuenta (RF-60), el estudiante y su cuenta.
        var sesiones = await db.RefreshTokens
            .Where(t => t.UsuarioId == estudiante.UsuarioId)
            .ToListAsync(cancellationToken);
        db.RefreshTokens.RemoveRange(sesiones);
        db.Estudiantes.Remove(estudiante);
        db.Usuarios.Remove(estudiante.Usuario);
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// RF-19, RN-38 y RN-39: un estudiante que regresa se reactiva, no se registra de nuevo.
    /// </summary>
    public async Task ReactivateAsync(int id, CancellationToken cancellationToken) =>
        await usuarioService.ReactivateAsync(await GetUsuarioIdAsync(id, cancellationToken), cancellationToken);

    private async Task<int> GetUsuarioIdAsync(int id, CancellationToken cancellationToken)
    {
        var usuarioId = await db.Estudiantes.AsNoTracking()
            .Where(e => e.Id == id)
            .Select(e => (int?)e.UsuarioId)
            .SingleOrDefaultAsync(cancellationToken);

        return usuarioId ?? throw new NotFoundException($"No existe el estudiante {id}.");
    }

    // RN-13 (cédula única entre estudiantes) y RN-39 (un inactivo se reactiva, no se registra de nuevo).
    private async Task EnsureCedulaAvailableAsync(string cedula, CancellationToken cancellationToken)
    {
        var buscada = cedula.Trim();
        var existente = await db.Estudiantes.AsNoTracking()
            .Where(e => e.Cedula == buscada)
            .Select(e => new { e.Id, e.UsuarioId, e.Usuario.Activo })
            .FirstOrDefaultAsync(cancellationToken);

        if (existente is null)
        {
            return;
        }

        if (existente.Activo)
        {
            throw new BusinessRuleException("RN-13", $"Ya existe un estudiante con la cédula {buscada}.");
        }

        throw new BusinessRuleException(
            "RN-39",
            $"La cédula {buscada} pertenece a un estudiante inactivo. Reactívelo en lugar de registrarlo de nuevo.",
            new Dictionary<string, object?> { ["estudianteId"] = existente.Id, ["usuarioId"] = existente.UsuarioId });
    }
}
