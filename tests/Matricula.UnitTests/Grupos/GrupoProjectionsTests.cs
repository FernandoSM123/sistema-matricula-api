using Matricula.Application.Grupos;
using Matricula.Domain.Enums;

namespace Matricula.UnitTests.Grupos;

public class GrupoProjectionsTests
{
    private static HorarioResponse CreateHorario(int id, DiaSemana dia, int horaInicio) =>
        new(id, dia, new TimeOnly(horaInicio, 0), new TimeOnly(horaInicio + 2, 0));

    [Fact(DisplayName = "Los bloques se ordenan de lunes a domingo, no alfabéticamente")]
    public void SortHorarios_UnorderedDays_OrdersMondayToSunday()
    {
        HorarioResponse[] horarios =
        [
            CreateHorario(1, DiaSemana.Domingo, 8),
            CreateHorario(2, DiaSemana.Jueves, 8),
            CreateHorario(3, DiaSemana.Lunes, 8),
            CreateHorario(4, DiaSemana.Sabado, 8),
            CreateHorario(5, DiaSemana.Martes, 8),
        ];

        var ordenados = GrupoProjections.SortHorarios(horarios);

        Assert.Equal(
            [DiaSemana.Lunes, DiaSemana.Martes, DiaSemana.Jueves, DiaSemana.Sabado, DiaSemana.Domingo],
            ordenados.Select(h => h.Dia));
    }

    [Fact(DisplayName = "Los bloques del mismo día se ordenan por hora de inicio")]
    public void SortHorarios_SameDay_OrdersByStartTime()
    {
        HorarioResponse[] horarios =
        [
            CreateHorario(1, DiaSemana.Martes, 18),
            CreateHorario(2, DiaSemana.Martes, 8),
            CreateHorario(3, DiaSemana.Lunes, 20),
            CreateHorario(4, DiaSemana.Martes, 13),
        ];

        var ordenados = GrupoProjections.SortHorarios(horarios);

        Assert.Equal([3, 2, 4, 1], ordenados.Select(h => h.Id));
    }

    [Fact(DisplayName = "Un grupo sin bloques devuelve una lista vacía")]
    public void SortHorarios_Empty_ReturnsEmpty()
    {
        var ordenados = GrupoProjections.SortHorarios([]);

        Assert.Empty(ordenados);
    }
}
