using System.Net;
using System.Text.Json;

using Matricula.Application.Matriculas;
using Matricula.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Matricula.IntegrationTests.Matriculas;

/// <summary>
/// Dos matrículas simultáneas por el último cupo de un grupo (RF-51, supuesto 6 de la spec de matrículas): el token de
/// concurrencia del grupo (<c>xmin</c>) deja pasar solo una. Matriz: sección B, fila 73.
/// </summary>
/// <remarks>
/// Según cómo se ordenen las dos peticiones, la perdedora responde <c>409 CONCURRENCIA</c> (las dos leyeron el grupo con
/// un cupo libre) o <c>409 RN-03</c> (leyó el grupo ya lleno). Las dos son correctas; lo que no puede pasar es que entren
/// las dos. Se repite en varias rondas para que el choque real ocurra con más probabilidad.
/// </remarks>
[Collection(IntegrationTestCollection.Name)]
public class CupoConcurrencyTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "POST /api/v1/matriculas";
    private const int Rondas = 8;
    private static readonly string[] CodigosPerdedora = ["CONCURRENCIA", "RN-03"];

    [Fact(DisplayName = "Dos matrículas simultáneas por el último cupo: una 201 y otra 409, y CuposOcupados igual al cupo")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "CONCURRENCIA")]
    public async Task Enroll_LastCupoConcurrently_OnlyOneSucceeds()
    {
        var admin = await Auth.AsAdministradorAsync();

        for (var ronda = 0; ronda < Rondas; ronda++)
        {
            var grupo = await Data.CreateGrupoAbiertoAsync(cupo: 1);
            var a = await Data.CreateEstudianteAsync();
            var b = await Data.CreateEstudianteAsync();

            var respuestas = await Task.WhenAll(
                admin.Client.PostJsonAsync("/api/v1/matriculas", new EnrollRequest(a.Id, grupo.Id)),
                admin.Client.PostJsonAsync("/api/v1/matriculas", new EnrollRequest(b.Id, grupo.Id)));

            Assert.Equal(1, respuestas.Count(r => r.StatusCode == HttpStatusCode.Created));
            var perdedora = Assert.Single(respuestas, r => r.StatusCode != HttpStatusCode.Created);
            Assert.Equal(HttpStatusCode.Conflict, perdedora.StatusCode);
            using var problem = JsonDocument.Parse(await perdedora.Content.ReadAsStringAsync());
            Assert.Contains(problem.RootElement.GetProperty("code").GetString(), CodigosPerdedora);
            Assert.Equal(1, await Db.CuposOcupadosAsync(grupo.Id));
            Assert.Equal(1, await Db.QueryAsync(db => db.Matriculas.CountAsync(m => m.GrupoId == grupo.Id)));
            foreach (var r in respuestas)
            {
                r.Dispose();
            }
        }
    }
}
