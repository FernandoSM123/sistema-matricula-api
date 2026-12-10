using System.Net;

using Matricula.Domain.Enums;
using Matricula.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Matricula.IntegrationTests.Fundacion;

/// <summary>
/// Los helpers que usan todas las pruebas (<see cref="TestDataBuilder"/> y <see cref="TestAuth"/>) preparan lo que
/// prometen. Si uno falla aquí, las pruebas de los endpoints fallarían por la preparación y no por la API.
/// Matriz: sección C, fila "Infraestructura de pruebas".
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class TestHelpersTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    [Theory(DisplayName = "El builder deja un grupo en cualquier estado del flujo (RF-47)")]
    [Trait(TestTraits.Case, TestCases.Infrastructure)]
    [InlineData(EstadoGrupo.Planificado)]
    [InlineData(EstadoGrupo.Abierto)]
    [InlineData(EstadoGrupo.Cerrado)]
    [InlineData(EstadoGrupo.EnCurso)]
    [InlineData(EstadoGrupo.Finalizado)]
    [InlineData(EstadoGrupo.Cancelado)]
    public async Task CreateGrupo_AnyEstado_IsSavedInThatEstado(EstadoGrupo estado)
    {
        var grupo = await Data.CreateGrupoAsync(estado);

        var guardado = await Db.QueryAsync(db => db.Grupos.Include(g => g.Horarios).SingleAsync(g => g.Id == grupo.Id));
        Assert.Equal(estado, guardado.Estado);
        Assert.Single(guardado.Horarios);
    }

    [Fact(DisplayName = "El builder matricula ocupando un cupo del grupo")]
    [Trait(TestTraits.Case, TestCases.Infrastructure)]
    public async Task CreateMatricula_OpenGrupo_TakesOneCupo()
    {
        var grupo = await Data.CreateGrupoAbiertoAsync(cupo: 2);

        await Data.CreateMatriculaAsync(await Data.CreateEstudianteAsync(), grupo);

        Assert.Equal(1, await Db.CuposOcupadosAsync(grupo.Id));
    }

    [Fact(DisplayName = "El periodo por defecto tiene la matrícula abierta hoy")]
    [Trait(TestTraits.Case, TestCases.Infrastructure)]
    public async Task CreatePeriodo_Defaults_EnrollmentOpenToday()
    {
        var periodo = await Data.CreatePeriodoAsync();

        Assert.InRange(Data.Today, periodo.InicioMatricula, periodo.FinMatricula);
        Assert.True(periodo.FechaLimiteRetiro >= Data.Today);
    }

    [Fact(DisplayName = "Las cuentas de cada rol inician sesión y ven su perfil")]
    [Trait(TestTraits.Case, TestCases.Infrastructure)]
    public async Task Auth_EachRole_CanReadProfile()
    {
        var me = new Uri("/api/v1/me", UriKind.Relative);

        foreach (var cuenta in new[] { await Auth.AsAdministradorAsync(), await Auth.AsProfesorAsync(), await Auth.AsEstudianteAsync() })
        {
            var response = await cuenta.Client.GetAsync(me);
            Assert.True(response.StatusCode == HttpStatusCode.OK, $"{cuenta.Correo}: {(int)response.StatusCode}");
        }

        // La misma cuenta por rol dentro de una prueba; una nueva con NewXxxAsync.
        Assert.Same(await Auth.AsEstudianteAsync(), await Auth.AsEstudianteAsync());
        Assert.NotEqual((await Auth.AsEstudianteAsync()).UsuarioId, (await Auth.NewEstudianteAsync()).UsuarioId);
    }

    [Fact(DisplayName = "Una cuenta temporal solo tiene el cambio de contraseña pendiente (RN-24)")]
    [Trait(TestTraits.Case, TestCases.Infrastructure)]
    [Trait(TestTraits.Rule, "RN-24")]
    public async Task Auth_TemporalAccount_IsBlockedWithRn24()
    {
        var temporal = await Auth.AsTemporalAsync();

        var response = await temporal.Client.GetAsync(new Uri("/api/v1/me", UriKind.Relative));

        await ProblemDetailsAssertions.AssertCodeAsync(response, HttpStatusCode.Forbidden, "RN-24");
    }
}
