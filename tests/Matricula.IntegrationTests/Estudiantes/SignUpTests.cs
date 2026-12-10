using System.Net;

using Matricula.Application.Auth;
using Matricula.Application.Estudiantes;
using Matricula.Domain.Entities;
using Matricula.Domain.Enums;
using Matricula.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Matricula.IntegrationTests.Estudiantes;

/// <summary>
/// <c>POST /api/v1/estudiantes/registro</c>: registro público de un estudiante con su propia contraseña (RF-01).
/// Puede llamarlo: Anónimo. Reglas: RN-19, RN-21, RN-26, RN-45; el <c>429</c> está en <c>RateLimitTests</c>.
/// Spec: <c>specs/SPEC-03-estudiantes.md</c>. Matriz: sección B, fila 23.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class SignUpTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "POST /api/v1/estudiantes/registro";
    private const string Registro = "/api/v1/estudiantes/registro";

    private static SignUpRequest Valid(string cedula = "1-0101-0101", string correo = "nueva@pruebas.local") =>
        new(cedula, "Sofía", "Vargas", "8888-0101", correo, null, null, "MiClave2026", "MiClave2026");

    [Fact(DisplayName = "Registra al estudiante con su contraseña, que sirve para ingresar sin cambio pendiente")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    [Trait(TestTraits.Rule, "RF-01")]
    public async Task SignUp_Valid_CanLoginWithOwnPassword()
    {
        var anonimo = Auth.Anonymous();

        var respuesta = await (await anonimo.PostJsonAsync(Registro, Valid())).ReadAsAsync<MessageResponse>(HttpStatusCode.Created);

        Assert.False(string.IsNullOrWhiteSpace(respuesta.Mensaje));
        // No se envía correo: la persona ya definió su contraseña.
        Assert.Empty(Email.Sent);
        var token = await (await anonimo.PostJsonAsync("/api/v1/auth/login", new LoginRequest("nueva@pruebas.local", "MiClave2026")))
            .ReadAsAsync<TokenResponse>();
        Assert.False(token.DebeCambiarContrasena);
        Assert.Equal(Data.Today, await Db.QueryAsync(db => db.Estudiantes.Where(e => e.Cedula == "1-0101-0101").Select(e => e.FechaRegistro).SingleAsync()));
    }

    [Fact(DisplayName = "La cuenta siempre es de estudiante aunque el cuerpo traiga otro rol (RN-19)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-19")]
    public async Task SignUp_BodyWithRol_CreatesEstudiante()
    {
        // Un cliente malicioso agrega "rol": "Administrador"; el request no tiene esa propiedad y se ignora.
        var anonimo = Auth.Anonymous();
        var cuerpo = new
        {
            cedula = "1-0101-0101", nombre = "Sofía", apellidos = "Vargas", telefono = "88880101",
            correo = "nueva@pruebas.local", contrasena = "MiClave2026", confirmacion = "MiClave2026", rol = "Administrador",
        };

        await (await anonimo.PostJsonAsync(Registro, cuerpo)).ShouldBeAsync(HttpStatusCode.Created);

        Assert.Equal(Rol.Estudiante, await Db.QueryAsync(db => db.Usuarios.Where(u => u.Correo == "nueva@pruebas.local").Select(u => u.Rol).SingleAsync()));
    }

    [Fact(DisplayName = "La creación queda en la auditoría con autor Sistema (RN-45)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.SideEffect)]
    [Trait(TestTraits.Rule, "RN-45")]
    public async Task SignUp_Valid_IsAuditedAsSystem()
    {
        await (await Auth.Anonymous().PostJsonAsync(Registro, Valid())).ShouldBeAsync(HttpStatusCode.Created);

        // Sin sesión, el autor es el Sistema: sin usuario, correo ni rol.
        var registro = await Db.QueryAsync(db => db.Set<RegistroAuditoria>().SingleAsync(r => r.Entidad == nameof(Estudiante)));
        Assert.Equal(AccionAuditoria.Creacion, registro.Accion);
        Assert.Null(registro.UsuarioId);
        Assert.Null(registro.UsuarioRol);
    }

    [Theory(DisplayName = "Un dato personal inválido responde 400")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Validation)]
    [MemberData(nameof(DatosPersonalesData.Invalid), MemberType = typeof(DatosPersonalesData))]
    public async Task SignUp_InvalidDatos_Returns400(string cedula, string nombre, string apellidos, string telefono, string correo, string campo)
    {
        var response = await Auth.Anonymous().PostJsonAsync(Registro,
            new SignUpRequest(cedula, nombre, apellidos, telefono, correo, null, null, "MiClave2026", "MiClave2026"));

        await ProblemDetailsAssertions.AssertValidationAsync(response, campo);
    }

    [Theory(DisplayName = "Una contraseña que no cumple la política o una confirmación distinta responde 400 (RN-26)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Validation)]
    [Trait(TestTraits.Rule, "RN-26")]
    [InlineData("Corta1", "Corta1", "Contrasena")]                // menos de 8 caracteres
    [InlineData("sinmayuscula1", "sinmayuscula1", "Contrasena")]  // sin mayúscula
    [InlineData("SinNumeroAqui", "SinNumeroAqui", "Contrasena")]  // sin número
    [InlineData("MiClave2026", "OtraClave2026", "Confirmacion")]  // la confirmación no coincide
    public async Task SignUp_InvalidPassword_Returns400(string contrasena, string confirmacion, string campo)
    {
        var response = await Auth.Anonymous().PostJsonAsync(Registro, Valid() with { Contrasena = contrasena, Confirmacion = confirmacion });

        await ProblemDetailsAssertions.AssertValidationAsync(response, campo);
    }

    [Theory(DisplayName = "Una cédula de estudiante o un correo ya registrados responden 409 sin revelar cuál (RN-21)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-21")]
    [InlineData(true, false)]   // la cédula de un estudiante existente
    [InlineData(false, true)]   // el correo de una cuenta existente
    [InlineData(true, true)]    // los dos, de un estudiante inactivo: tampoco dice que está inactivo
    public async Task SignUp_ExistingCedulaOrCorreo_Returns409(bool mismaCedula, bool mismoCorreo)
    {
        var existente = await Data.CreateEstudianteAsync(activo: !(mismaCedula && mismoCorreo));

        var response = await Auth.Anonymous().PostJsonAsync(Registro, Valid(
            cedula: mismaCedula ? existente.Cedula : "9-9999-9999",
            correo: mismoCorreo ? existente.Usuario.Correo : "otra@pruebas.local"));

        // El mismo code y sin ids, para no dar pistas de qué dato existe (solo un administrador reactiva).
        var problem = await ProblemDetailsAssertions.AssertCodeAsync(response, HttpStatusCode.Conflict, "RN-21");
        Assert.False(problem.TryGetProperty("usuarioId", out _));
        Assert.False(problem.TryGetProperty("estudianteId", out _));
    }
}
