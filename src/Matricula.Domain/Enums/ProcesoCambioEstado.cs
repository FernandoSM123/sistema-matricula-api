namespace Matricula.Domain.Enums;

/// <summary>
/// Procesos de cambio de estado en lote de los grupos de un periodo (RF-61). Cada uno avanza un solo paso del flujo
/// de RF-47; el administrador los ejecuta por separado.
/// </summary>
public enum ProcesoCambioEstado
{
    /// <summary>Planificado → Abierto.</summary>
    Apertura,

    /// <summary>Abierto → Cerrado.</summary>
    Cierre,

    /// <summary>Cerrado → EnCurso, o Cancelado si el grupo no tiene matrículas activas.</summary>
    Inicio,

    /// <summary>EnCurso → Finalizado.</summary>
    Finalizacion
}
