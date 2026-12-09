namespace Matricula.Domain.Rules;

/// <summary>Qué le pasa a un grupo en un proceso de cambio de estado (RF-61). Interno: no sale en el JSON.</summary>
public enum CambioEstadoDecision
{
    /// <summary>Pasa al estado destino del proceso.</summary>
    Change,

    /// <summary>Se cancela: solo en el inicio, sin matrículas activas.</summary>
    Cancel,

    /// <summary>Está en el estado de origen pero no puede cambiar: en la apertura, sin horarios.</summary>
    ExcludeWithoutHorarios,

    /// <summary>No está en el estado de origen del proceso.</summary>
    SkipEstado
}
