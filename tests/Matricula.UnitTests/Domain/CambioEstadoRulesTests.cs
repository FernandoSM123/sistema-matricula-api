using Matricula.Domain.Entities;
using Matricula.Domain.Enums;
using Matricula.Domain.Rules;

namespace Matricula.UnitTests.Domain;

public class CambioEstadoRulesTests
{
    // Matrícula del 10/01 al 10/02, clases del 01/02 al 30/06.
    private static readonly Periodo Periodo = new(
        "2027 - I ciclo",
        inicioClases: new DateOnly(2027, 2, 1),
        finClases: new DateOnly(2027, 6, 30),
        inicioMatricula: new DateOnly(2027, 1, 10),
        finMatricula: new DateOnly(2027, 2, 10),
        fechaLimiteRetiro: new DateOnly(2027, 3, 15));

    private static readonly ProcesoCambioEstado[] Procesos = Enum.GetValues<ProcesoCambioEstado>();

    [Theory(DisplayName = "Cada proceso avanza un solo paso del flujo de RF-47")]
    [InlineData(ProcesoCambioEstado.Apertura, EstadoGrupo.Planificado, EstadoGrupo.Abierto)]
    [InlineData(ProcesoCambioEstado.Cierre, EstadoGrupo.Abierto, EstadoGrupo.Cerrado)]
    [InlineData(ProcesoCambioEstado.Inicio, EstadoGrupo.Cerrado, EstadoGrupo.EnCurso)]
    [InlineData(ProcesoCambioEstado.Finalizacion, EstadoGrupo.EnCurso, EstadoGrupo.Finalizado)]
    public void OrigenDestino_EachProceso_OneStep(
        ProcesoCambioEstado proceso, EstadoGrupo origen, EstadoGrupo destino)
    {
        Assert.Equal(origen, CambioEstadoRules.Origen(proceso));
        Assert.Equal(destino, CambioEstadoRules.Destino(proceso));
    }

