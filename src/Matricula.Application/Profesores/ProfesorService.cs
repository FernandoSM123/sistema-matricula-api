using Matricula.Application.Abstractions;
using Matricula.Application.Common.Exceptions;
using Matricula.Application.Common.Pagination;
using Matricula.Application.Cuentas;
using Matricula.Application.Email;
using Matricula.Domain.Entities;
using Matricula.Domain.Enums;
using Matricula.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Matricula.Application.Profesores;

public class ProfesorService(IAppDbContext db, CuentaService cuentaService, UsuarioService usuarioService, ICurrentUser currentUser)
{
    /// <summary>
    /// RF-03 y RF-22: crea la cuenta (rol Profesor, temporal de 72 horas) y el registro del profesor en un solo
    /// guardado, y después envía la temporal.
    /// </summary>
    public async Task<ProfesorCreatedResponse> CreateAsync(CreateProfesorRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        await EnsureCedulaAvailableAsync(request.Cedula, cancellationToken);
        var cuenta = await cuentaService.CreateWithTemporaryPasswordAsync(request.Correo, Rol.Profesor, cancellationToken);

        var profesor = new Profesor(
            cuenta.Usuario,
            request.Cedula,
            request.Nombre,
            request.Apellidos,
            request.Telefono,
            request.Especialidad,
            request.FechaContratacion);
        db.Profesores.Add(profesor);
        await db.SaveChangesAsync(cancellationToken);

        var correo = await cuentaService.SendTemporaryPasswordAsync(cuenta, cancellationToken);
        return new ProfesorCreatedResponse(profesor.ToResponse(), correo == EmailSendResult.Sent, correo == EmailSendResult.QuotaExceeded);
    }

    /// <summary>
    /// RF-23: listado paginado, filtrado por estado: por defecto solo los activos (RN-41, COR-07).
    /// </summary>
    public Task<PagedResult<ProfesorResponse>> ListAsync(ListProfesoresRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var query = db.Profesores.AsNoTracking();

        query = query.WhereEstado(request.Estado, p => p.Usuario.Activo);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
#pragma warning disable CA1304, CA1311, CA1862 // ToLower se traduce a lower() en SQL; la cultura no aplica.
            var termino = request.Search.Trim().ToLower();
            query = query.Where(p =>
                p.Nombre.ToLower().Contains(termino)
                || p.Apellidos.ToLower().Contains(termino)
                || p.Cedula.ToLower().Contains(termino)
                || (p.Especialidad != null && p.Especialidad.ToLower().Contains(termino))
                || p.Usuario.Correo.Contains(termino));
#pragma warning restore CA1304, CA1311, CA1862
        }

