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