    [Fact(DisplayName = "Un proceso desconocido se rechaza")]
    public void Origen_UnknownProceso_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => CambioEstadoRules.Origen((ProcesoCambioEstado)99));
        Assert.Throws<ArgumentOutOfRangeException>(() => CambioEstadoRules.Destino((ProcesoCambioEstado)99));
    }

    [Theory(DisplayName = "La fecha de referencia es la del periodo que marca cada proceso")]
    [InlineData(ProcesoCambioEstado.Apertura, 2027, 1, 10)]
    [InlineData(ProcesoCambioEstado.Cierre, 2027, 2, 10)]
    [InlineData(ProcesoCambioEstado.Inicio, 2027, 2, 1)]
    [InlineData(ProcesoCambioEstado.Finalizacion, 2027, 6, 30)]
    public void FechaReferencia_EachProceso_PeriodoDate(ProcesoCambioEstado proceso, int anio, int mes, int dia)
    {
        Assert.Equal(new DateOnly(anio, mes, dia), CambioEstadoRules.FechaReferencia(proceso, Periodo));
    }

    [Theory(DisplayName = "La apertura avisa antes de la matrícula y después de que terminó, no durante")]
    [InlineData(2027, 1, 9, true)]
    [InlineData(2027, 1, 10, false)]
    [InlineData(2027, 2, 10, false)]
    [InlineData(2027, 2, 11, true)]
    public void Aviso_Apertura_OnlyOutsideMatricula(int anio, int mes, int dia, bool conAviso)
    {
        AssertAviso(ProcesoCambioEstado.Apertura, new DateOnly(anio, mes, dia), conAviso);
    }

    [Theory(DisplayName = "El cierre avisa mientras la matrícula sigue abierta, incluido su último día")]
    [InlineData(2027, 1, 20, true)]
    [InlineData(2027, 2, 10, true)]
    [InlineData(2027, 2, 11, false)]
    public void Aviso_Cierre_WhileMatriculaOpen(int anio, int mes, int dia, bool conAviso)
    {
        AssertAviso(ProcesoCambioEstado.Cierre, new DateOnly(anio, mes, dia), conAviso);
    }

    [Theory(DisplayName = "El inicio avisa antes de que empiecen las clases")]
    [InlineData(2027, 1, 31, true)]
    [InlineData(2027, 2, 1, false)]
    [InlineData(2027, 3, 1, false)]
    public void Aviso_Inicio_BeforeClases(int anio, int mes, int dia, bool conAviso)
    {
        AssertAviso(ProcesoCambioEstado.Inicio, new DateOnly(anio, mes, dia), conAviso);
    }

    [Theory(DisplayName = "La finalización avisa antes del último día de clases")]
    [InlineData(2027, 6, 29, true)]
    [InlineData(2027, 6, 30, false)]
    [InlineData(2027, 7, 1, false)]
    public void Aviso_Finalizacion_BeforeClasesEnd(int anio, int mes, int dia, bool conAviso)
    {
        AssertAviso(ProcesoCambioEstado.Finalizacion, new DateOnly(anio, mes, dia), conAviso);
    }

    [Fact(DisplayName = "El aviso nombra el periodo y la fecha")]
    public void Aviso_Inicio_NamesPeriodoAndDate()
    {
        var aviso = CambioEstadoRules.Aviso(ProcesoCambioEstado.Inicio, Periodo, new DateOnly(2027, 1, 20));

        Assert.NotNull(aviso);
        Assert.Contains(Periodo.Nombre, aviso, StringComparison.Ordinal);
        Assert.Contains("01/02/2027", aviso, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "Un grupo que no está en el estado de origen se omite, en los cuatro procesos")]
    public void Classify_OtherEstado_SkipEstado()
    {
        foreach (var proceso in Procesos)
        {
            var origen = CambioEstadoRules.Origen(proceso);
            foreach (var estado in Enum.GetValues<EstadoGrupo>().Where(e => e != origen))
            {
                Assert.Equal(
                    CambioEstadoDecision.SkipEstado,
                    CambioEstadoRules.Classify(proceso, estado, tieneHorarios: true, cuposOcupados: 5));
            }
        }
    }

    [Theory(DisplayName = "La apertura excluye los grupos sin horarios (RF-47)")]
    [InlineData(false, CambioEstadoDecision.ExcludeWithoutHorarios)]
    [InlineData(true, CambioEstadoDecision.Change)]
    public void Classify_Apertura_ByHorarios(bool tieneHorarios, CambioEstadoDecision esperada)
    {
        Assert.Equal(
            esperada,
            CambioEstadoRules.Classify(ProcesoCambioEstado.Apertura, EstadoGrupo.Planificado, tieneHorarios, 0));
    }

    [Theory(DisplayName = "Al iniciar, un grupo sin matrículas se cancela y uno con matrículas pasa a En curso")]
    [InlineData(0, CambioEstadoDecision.Cancel)]
    [InlineData(1, CambioEstadoDecision.Change)]
    public void Classify_Inicio_ByCuposOcupados(int cuposOcupados, CambioEstadoDecision esperada)
    {
        Assert.Equal(
            esperada,
            CambioEstadoRules.Classify(ProcesoCambioEstado.Inicio, EstadoGrupo.Cerrado, true, cuposOcupados));
    }

    [Theory(DisplayName = "Solo el inicio cancela: el cierre y la finalización cambian aunque no haya matrículas")]
    [InlineData(ProcesoCambioEstado.Cierre, EstadoGrupo.Abierto)]
    [InlineData(ProcesoCambioEstado.Finalizacion, EstadoGrupo.EnCurso)]
    public void Classify_CierreOrFinalizacionWithoutMatriculas_Change(ProcesoCambioEstado proceso, EstadoGrupo origen)
    {
        Assert.Equal(CambioEstadoDecision.Change, CambioEstadoRules.Classify(proceso, origen, true, 0));
    }

    [Fact(DisplayName = "Solo la apertura mira los horarios")]
    public void Classify_NotApertura_IgnoresHorarios()
    {
        Assert.Equal(
            CambioEstadoDecision.Change,
            CambioEstadoRules.Classify(ProcesoCambioEstado.Cierre, EstadoGrupo.Abierto, tieneHorarios: false, 3));
    }

    [Fact(DisplayName = "El motivo de un grupo omitido nombra el estado de origen del proceso")]
    public void Motivo_SkipEstado_NamesOrigen()
    {
        Assert.Equal(
            "El grupo ya no está en estado Cerrado.",
            CambioEstadoRules.Motivo(CambioEstadoDecision.SkipEstado, ProcesoCambioEstado.Inicio));
        Assert.Equal(
            CambioEstadoRules.WithoutHorariosMotivo,
            CambioEstadoRules.Motivo(CambioEstadoDecision.ExcludeWithoutHorarios, ProcesoCambioEstado.Apertura));
    }

    [Theory(DisplayName = "Un grupo que cambia o se cancela no tiene motivo")]
    [InlineData(CambioEstadoDecision.Change)]
    [InlineData(CambioEstadoDecision.Cancel)]
    public void Motivo_ChangeOrCancel_Throws(CambioEstadoDecision decision)
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => CambioEstadoRules.Motivo(decision, ProcesoCambioEstado.Inicio));
    }

    private static void AssertAviso(ProcesoCambioEstado proceso, DateOnly hoy, bool conAviso)
    {
        var aviso = CambioEstadoRules.Aviso(proceso, Periodo, hoy);

        if (conAviso)
        {
            Assert.False(string.IsNullOrWhiteSpace(aviso));
        }
        else
        {
            Assert.Null(aviso);
        }
    }
}
