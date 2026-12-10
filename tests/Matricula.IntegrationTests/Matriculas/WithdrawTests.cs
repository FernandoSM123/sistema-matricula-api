using System.Net;

using Matricula.Domain.Enums;
using Matricula.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Matricula.IntegrationTests.Matriculas;

/// <summary>
/// <c>POST /api/v1/matriculas/{id}/retiro</c>: retira una matrícula con la fecha de hoy y libera el cupo (RF-52).
/// El estudiante solo retira las suyas, en un grupo Abierto y hasta la fecha límite; el administrador, sin esas
/// restricciones, salvo en grupos Finalizados o Cancelados. Pueden llamarlo: Administrador y Estudiante.
/// Reglas: RF-52, RN-10, RN-11, RN-18. Spec: <c>specs/SPEC-07-matriculas.md</c>. Matriz: sección B, fila 75.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class WithdrawTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "POST /api/v1/matriculas/{id}/retiro";

    private static string Path(int id) => $"/api/v1/matriculas/{id}/retiro";

    [Fact(DisplayName = "El estudiante retira su matrícula: queda Retirada hoy, con motivo RetiroVoluntario, y libera el cupo")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    [Trait(TestTraits.Rule, "RF-52")]
    public async Task Withdraw_Estudiante_Returns204()
    {
        var estudiante = await Auth.AsEstudianteAsync();
        var grupo = await Data.CreateGrupoAbiertoAsync();
        var matricula = await Data.CreateMatriculaAsync(estudiante.PersonaId, grupo);

        await (await estudiante.Client.PostJsonAsync(Path(matricula.Id), null)).ShouldBeAsync(HttpStatusCode.NoContent);

        var guardada = await Db.QueryAsync(db => db.Matriculas.SingleAsync(m => m.Id == matricula.Id));
        Assert.Equal((EstadoMatricula.Retirada, (DateOnly?)Data.Today, (MotivoRetiro?)MotivoRetiro.RetiroVoluntario),
            (guardada.Estado, guardada.FechaRetiro, guardada.MotivoRetiro));
        Assert.Equal(0, await Db.CuposOcupadosAsync(grupo.Id));
    }

    [Theory(DisplayName = "El administrador retira en un grupo no Abierto y pasada la fecha límite")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    [InlineData(EstadoGrupo.Cerrado)]
    [InlineData(EstadoGrupo.EnCurso)]
    public async Task Withdraw_Administrador_IgnoresEstadoAndFecha(EstadoGrupo estado)
    {
        // La fecha límite de retiro fue hace 5 días.
        var periodo = await Data.CreatePeriodoAsync(inicioMatricula: -40, finMatricula: -30, inicioClases: -29, finClases: 60, limiteRetiro: -5);
        var grupo = await Data.CreateGrupoAsync(estado, periodoId: periodo.Id);
        var matricula = await Data.CreateMatriculaAsync(await Data.CreateEstudianteAsync(), grupo);
        var admin = await Auth.AsAdministradorAsync();

        await (await admin.Client.PostJsonAsync(Path(matricula.Id), null)).ShouldBeAsync(HttpStatusCode.NoContent);
        Assert.Equal(0, await Db.CuposOcupadosAsync(grupo.Id));
    }

    [Theory(DisplayName = "El estudiante retira hasta la fecha límite, incluida; después responde 409 (RN-10)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-10")]
    [InlineData(30, true)]    // con el reloj: el día de la fecha límite
    [InlineData(31, false)]   // con el reloj: el día siguiente
    public async Task Withdraw_Estudiante_FechaLimite(int diasAdelante, bool permitido)
    {
        // Fecha límite de retiro: dentro de 30 días.
        var estudiante = await Auth.AsEstudianteAsync();
        var periodo = await Data.CreatePeriodoAsync(limiteRetiro: 30);
        var matricula = await Data.CreateMatriculaAsync(estudiante.PersonaId, await Data.CreateGrupoAbiertoAsync(periodoId: periodo.Id));
        Clock.Advance(TimeSpan.FromDays(diasAdelante));

        var response = await estudiante.Client.PostJsonAsync(Path(matricula.Id), null);

        if (permitido)
        {
            await response.ShouldBeAsync(HttpStatusCode.NoContent);
        }
        else
        {
            await ProblemDetailsAssertions.AssertCodeAsync(response, HttpStatusCode.Conflict, "RN-10");
        }
    }

    [Theory(DisplayName = "El estudiante no retira en un grupo que no está Abierto; nadie retira en uno Finalizado o Cancelado (RN-11)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-11")]
    [InlineData(EstadoGrupo.Cerrado, false)]
    [InlineData(EstadoGrupo.Finalizado, false)]
    [InlineData(EstadoGrupo.Finalizado, true)]
    [InlineData(EstadoGrupo.Cancelado, true)]
    public async Task Withdraw_GrupoNotOpen_Returns409(EstadoGrupo estado, bool comoAdministrador)
    {
        var estudiante = await Auth.AsEstudianteAsync();
        var matricula = await Data.CreateMatriculaAsync(estudiante.PersonaId, await Data.CreateGrupoAsync(estado));
        var cliente = comoAdministrador ? (await Auth.AsAdministradorAsync()).Client : estudiante.Client;

        await ProblemDetailsAssertions.AssertCodeAsync(await cliente.PostJsonAsync(Path(matricula.Id), null), HttpStatusCode.Conflict, "RN-11");
    }

    [Fact(DisplayName = "Una matrícula ya retirada responde 409 (RF-52)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RF-52")]
    public async Task Withdraw_AlreadyWithdrawn_Returns409()
    {
        var matricula = await Data.CreateMatriculaAsync(await Data.CreateEstudianteAsync(), await Data.CreateGrupoAbiertoAsync());
        await Data.WithdrawMatriculaAsync(matricula);
        var admin = await Auth.AsAdministradorAsync();

        await ProblemDetailsAssertions.AssertCodeAsync(await admin.Client.PostJsonAsync(Path(matricula.Id), null), HttpStatusCode.Conflict, "RF-52");
    }

    [Fact(DisplayName = "El estudiante no retira la matrícula de otro (RN-18)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Forbidden)]
    [Trait(TestTraits.Rule, "RN-18")]
    public async Task Withdraw_OtherEstudiante_Returns403()
    {
        var estudiante = await Auth.AsEstudianteAsync();
        var grupo = await Data.CreateGrupoAbiertoAsync();
        var ajena = await Data.CreateMatriculaAsync(await Data.CreateEstudianteAsync(), grupo);

        await ProblemDetailsAssertions.AssertCodeAsync(await estudiante.Client.PostJsonAsync(Path(ajena.Id), null), HttpStatusCode.Forbidden, "RN-18");
        Assert.Equal(1, await Db.CuposOcupadosAsync(grupo.Id));
    }

    [Fact(DisplayName = "Una matrícula inexistente responde 404")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.NotFound)]
    public async Task Withdraw_Unknown_Returns404()
    {
        var admin = await Auth.AsAdministradorAsync();

        await ProblemDetailsAssertions.AssertProblemAsync(await admin.Client.PostJsonAsync(Path(999999), null), HttpStatusCode.NotFound);
    }
}
