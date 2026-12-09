using Matricula.Domain.Entities;
using Matricula.Domain.Enums;

namespace Matricula.Domain.Rules;

/// <summary>
/// RF-61: qué hace cada proceso de cambio de estado en lote, cuándo se avisa por las fechas del periodo y qué le pasa
/// a cada grupo. La vista previa y la ejecución usan las mismas reglas, así que nunca dicen cosas distintas.
/// </summary>
public static class CambioEstadoRules
{
    public const string WithoutHorariosMotivo = "El grupo no tiene horarios.";

    public static EstadoGrupo Origen(ProcesoCambioEstado proceso) => proceso switch
    {
        ProcesoCambioEstado.Apertura => EstadoGrupo.Planificado,
        ProcesoCambioEstado.Cierre => EstadoGrupo.Abierto,
        ProcesoCambioEstado.Inicio => EstadoGrupo.Cerrado,
        ProcesoCambioEstado.Finalizacion => EstadoGrupo.EnCurso,
        _ => throw UnknownProceso(proceso)
    };

    public static EstadoGrupo Destino(ProcesoCambioEstado proceso) => proceso switch
    {
        ProcesoCambioEstado.Apertura => EstadoGrupo.Abierto,
        ProcesoCambioEstado.Cierre => EstadoGrupo.Cerrado,
        ProcesoCambioEstado.Inicio => EstadoGrupo.EnCurso,
        ProcesoCambioEstado.Finalizacion => EstadoGrupo.Finalizado,
        _ => throw UnknownProceso(proceso)
    };

    /// <summary>La fecha del periodo que marca el momento del proceso.</summary>
    public static DateOnly FechaReferencia(ProcesoCambioEstado proceso, Periodo periodo)
    {
        ArgumentNullException.ThrowIfNull(periodo);

        return proceso switch
        {
            ProcesoCambioEstado.Apertura => periodo.InicioMatricula,
            ProcesoCambioEstado.Cierre => periodo.FinMatricula,
            ProcesoCambioEstado.Inicio => periodo.InicioClases,
            ProcesoCambioEstado.Finalizacion => periodo.FinClases,
            _ => throw UnknownProceso(proceso)
        };
    }

    /// <summary>
    /// Aviso si todavía no llegó la fecha del proceso (y, en la apertura, si la matrícula ya terminó); null si no hay.
    /// No bloquea: el administrador decide.
    /// </summary>
    public static string? Aviso(ProcesoCambioEstado proceso, Periodo periodo, DateOnly hoy)
    {
        ArgumentNullException.ThrowIfNull(periodo);

        return proceso switch
        {
            ProcesoCambioEstado.Apertura when hoy < periodo.InicioMatricula =>
                $"La matrícula del periodo {periodo.Nombre} empieza el {periodo.InicioMatricula:dd/MM/yyyy}: "
                + "hasta entonces los estudiantes no pueden matricularse en los grupos abiertos.",
            ProcesoCambioEstado.Apertura when hoy > periodo.FinMatricula =>
                $"La matrícula del periodo {periodo.Nombre} terminó el {periodo.FinMatricula:dd/MM/yyyy}: "
                + "solo un administrador podrá matricular en los grupos abiertos.",
            // La matrícula incluye su último día (Periodo.IsInMatriculaRange).
            ProcesoCambioEstado.Cierre when hoy <= periodo.FinMatricula =>
                $"La matrícula del periodo {periodo.Nombre} termina el {periodo.FinMatricula:dd/MM/yyyy}: "
                + "los estudiantes todavía pueden matricularse.",
            ProcesoCambioEstado.Inicio when hoy < periodo.InicioClases =>
                $"Las clases del periodo {periodo.Nombre} empiezan el {periodo.InicioClases:dd/MM/yyyy}.",
            ProcesoCambioEstado.Finalizacion when hoy < periodo.FinClases =>
                $"Las clases del periodo {periodo.Nombre} terminan el {periodo.FinClases:dd/MM/yyyy}.",
            ProcesoCambioEstado.Apertura or ProcesoCambioEstado.Cierre or ProcesoCambioEstado.Inicio
                or ProcesoCambioEstado.Finalizacion => null,
            _ => throw UnknownProceso(proceso)
        };
    }

    /// <summary>
    /// Qué le pasa a un grupo. Recibe valores simples para que la vista previa (que proyecta) y la ejecución (que
    /// carga entidades) usen la misma regla. <paramref name="cuposOcupados"/> son las matrículas activas.
    /// </summary>
    public static CambioEstadoDecision Classify(
        ProcesoCambioEstado proceso, EstadoGrupo estado, bool tieneHorarios, int cuposOcupados)
    {
        if (estado != Origen(proceso))
        {
            return CambioEstadoDecision.SkipEstado;
        }

        // RF-47: abrir exige al menos un bloque de horario.
        if (proceso == ProcesoCambioEstado.Apertura && !tieneHorarios)
        {
            return CambioEstadoDecision.ExcludeWithoutHorarios;
        }

        // Al iniciar las clases, un grupo sin matrículas se cancela (decisión del usuario en la spec).
        if (proceso == ProcesoCambioEstado.Inicio && cuposOcupados == 0)
        {
            return CambioEstadoDecision.Cancel;
        }

        return CambioEstadoDecision.Change;
    }

    /// <summary>Por qué un grupo no cambia. Solo para las decisiones que no cambian el grupo.</summary>
    public static string Motivo(CambioEstadoDecision decision, ProcesoCambioEstado proceso) => decision switch
    {
        CambioEstadoDecision.ExcludeWithoutHorarios => WithoutHorariosMotivo,
        CambioEstadoDecision.SkipEstado => $"El grupo ya no está en estado {Origen(proceso)}.",
        _ => throw new ArgumentOutOfRangeException(
            nameof(decision), decision, "Solo los grupos que no cambian tienen un motivo.")
    };

    private static ArgumentOutOfRangeException UnknownProceso(ProcesoCambioEstado proceso) =>
        new(nameof(proceso), proceso, "Proceso de cambio de estado desconocido.");
}
