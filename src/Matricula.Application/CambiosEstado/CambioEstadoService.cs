using Matricula.Application.Abstractions;
using Matricula.Application.Common.Exceptions;
using Matricula.Domain.Entities;
using Matricula.Domain.Enums;
using Matricula.Domain.Rules;
using Microsoft.EntityFrameworkCore;

namespace Matricula.Application.CambiosEstado;

/// <summary>
/// RF-61: cambios de estado en lote de los grupos de un periodo, que el administrador ejecuta a mano. Las decisiones
/// sobre cada grupo son de <see cref="CambioEstadoRules"/>, las mismas en la vista previa y en la ejecución.
/// </summary>
public class CambioEstadoService(IAppDbContext db, ILocalClock localClock)
{
    /// <summary>
    /// Vista previa de un proceso: los grupos del periodo en el estado de origen, repartidos en los que cambian, los
    /// que se cancelan y los excluidos, más el aviso por las fechas del periodo. No escribe nada.
    /// </summary>
    public async Task<CambioEstadoPreviewResponse> PreviewAsync(
        int periodoId, ProcesoCambioEstado proceso, CancellationToken cancellationToken)
    {
        var periodo = await FindPeriodoAsync(periodoId, cancellationToken);
        var origen = CambioEstadoRules.Origen(proceso);

        var candidatos = await db.Grupos.AsNoTracking()
            .Where(g => g.PeriodoId == periodoId && g.Estado == origen)
            .OrderBy(g => g.Curso.Codigo).ThenBy(g => g.Nrc)
            .Select(g => new Candidato(
                g.Id,
                g.Nrc,
                g.Curso.Codigo,
                g.Curso.Nombre,
                g.Profesor.Nombre + " " + g.Profesor.Apellidos,
                g.Modalidad,
                g.Cupo,
                g.CuposOcupados,
                g.Horarios.Any()))
            .ToListAsync(cancellationToken);

        var aCambiar = new List<CambioEstadoGrupoResponse>();
        var aCancelar = new List<CambioEstadoGrupoResponse>();
        var excluidos = new List<CambioEstadoGrupoResponse>();
        foreach (var candidato in candidatos)
        {
            var decision = CambioEstadoRules.Classify(
                proceso, origen, candidato.TieneHorarios, candidato.CuposOcupados);
            switch (decision)
            {
                case CambioEstadoDecision.Change:
                    aCambiar.Add(candidato.ToResponse(motivo: null));
                    break;
                case CambioEstadoDecision.Cancel:
                    aCancelar.Add(candidato.ToResponse(motivo: null));
                    break;
                default:
                    excluidos.Add(candidato.ToResponse(CambioEstadoRules.Motivo(decision, proceso)));
                    break;
            }
        }

        return new CambioEstadoPreviewResponse(
            periodo.Id,
            periodo.Nombre,
            proceso,
            origen,
            CambioEstadoRules.Destino(proceso),
            CambioEstadoRules.FechaReferencia(proceso, periodo),
            CambioEstadoRules.Aviso(proceso, periodo, localClock.Today()),
            aCambiar,
            aCancelar,
            excluidos);
    }

    /// <summary>
    /// Aplica un proceso a los grupos que confirmó el administrador. Cada grupo se vuelve a evaluar, porque pudo cambiar
    /// después de la vista previa: los que no existen, son de otro periodo o ya no cumplen se omiten con su motivo. Un
    /// solo guardado: o cambian todos o ninguno, y la auditoría los agrupa con el mismo identificador de operación.
    /// </summary>
    public async Task<CambioEstadoResultResponse> ExecuteAsync(
        int periodoId, ProcesoCambioEstado proceso, ExecuteCambioEstadoRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        await FindPeriodoAsync(periodoId, cancellationToken);

        // El validador ya exige la lista. Con horarios: abrir exige al menos un bloque (RF-47).
        var ids = request.GrupoIds!;
        var grupos = await db.Grupos
            .Include(g => g.Horarios)
            .Where(g => ids.Contains(g.Id))
            .ToDictionaryAsync(g => g.Id, cancellationToken);

        var cambiados = new List<CambioEstadoGrupoResultResponse>();
        var cancelados = new List<CambioEstadoGrupoResultResponse>();
        var omitidos = new List<CambioEstadoOmitidoResponse>();
        foreach (var id in ids)
        {
            if (!grupos.TryGetValue(id, out var grupo))
            {
                omitidos.Add(new CambioEstadoOmitidoResponse(id, null, "No existe el grupo."));
                continue;
            }

            if (grupo.PeriodoId != periodoId)
            {
                omitidos.Add(new CambioEstadoOmitidoResponse(id, grupo.Nrc, "El grupo no es de este periodo."));
                continue;
            }

            var decision = CambioEstadoRules.Classify(
                proceso, grupo.Estado, grupo.Horarios.Count > 0, grupo.CuposOcupados);
            switch (decision)
            {
                case CambioEstadoDecision.Change:
                    // ChangeEstado vuelve a validar RF-47 como invariante.
                    grupo.ChangeEstado(CambioEstadoRules.Destino(proceso));
                    cambiados.Add(new CambioEstadoGrupoResultResponse(id, grupo.Nrc, grupo.Estado));
                    break;
                case CambioEstadoDecision.Cancel:
                    // Sin matrículas activas (CuposOcupados == 0): RN-12 no tiene nada que retirar (supuesto 3).
                    grupo.ChangeEstado(EstadoGrupo.Cancelado);
                    cancelados.Add(new CambioEstadoGrupoResultResponse(id, grupo.Nrc, grupo.Estado));
                    break;
                default:
                    omitidos.Add(new CambioEstadoOmitidoResponse(
                        id, grupo.Nrc, CambioEstadoRules.Motivo(decision, proceso)));
                    break;
            }
        }

        // Si otro usuario modificó un grupo mientras tanto, xmin hace fallar el guardado: 409 CONCURRENCIA, sin cambios.
        await db.SaveChangesAsync(cancellationToken);
        return new CambioEstadoResultResponse(cambiados, cancelados, omitidos);
    }

    private async Task<Periodo> FindPeriodoAsync(int periodoId, CancellationToken cancellationToken) =>
        await db.Periodos.AsNoTracking().SingleOrDefaultAsync(p => p.Id == periodoId, cancellationToken)
        ?? throw new NotFoundException($"No existe el periodo {periodoId}.");

    // Lo que la vista previa necesita de un grupo, proyectado en SQL.
    private sealed record Candidato(
        int Id,
        string Nrc,
        string CursoCodigo,
        string CursoNombre,
        string ProfesorNombre,
        Modalidad Modalidad,
        int Cupo,
        int CuposOcupados,
        bool TieneHorarios)
    {
        public CambioEstadoGrupoResponse ToResponse(string? motivo) => new(
            Id, Nrc, CursoCodigo, CursoNombre, ProfesorNombre, Modalidad, Cupo, CuposOcupados, motivo);
    }
}
