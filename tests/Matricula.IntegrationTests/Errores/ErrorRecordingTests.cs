using System.Net;

using Matricula.Application.Estudiantes;
using Matricula.Domain.Entities;
using Matricula.Domain.Enums;
using Matricula.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Matricula.IntegrationTests.Errores;

/// <summary>
/// Registro de errores de un correo que no se pudo enviar (RF-58, RN-47, RN-48): queda un <c>registro_error</c> con
/// origen <c>Correo</c> y el destinatario, nunca el contenido del correo, y la respuesta de la API no cambia.
/// Spec: <c>specs/SPEC-registro-errores.md</c>. Matriz: sección C, "Registro de errores".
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
}