        return query
            .OrderBy(p => p.Apellidos)
            .ThenBy(p => p.Nombre)
            .ThenBy(p => p.Id)
            .Select(ProfesorProjections.ToResponseExpression)
            .ToPagedResultAsync(request, cancellationToken);
    }

    /// <summary>
    /// RF-25: datos personales y correo de un profesor. El correo se cambia en la cuenta (RN-31).
    /// </summary>
    public async Task<ProfesorResponse> UpdateAsync(int id, UpdateProfesorRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var profesor = await db.Profesores
            .Include(p => p.Usuario)
            .SingleOrDefaultAsync(p => p.Id == id, cancellationToken)
            ?? throw new NotFoundException($"No existe el profesor {id}.");
        profesor.Usuario.EnsureCanBeChanged(currentUser);

        var cedula = request.Cedula.Trim();
        if (cedula != profesor.Cedula
            && await db.Profesores.AnyAsync(p => p.Cedula == cedula && p.Id != id, cancellationToken))
        {
            throw new BusinessRuleException("RN-13", $"Ya existe un profesor con la cédula {cedula}.");
        }

        await cuentaService.ChangeCorreoAsync(profesor.Usuario, request.Correo, cancellationToken);
        profesor.Update(
            request.Cedula, request.Nombre, request.Apellidos, request.Telefono, request.Especialidad, request.FechaContratacion);
        await db.SaveChangesAsync(cancellationToken);

        return profesor.ToResponse();
    }

    public async Task<ProfesorResponse> GetAsync(int id, CancellationToken cancellationToken) =>
        await db.Profesores.AsNoTracking()
            .Where(p => p.Id == id)
            .Select(ProfesorProjections.ToResponseExpression)
            .SingleOrDefaultAsync(cancellationToken)
        ?? throw new NotFoundException($"No existe el profesor {id}.");

    /// <summary>
    /// RF-26 y RN-38: el estado del profesor es el de su cuenta, así que se desactiva la cuenta. El módulo grupos
    /// añade RN-37 en UsuarioService, que aplica también a /usuarios/{id}/desactivar.
    /// </summary>
    public async Task DeactivateAsync(int id, CancellationToken cancellationToken) =>
        await usuarioService.DeactivateAsync(await GetUsuarioIdAsync(id, cancellationToken), cancellationToken);

    /// <summary>
    /// RF-26, RN-38 y RN-39: un profesor que regresa se reactiva, no se registra de nuevo.
    /// </summary>
    public async Task ReactivateAsync(int id, CancellationToken cancellationToken) =>
        await usuarioService.ReactivateAsync(await GetUsuarioIdAsync(id, cancellationToken), cancellationToken);

    /// <summary>
    /// RF-26 y RN-34: solo un profesor que nunca tuvo grupos, ni siquiera cancelados; si no, se desactiva. Su cuenta se
    /// elimina con él en el mismo guardado (RN-35, decisión 10 del mapa), así no queda una cuenta sin persona (RN-31) y
    /// el correo se puede volver a registrar. Sus tokens dejan de valer porque la cuenta ya no existe.
    /// </summary>
    public async Task DeleteAsync(int id, CancellationToken cancellationToken)
    {
        var profesor = await db.Profesores
            .Include(p => p.Usuario)
            .SingleOrDefaultAsync(p => p.Id == id, cancellationToken)
            ?? throw new NotFoundException($"No existe el profesor {id}.");
        profesor.Usuario.EnsureCanBeChanged(currentUser);

        if (await db.Grupos.AnyAsync(g => g.ProfesorId == id, cancellationToken))
        {
            throw new BusinessRuleException(
                "RN-34",
                $"{profesor.Nombre} {profesor.Apellidos} tiene grupos y no se puede eliminar. Desactívelo en su lugar.");
        }

        // Sin cascada: se eliminan de forma explícita las sesiones de la cuenta (RF-60), el profesor y su cuenta.
        var sesiones = await db.RefreshTokens
            .Where(t => t.UsuarioId == profesor.UsuarioId)
            .ToListAsync(cancellationToken);
        db.RefreshTokens.RemoveRange(sesiones);
        db.Profesores.Remove(profesor);
        db.Usuarios.Remove(profesor.Usuario);
        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task<int> GetUsuarioIdAsync(int id, CancellationToken cancellationToken)
    {
        var usuarioId = await db.Profesores.AsNoTracking()
            .Where(p => p.Id == id)
            .Select(p => (int?)p.UsuarioId)
            .SingleOrDefaultAsync(cancellationToken);

        return usuarioId ?? throw new NotFoundException($"No existe el profesor {id}.");
    }

    // RN-13 (cédula única entre profesores) y RN-39 (un inactivo se reactiva, no se registra de nuevo).
    private async Task EnsureCedulaAvailableAsync(string cedula, CancellationToken cancellationToken)
    {
        var buscada = cedula.Trim();
        var existente = await db.Profesores.AsNoTracking()
            .Where(p => p.Cedula == buscada)
            .Select(p => new { p.Id, p.UsuarioId, p.Usuario.Activo })
            .FirstOrDefaultAsync(cancellationToken);

        if (existente is null)
        {
            return;
        }

        if (existente.Activo)
        {
            throw new BusinessRuleException("RN-13", $"Ya existe un profesor con la cédula {buscada}.");
        }

        throw new BusinessRuleException(
            "RN-39",
            $"La cédula {buscada} pertenece a un profesor inactivo. Reactívelo en lugar de registrarlo de nuevo.",
            new Dictionary<string, object?> { ["profesorId"] = existente.Id, ["usuarioId"] = existente.UsuarioId });
    }
}
