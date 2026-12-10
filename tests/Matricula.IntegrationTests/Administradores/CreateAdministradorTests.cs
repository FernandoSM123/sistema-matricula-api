using System.Net;

using Matricula.Application.Administradores;
using Matricula.Application.Auth;
using Matricula.Domain.Entities;
using Matricula.Domain.Enums;
using Matricula.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Matricula.IntegrationTests.Administradores;

/// <summary>
/// <c>POST /api/v1/administradores</c>: crea un administrador con una cuenta de temporal de 72 horas (RF-04, RF-05).
/// Puede llamarlo: Administrador. Reglas: RN-13, RN-22, RN-23, RN-39, RN-42, RN-48.
/// Spec: <c>specs/SPEC-acceso.md</c>. Matriz: sección B, fila 10.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class CreateAdministradorTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "POST /api/v1/administradores";
    private const string Administradores = "/api/v1/administradores";

    private static CreateAdministradorRequest Valid(string cedula = "1-0101-0101", string correo = "nuevo@pruebas.local") =>
        new(cedula, "Marta", "Solís Vega", "8888-0101", correo);

    /// <summary>
    /// Datos personales inválidos, compartidos con <c>UpdateAdministradorTests</c>: cédula, nombre, apellidos,
    /// teléfono y correo, con el campo que debe aparecer en <c>errors</c>.
    /// </summary>
    public static TheoryData<string, string, string, string, string, string> InvalidDatos => new()
    {
        { "", "Marta", "Solís", "88880101", "m@pruebas.local", "Cedula" },                       // sin cédula
        { "1 0101 0101", "Marta", "Solís", "88880101", "m@pruebas.local", "Cedula" },            // espacios en la cédula
        { new string('1', 21), "Marta", "Solís", "88880101", "m@pruebas.local", "Cedula" },      // cédula de 21 caracteres
        { "1-0101-0101", "", "Solís", "88880101", "m@pruebas.local", "Nombre" },                 // sin nombre
        { "1-0101-0101", new string('a', 101), "Solís", "88880101", "m@pruebas.local", "Nombre" }, // nombre de 101
        { "1-0101-0101", "Marta", "", "88880101", "m@pruebas.local", "Apellidos" },              // sin apellidos
        { "1-0101-0101", "Marta", "Solís", "8888", "m@pruebas.local", "Telefono" },              // teléfono corto
        { "1-0101-0101", "Marta", "Solís", "8888-ABCD", "m@pruebas.local", "Telefono" },         // letras en el teléfono
        { "1-0101-0101", "Marta", "Solís", "88880101", "", "Correo" },                           // sin correo
        { "1-0101-0101", "Marta", "Solís", "88880101", "no-es-un-correo", "Correo" },            // sin formato de correo
    };

    [Fact(DisplayName = "Crea el administrador con su cuenta, envía la temporal y responde 201 sin ella (RN-22, RN-23)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    [Trait(TestTraits.Rule, "RF-04")]
    [Trait(TestTraits.Rule, "RN-22")]
    public async Task Create_Valid_Returns201AndSendsTemporaryPassword()
    {
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.PostJsonAsync(Administradores, Valid());

        var creado = await response.ReadAsAsync<AdministradorCreatedResponse>(HttpStatusCode.Created);
        Assert.True(creado.CorreoEnviado);
        Assert.Equal("nuevo@pruebas.local", creado.Administrador.Correo);
        Assert.True(creado.Administrador.Activo);
        // La temporal solo viaja por correo, nunca en la respuesta.
        var temporal = Email.LastTemporaryPasswordFor("nuevo@pruebas.local");
        Assert.DoesNotContain(temporal, await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        // El Location lleva al detalle.
        await (await admin.Client.GetAsync(response.Headers.Location)).ShouldBeAsync(HttpStatusCode.OK);
        // Con la temporal ingresa con el cambio pendiente.
        var token = await (await Auth.Anonymous().PostJsonAsync("/api/v1/auth/login", new LoginRequest("nuevo@pruebas.local", temporal)))
            .ReadAsAsync<TokenResponse>();
        Assert.True(token.DebeCambiarContrasena);
        Assert.Equal(Rol.Administrador, token.Rol);
    }

    [Fact(DisplayName = "La creación queda en la auditoría con el administrador que la hizo (RN-42)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.SideEffect)]
    [Trait(TestTraits.Rule, "RN-42")]
    public async Task Create_Valid_IsAudited()
    {
        var admin = await Auth.AsAdministradorAsync();

        var creado = await (await admin.Client.PostJsonAsync(Administradores, Valid())).ReadAsAsync<AdministradorCreatedResponse>(HttpStatusCode.Created);

        var registro = await Db.QueryAsync(db => db.Set<RegistroAuditoria>()
            .SingleAsync(r => r.Entidad == nameof(Administrador) && r.EntidadId == creado.Administrador.Id));
        Assert.Equal(AccionAuditoria.Creacion, registro.Accion);
        Assert.Equal(admin.UsuarioId, registro.UsuarioId);
    }

    [Theory(DisplayName = "Un dato personal inválido responde 400")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Validation)]
    [MemberData(nameof(InvalidDatos))]
    public async Task Create_InvalidField_Returns400(string cedula, string nombre, string apellidos, string telefono, string correo, string campo)
    {
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.PostJsonAsync(Administradores, new CreateAdministradorRequest(cedula, nombre, apellidos, telefono, correo));

        await ProblemDetailsAssertions.AssertValidationAsync(response, campo);
    }

    [Fact(DisplayName = "Una cédula de otro administrador activo responde 409 (RN-13)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-13")]
    public async Task Create_DuplicateCedula_Returns409()
    {
        var existente = await Data.CreateAdministradorAsync(cedula: "1-0101-0101");
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.PostJsonAsync(Administradores, Valid(cedula: existente.Cedula));

        await ProblemDetailsAssertions.AssertCodeAsync(response, HttpStatusCode.Conflict, "RN-13");
    }

    [Fact(DisplayName = "Un correo de cualquier cuenta, aunque sea de otro rol, responde 409 (RN-13)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-13")]
    public async Task Create_DuplicateCorreo_Returns409()
    {
        // El correo identifica la cuenta, así que no se repite entre roles; se compara sin mayúsculas.
        var estudiante = await Data.CreateEstudianteAsync();
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.PostJsonAsync(Administradores, Valid(correo: estudiante.Usuario.Correo.ToUpperInvariant()));

        await ProblemDetailsAssertions.AssertCodeAsync(response, HttpStatusCode.Conflict, "RN-13");
        Assert.Empty(Email.Sent);
    }

    [Fact(DisplayName = "La cédula de un administrador inactivo responde 409 con su cuenta para reactivarla (RN-39)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-39")]
    public async Task Create_CedulaOfInactive_Returns409WithUsuarioId()
    {
        var inactivo = await Data.CreateAdministradorAsync(activo: false, cedula: "1-0101-0101");
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.PostJsonAsync(Administradores, Valid(cedula: inactivo.Cedula));

        // La respuesta lleva el usuarioId para que el cliente ofrezca reactivar en lugar de crear.
        var problem = await ProblemDetailsAssertions.AssertCodeAsync(response, HttpStatusCode.Conflict, "RN-39");
        Assert.Equal(inactivo.UsuarioId, problem.GetProperty("usuarioId").GetInt32());
    }

    [Fact(DisplayName = "Con el correo fallando crea la cuenta, responde correoEnviado = false y registra el error (RN-48)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.SideEffect)]
    [Trait(TestTraits.Rule, "RN-48")]
    public async Task Create_EmailFails_CreatesAccountAndRecordsError()
    {
        var admin = await Auth.AsAdministradorAsync();
        Email.FailAll = true;

        var creado = await (await admin.Client.PostJsonAsync(Administradores, Valid())).ReadAsAsync<AdministradorCreatedResponse>(HttpStatusCode.Created);

        // La falla del correo no deshace la creación; el administrador puede reenviar la temporal después.
        Assert.False(creado.CorreoEnviado);
        Assert.True(await Db.QueryAsync(db => db.Usuarios.AnyAsync(u => u.Correo == "nuevo@pruebas.local")));
        Assert.Equal(OrigenError.Correo, (await Db.QueryAsync(db => db.Set<RegistroError>().SingleAsync())).Origen);
    }
}
