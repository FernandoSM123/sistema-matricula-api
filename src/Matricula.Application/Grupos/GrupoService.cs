using Matricula.Application.Abstractions;
using Matricula.Application.Common.Exceptions;
using Matricula.Application.Common.Pagination;
using Matricula.Application.Matriculas;
using Matricula.Domain.Entities;
using Matricula.Domain.Enums;
using Matricula.Domain.Exceptions;
using Matricula.Domain.Rules;
using Microsoft.EntityFrameworkCore;

namespace Matricula.Application.Grupos;

public class GrupoService(IAppDbContext db, ICurrentUser currentUser, ILocalClock localClock)
{
    /// <summary>
    /// RF-43 con la visibilidad de RN-18: el profesor solo ve sus grupos y el estudiante solo los Abierto (supuesto 7),
    /// aunque envíen otro filtro. Ordena por inicio de clases (más reciente primero), curso y NRC.
    /// </summary>
    public Task<PagedResult<GrupoResponse>> ListAsync(ListGruposRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var profesorId = request.ProfesorId;
        var estado = request.Estado;
        switch (currentUser.Rol)
        {
            case nameof(Rol.Profesor):
                profesorId = CurrentProfesorId();
                break;
            case nameof(Rol.Estudiante):
                estado = EstadoGrupo.Abierto;
                break;
        }

        return QueryPageAsync(
            request, request.CursoId, profesorId, request.PeriodoId, estado, request.Modalidad, cancellationToken);
    }

    /// <summary>
    /// RF-34 (consulta 4): los grupos de un curso. El administrador filtra por cualquier estado; el resto solo ve los
    /// Abierto, también el profesor, que aquí no se limita a los suyos (supuesto 7).
    /// </summary>
    public async Task<PagedResult<GrupoResponse>> ListByCursoAsync(
        int cursoId, ListGruposCursoRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!await db.Cursos.AnyAsync(c => c.Id == cursoId, cancellationToken))
        {
            throw new NotFoundException($"No existe el curso {cursoId}.");
        }

        var estado = currentUser.Rol == nameof(Rol.Administrador) ? request.Estado : EstadoGrupo.Abierto;

