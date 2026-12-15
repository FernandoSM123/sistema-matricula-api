using System.Net;

using Matricula.Application.Abstractions;
using Matricula.Application.Estudiantes;
using Matricula.Domain.Entities;
using Matricula.Domain.Enums;
using Matricula.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Matricula.IntegrationTests.Errores;

/// <summary>
/// Registro de errores (RF-58, RN-47, RN-48): un correo que no se pudo enviar deja un <c>registro_error</c> con origen
/// <c>Correo</c> y el destinatario, nunca el contenido del correo, y la respuesta de la API no cambia. Un error no
/// controlado responde 500 genérico y deja un registro con origen <c>Peticion</c>, sin el query string.
/// Spec: <c>specs/SPEC-09-errores.md</c>. Matriz: sección C, "Registro de errores".
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class ErrorRecordingTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "EmailDispatcher";

    [Fact(DisplayName = "Un correo fallido deja un registro con origen Correo y el destinatario, sin el contenido del correo (RN-47), y la API responde igual (RN-48)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.SideEffect)]
    [Trait(TestTraits.Rule, "RN-47")]
    [Trait(TestTraits.Rule, "RN-48")]
    public async Task FailedEmail_RecordsErrorWithoutContent()
    {
        var admin = await Auth.AsAdministradorAsync();
        Email.FailAll = true;

        var response = await admin.Client.PostJsonAsync("/api/v1/estudiantes",
            new CreateEstudianteRequest("CED-ERR", "Elsa", "Errores", "8888-1111", "elsa@pruebas.local", null, null));

        var creado = await response.ReadAsAsync<EstudianteCreatedResponse>(HttpStatusCode.Created);
        Assert.False(creado.CorreoEnviado);
        Assert.False(creado.TopeCorreoAlcanzado);
        var error = await Db.QueryAsync(db => db.Set<RegistroError>().SingleAsync());
        Assert.Equal(OrigenError.Correo, error.Origen);
        Assert.Contains("elsa@pruebas.local", error.Descripcion, StringComparison.Ordinal);
        // El correo que se intentó enviar lleva la temporal: ninguna columna del registro la contiene, ni el HTML.
        var cuerpo = Assert.Single(Email.Failed).HtmlBody;
        var temporal = System.Text.RegularExpressions.Regex.Match(cuerpo, "temporal es: <strong>(?<t>[^<]+)</strong>").Groups["t"].Value;
        Assert.NotEmpty(temporal);
        foreach (var columna in new[] { error.Descripcion, error.Mensaje, error.Detalle, error.TipoExcepcion, error.Ruta ?? "" })
        {
            Assert.DoesNotContain(System.Net.WebUtility.HtmlDecode(temporal), columna, StringComparison.Ordinal);
            Assert.DoesNotContain("<strong>", columna, StringComparison.Ordinal);
        }
    }

    [Fact(DisplayName = "Un error no controlado responde 500 genérico y deja un registro con origen Peticion, método y ruta sin el query string (RN-47, RN-48)")]
    [Trait(TestTraits.Endpoint, "GlobalExceptionHandler")]
    [Trait(TestTraits.Case, TestCases.SideEffect)]
    [Trait(TestTraits.Rule, "RN-47")]
    [Trait(TestTraits.Rule, "RN-48")]
    public async Task UnexpectedError_Returns500AndRecordsWithoutQuery()
    {
        // Una API aparte, con el reloj local que falla: GET /periodos/vigente lo usa y es anónimo.
        await using var conFallo = Factory.WithWebHostBuilder(b => b.ConfigureTestServices(services =>
        {
            services.RemoveAll<ILocalClock>();
            services.AddSingleton<ILocalClock, FailingLocalClock>();
        }));
        using var client = conFallo.CreateClient();

        var response = await client.GetAsync(new Uri("/api/v1/periodos/vigente?token=secreto-de-query", UriKind.Relative));

        var problem = await ProblemDetailsAssertions.AssertProblemAsync(response, HttpStatusCode.InternalServerError);
        Assert.DoesNotContain(FailingLocalClock.Mensaje, problem.GetRawText(), StringComparison.Ordinal);
        var error = await Db.QueryAsync(db => db.Set<RegistroError>().SingleAsync());
        Assert.Equal((OrigenError.Peticion, "GET", "/api/v1/periodos/vigente", FailingLocalClock.Mensaje, typeof(InvalidOperationException).FullName),
            (error.Origen, error.Metodo, error.Ruta, error.Mensaje, error.TipoExcepcion));
        // La respuesta trae el traceId W3C completo; el registro guarda sus 32 caracteres.
        Assert.Contains($"-{error.TraceId}-", problem.GetProperty("traceId").GetString(), StringComparison.Ordinal);
        foreach (var columna in new[] { error.Descripcion, error.Mensaje, error.Detalle, error.Ruta! })
        {
            Assert.DoesNotContain("secreto-de-query", columna, StringComparison.Ordinal);
        }
    }

    private sealed class FailingLocalClock : ILocalClock
    {
        public const string Mensaje = "Fallo provocado por la prueba";

        public DateOnly Today() => throw new InvalidOperationException(Mensaje);

        public (DateTimeOffset? Inicio, DateTimeOffset? Fin) ToUtcRange(DateOnly? desde, DateOnly? hasta) => throw new InvalidOperationException(Mensaje);
    }
}