        return await QueryPageAsync(
            request, cursoId, profesorId: null, request.PeriodoId, estado, modalidad: null, cancellationToken);
    }

    /// <summary>
    /// RF-27 (consulta 5) para el administrador: los grupos de un profesor, en todos los estados.
    /// </summary>
    public async Task<PagedResult<GrupoResponse>> ListByProfesorAsync(
        int profesorId, ListGruposProfesorRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!await db.Profesores.AnyAsync(p => p.Id == profesorId, cancellationToken))
        {
            throw new NotFoundException($"No existe el profesor {profesorId}.");
        }

        return await QueryPageAsync(
            request, cursoId: null, profesorId, request.PeriodoId, estado: null, modalidad: null, cancellationToken);
    }

    /// <summary>
    /// RF-27 (consulta 5) para el profesor de la sesión.
    /// </summary>
    public Task<PagedResult<GrupoResponse>> ListMineAsync(
        ListGruposProfesorRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        return QueryPageAsync(
            request, cursoId: null, CurrentProfesorId(), request.PeriodoId, estado: null, modalidad: null, cancellationToken);
    }

    // Filtros comunes de los listados; la visibilidad por rol ya viene aplicada en los parámetros.
    private async Task<PagedResult<GrupoResponse>> QueryPageAsync(
        PageRequest request,
        int? cursoId,
        int? profesorId,
        int? periodoId,
        EstadoGrupo? estado,
        Modalidad? modalidad,
        CancellationToken cancellationToken)
    {
        var query = db.Grupos.AsNoTracking();

        if (cursoId is { } c)
        {
            query = query.Where(g => g.CursoId == c);
        }

        if (profesorId is { } p)
        {
            query = query.Where(g => g.ProfesorId == p);
        }

        if (periodoId is { } pe)
        {
            query = query.Where(g => g.PeriodoId == pe);
        }

        if (estado is { } e)
        {
            query = query.Where(g => g.Estado == e);
        }

        if (modalidad is { } m)
        {
            query = query.Where(g => g.Modalidad == m);
        }

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            // NRC, código o nombre del curso, como la oferta (COR-06).
#pragma warning disable CA1304, CA1311, CA1862 // ToLower se traduce a lower() en SQL; la cultura no aplica.
            var termino = request.Search.Trim().ToLower();
            query = query.Where(g => g.Nrc.ToLower().Contains(termino)
                || g.Curso.Codigo.ToLower().Contains(termino)
                || g.Curso.Nombre.ToLower().Contains(termino));
#pragma warning restore CA1304, CA1311, CA1862
        }

        var pagina = await query
            .OrderByDescending(g => g.Periodo.InicioClases)
            .ThenBy(g => g.Curso.Nombre)
            .ThenBy(g => g.Nrc)
            .ThenBy(g => g.Id)
            .Select(GrupoProjections.ToResponseExpression)
            .ToPagedResultAsync(request, cancellationToken);

        // El día se guarda como texto: los bloques se ordenan en memoria, como en el detalle (COR-05).
        return pagina with { Items = [.. pagina.Items.Select(g => g.SortHorarios())] };
    }

    /// <summary>
    /// RF-42: crea el grupo Planificado y sin horarios. Curso, profesor y aula deben estar activos (RN-17), el cupo no
    /// supera la capacidad del aula (RN-09) y el NRC es único (RN-13).
    /// </summary>
    public async Task<GrupoDetailResponse> CreateAsync(CreateGrupoRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        // El validador ya exige estos datos.
        var cursoId = request.CursoId!.Value;
        var profesorId = request.ProfesorId!.Value;
        var periodoId = request.PeriodoId!.Value;
        var cupo = request.Cupo!.Value;

        await EnsureReferencesAsync(cursoId, profesorId, periodoId, request.AulaId, cupo, actual: null, cancellationToken);

        var grupo = new Grupo(request.Nrc, cursoId, profesorId, periodoId, request.AulaId, cupo, request.Modalidad!.Value);
        await EnsureNrcAvailableAsync(grupo.Nrc, grupoId: null, cancellationToken);

        db.Grupos.Add(grupo);
        await db.SaveChangesAsync(cancellationToken);

        return await GetAsync(grupo.Id, cancellationToken);
    }

    /// <summary>
    /// RF-45: lo que se puede cambiar depende del estado (lo decide el dominio). RN-17 solo con las referencias nuevas,
    /// RN-09 siempre, RN-13 contra los otros grupos, y RN-07/RN-08 con todos los bloques del grupo y el profesor y aula
    /// que quedan.
    /// </summary>
    public async Task<GrupoDetailResponse> UpdateAsync(
        int id, UpdateGrupoRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var grupo = await LoadWithHorariosAsync(id, cancellationToken);

        // El validador ya exige estos datos.
        var cursoId = request.CursoId!.Value;
        var profesorId = request.ProfesorId!.Value;
        var periodoId = request.PeriodoId!.Value;
        var cupo = request.Cupo!.Value;

        // Antes de modificar el grupo: RN-17 compara con las referencias que tenía.
        await EnsureReferencesAsync(cursoId, profesorId, periodoId, request.AulaId, cupo, grupo, cancellationToken);

        grupo.Update(request.Nrc, cursoId, profesorId, periodoId, request.AulaId, cupo, request.Modalidad!.Value);
        await EnsureNrcAvailableAsync(grupo.Nrc, grupo.Id, cancellationToken);
        await EnsureNoOverlapsAsync(grupo, grupo.Horarios, grupo.ProfesorId, grupo.AulaId, cancellationToken);

        await db.SaveChangesAsync(cancellationToken);
        return await GetAsync(id, cancellationToken);
    }

    /// <summary>
    /// RF-44: incluye los horarios, el cupo, los ocupados y los disponibles. RN-18: un profesor solo ve el detalle de
    /// sus grupos y un estudiante el de los Abierto y el de los grupos en que tiene o tuvo una matrícula; otro grupo
    /// existente responde 403.
    /// </summary>
    public async Task<GrupoDetailResponse> GetAsync(int id, CancellationToken cancellationToken)
    {
        var detalle = await db.Grupos.AsNoTracking()
            .Where(g => g.Id == id)
            .Select(GrupoProjections.ToDetailExpression)
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException($"No existe el grupo {id}.");

        var visible = currentUser.Rol switch
        {
            nameof(Rol.Profesor) => detalle.ProfesorId == CurrentProfesorId(),
            nameof(Rol.Estudiante) => detalle.Estado == EstadoGrupo.Abierto
                || await HasMatriculaAsync(id, cancellationToken),
            _ => true,
        };

        if (!visible)
        {
            throw new ForbiddenException("No tiene acceso a este grupo.", "RN-18");
        }

        return detalle.SortHorarios();
    }

    // Activa o retirada: el estudiante puede revisar el grupo de su historial.
    private Task<bool> HasMatriculaAsync(int grupoId, CancellationToken cancellationToken)
    {
        var estudianteId = currentUser.EstudianteId
            ?? throw new ForbiddenException("Su sesión no identifica a un estudiante. Inicie sesión de nuevo.");

        return db.Matriculas.AnyAsync(m => m.GrupoId == grupoId && m.EstudianteId == estudianteId, cancellationToken);
    }

    // Un token emitido antes de que existiera el claim no lo trae: basta con iniciar sesión de nuevo.
    private int CurrentProfesorId() =>
        currentUser.ProfesorId
        ?? throw new ForbiddenException("Su sesión no identifica a un profesor. Inicie sesión de nuevo.");

    /// <summary>
    /// RF-48: agrega un bloque. Rechaza el traslape con otro bloque del grupo (RN-14), con los grupos del mismo
    /// profesor (RN-07) o la misma aula (RN-08) en el periodo, y que deje con choque a un estudiante matriculado (RN-06,
    /// supuesto 13).
    /// </summary>
    public async Task<GrupoDetailResponse> AddHorarioAsync(
        int grupoId, AddHorarioRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var grupo = await LoadWithHorariosAsync(grupoId, cancellationToken);
        var horario = grupo.AddHorario(request.Dia!.Value, request.HoraInicio!.Value, request.HoraFin!.Value);
        await EnsureNoOverlapsAsync(grupo, [horario], grupo.ProfesorId, grupo.AulaId, cancellationToken);
        await db.EnsureBloquesWithoutConflictsAsync(grupo, [horario], cancellationToken);

        await db.SaveChangesAsync(cancellationToken);
        return await GetAsync(grupoId, cancellationToken);
    }

    /// <summary>
    /// RF-46 y RN-34: solo un grupo que nunca tuvo matrículas, ni siquiera retiradas; si no, se cancela. Sus bloques se
    /// quitan en el mismo guardado, en cualquier estado y sin cascada (supuesto 9).
    /// </summary>
    public async Task DeleteAsync(int id, CancellationToken cancellationToken)
    {
        var grupo = await LoadWithHorariosAsync(id, cancellationToken);

        if (await db.Matriculas.AnyAsync(m => m.GrupoId == id, cancellationToken))
        {
            throw new BusinessRuleException(
                "RN-34", $"El grupo {grupo.Nrc} tiene matrículas y no se puede eliminar. Cancélelo en su lugar.");
        }

        // Si alguien se matricula a la vez, el token de concurrencia del grupo hace fallar a uno de los dos
        // (409 CONCURRENCIA), en lugar de una violación de llave foránea.
        db.Horarios.RemoveRange(grupo.Horarios);
        db.Grupos.Remove(grupo);
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// RF-48: solo mientras el grupo está Planificado. Un bloque de otro grupo responde 404.
    /// </summary>
    public async Task RemoveHorarioAsync(int grupoId, int horarioId, CancellationToken cancellationToken)
    {
        var grupo = await LoadWithHorariosAsync(grupoId, cancellationToken);
        var horario = grupo.RemoveHorario(horarioId)
            ?? throw new NotFoundException($"El grupo {grupoId} no tiene el bloque de horario {horarioId}.");

        // Con FK Restrict, EF no elimina el bloque solo por sacarlo de la colección.
        db.Horarios.Remove(horario);
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// RF-47: avanza un paso del flujo normal o cancela. Pedir el estado actual no cambia nada. Al cancelar se
    /// retiran las matrículas activas y se liberan sus cupos (RN-12).
    /// </summary>
    public async Task ChangeEstadoAsync(int grupoId, ChangeEstadoRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        // Los horarios se cargan porque abrir un grupo exige al menos un bloque.
        var grupo = await LoadWithHorariosAsync(grupoId, cancellationToken);
        var estadoAnterior = grupo.Estado;
        grupo.ChangeEstado(request.Estado!.Value);

        if (grupo.Estado == EstadoGrupo.Cancelado && estadoAnterior != EstadoGrupo.Cancelado)
        {
            await WithdrawForCancelacionAsync(grupo, cancellationToken);
        }

        // Un solo guardado: estado, retiros y cupos. Si alguien se matricula a la vez, el token de concurrencia del
        // grupo hace fallar a uno de los dos (409 CONCURRENCIA).
        await db.SaveChangesAsync(cancellationToken);
    }

    // RN-12: la cancelación retira todas las matrículas activas, sin revisar la fecha límite de retiro (supuesto 10).
    private async Task WithdrawForCancelacionAsync(Grupo grupo, CancellationToken cancellationToken)
    {
        var activas = await db.Matriculas
            .Where(m => m.GrupoId == grupo.Id && m.Estado == EstadoMatricula.Activa)
            .ToListAsync(cancellationToken);

        var hoy = localClock.Today();
        foreach (var matricula in activas)
        {
            matricula.Withdraw(hoy, MotivoRetiro.CancelacionGrupo);
            grupo.ReleaseCupo();
        }
    }

    private async Task<Grupo> LoadWithHorariosAsync(int id, CancellationToken cancellationToken) =>
        await db.Grupos
            .Include(g => g.Horarios)
            .SingleOrDefaultAsync(g => g.Id == id, cancellationToken)
        ?? throw new NotFoundException($"No existe el grupo {id}.");

    // RN-07 y RN-08: compara los bloques con los de los otros grupos del mismo periodo que comparten el profesor o el
    // aula. Los cancelados no cuentan (supuesto 3). El traslape se decide con HorarioRules, la misma regla de RN-14.
    private async Task EnsureNoOverlapsAsync(
        Grupo grupo,
        IReadOnlyCollection<Horario> bloques,
        int profesorId,
        int? aulaId,
        CancellationToken cancellationToken)
    {
        if (bloques.Count == 0)
        {
            return;
        }

        var dias = bloques.Select(b => b.Dia).Distinct().ToList();
        var otros = await db.Grupos.AsNoTracking()
            .Where(g => g.PeriodoId == grupo.PeriodoId
                && g.Id != grupo.Id
                && g.Estado != EstadoGrupo.Cancelado
                && (g.ProfesorId == profesorId || (aulaId != null && g.AulaId == aulaId)))
            .SelectMany(g => g.Horarios
                .Where(h => dias.Contains(h.Dia))
                .Select(h => new { g.Nrc, g.ProfesorId, g.AulaId, h.Dia, h.HoraInicio, h.HoraFin }))
            .ToListAsync(cancellationToken);

        var choque = otros.FirstOrDefault(o => bloques.Any(b =>
            HorarioRules.Overlap(b.Dia, b.HoraInicio, b.HoraFin, o.Dia, o.HoraInicio, o.HoraFin)));

        if (choque is null)
        {
            return;
        }

        var cuando = $"el {choque.Dia} de {choque.HoraInicio:HH\\:mm} a {choque.HoraFin:HH\\:mm}";
        if (choque.ProfesorId == profesorId)
        {
            throw new BusinessRuleException(
                "RN-07", $"El profesor ya imparte el grupo {choque.Nrc} {cuando} en el mismo periodo.");
        }

        throw new BusinessRuleException(
            "RN-08", $"El aula ya está ocupada por el grupo {choque.Nrc} {cuando} en el mismo periodo.");
    }

    // RN-17 solo aplica a lo que el grupo empieza a usar: un curso, profesor o aula que ya tenía no se revisa (RN-37
    // impide desactivarlos mientras el grupo esté activo). RN-09 siempre se revisa.
    private async Task EnsureReferencesAsync(
        int cursoId,
        int profesorId,
        int periodoId,
        int? aulaId,
        int cupo,
        Grupo? actual,
        CancellationToken cancellationToken)
    {
        var cursoActivo = await db.Cursos.AsNoTracking()
            .Where(c => c.Id == cursoId)
            .Select(c => (bool?)c.Activo)
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException($"No existe el curso {cursoId}.");

        var profesorActivo = await db.Profesores.AsNoTracking()
            .Where(p => p.Id == profesorId)
            .Select(p => (bool?)p.Usuario.Activo)
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException($"No existe el profesor {profesorId}.");

        if (!await db.Periodos.AnyAsync(p => p.Id == periodoId, cancellationToken))
        {
            throw new NotFoundException($"No existe el periodo {periodoId}.");
        }

        var aula = aulaId is null
            ? null
            : await db.Aulas.AsNoTracking()
                .Where(a => a.Id == aulaId)
                .Select(a => new { a.Codigo, a.Activo, a.Capacidad })
                .SingleOrDefaultAsync(cancellationToken)
              ?? throw new NotFoundException($"No existe el aula {aulaId}.");

        if (!cursoActivo && actual?.CursoId != cursoId)
        {
            throw new BusinessRuleException("RN-17", "El curso está inactivo y no se puede usar en grupos nuevos.");
        }

        if (!profesorActivo && actual?.ProfesorId != profesorId)
        {
            throw new BusinessRuleException("RN-17", "El profesor está inactivo y no se puede asignar a grupos.");
        }

        if (aula is not null && !aula.Activo && actual?.AulaId != aulaId)
        {
            throw new BusinessRuleException("RN-17", $"El aula {aula.Codigo} está inactiva y no se puede asignar a grupos.");
        }

        if (aula is not null && cupo > aula.Capacidad)
        {
            throw new BusinessRuleException(
                "RN-09",
                $"El cupo ({cupo}) supera la capacidad del aula {aula.Codigo} ({aula.Capacidad}).");
        }
    }

    // RN-13. En la edición se excluye el propio grupo.
    private async Task EnsureNrcAvailableAsync(string nrc, int? grupoId, CancellationToken cancellationToken)
    {
        if (await db.Grupos.AnyAsync(g => g.Nrc == nrc && g.Id != grupoId, cancellationToken))
        {
            throw new BusinessRuleException("RN-13", $"Ya existe un grupo con el NRC {nrc}.");
        }
    }
}
