using System.Net;

using Matricula.Application.Administradores;
using Matricula.Application.Auth;
using Matricula.Application.Common.Pagination;
using Matricula.Application.Estudiantes;
using Matricula.Application.Profesores;
using Matricula.Domain.Enums;
using Matricula.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Matricula.IntegrationTests.Cuentas;

/// <summary>
/// Protección de cuentas (RN-53) en las operaciones de un administrador sobre otra cuenta: desactivar, reactivar,
/// reenviar la temporal, modificar y eliminar, por cada ruta que llega a la cuenta. Una cuenta <c>Demo</c> no la cambia
/// nadie; la del <c>Propietario</c>, solo ella misma.
/// También las acciones de la propia cuenta (cambiar la contraseña, el olvido y los datos de contacto) y el campo
/// <c>proteccion</c> de las respuestas.
/// Puede llamarlo: Administrador; la propia cuenta en cambiar-contrasena y datos-contacto; anónimo en el olvido.
/// Reglas: RN-53, RN-28.
/// Spec: <c>specs/SPEC-15-modo-demo.md</c> (punto 1). Matriz: sección C, RN-53.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class ProteccionCuentaTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string DesactivarUsuario = "POST /api/v1/usuarios/{id}/desactivar";
    private const string ReactivarUsuario = "POST /api/v1/usuarios/{id}/reactivar";
    private const string ReenviarTemporal = "POST /api/v1/usuarios/{id}/reenviar-temporal";
    private const string DesactivarEstudiante = "POST /api/v1/estudiantes/{id}/desactivar";
    private const string ReactivarEstudiante = "POST /api/v1/estudiantes/{id}/reactivar";
    private const string DesactivarProfesor = "POST /api/v1/profesores/{id}/desactivar";
    private const string ReactivarProfesor = "POST /api/v1/profesores/{id}/reactivar";
    private const string ModificarAdministrador = "PUT /api/v1/administradores/{id}";
    private const string ModificarEstudiante = "PUT /api/v1/estudiantes/{id}";
    private const string ModificarProfesor = "PUT /api/v1/profesores/{id}";
    private const string EliminarEstudiante = "DELETE /api/v1/estudiantes/{id}";
    private const string EliminarProfesor = "DELETE /api/v1/profesores/{id}";
    private const string CambiarContrasena = "POST /api/v1/auth/cambiar-contrasena";
    private const string OlvidoContrasena = "POST /api/v1/auth/olvido-contrasena";
    private const string DatosContacto = "PUT /api/v1/me/datos-contacto";
    private const string Perfil = "GET /api/v1/me";
    private const string DetalleAdministrador = "GET /api/v1/administradores/{id}";
    private const string ListadoEstudiantes = "GET /api/v1/estudiantes";
    private const string DetalleProfesor = "GET /api/v1/profesores/{id}";

    // ---- Cuentas de demostración ----

    [Fact(DisplayName = "No se puede desactivar una cuenta de demostración (RN-53)")]
    [Trait(TestTraits.Endpoint, DesactivarUsuario)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-53")]
    public async Task DeactivateUsuario_DemoAccount_Returns409()
    {
        var demo = await Data.CreateEstudianteAsync(proteccion: ProteccionCuenta.Demo);
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.PostJsonAsync($"/api/v1/usuarios/{demo.UsuarioId}/desactivar", null);

        await ProblemDetailsAssertions.AssertCodeAsync(response, HttpStatusCode.Conflict, "RN-53");
        Assert.True(await ActivoAsync(demo.UsuarioId));
    }

    [Fact(DisplayName = "No se puede reactivar una cuenta de demostración, aunque esté inactiva (RN-53)")]
    [Trait(TestTraits.Endpoint, ReactivarUsuario)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-53")]
    public async Task ReactivateUsuario_InactiveDemoAccount_Returns409()
    {
        // Una cuenta demo inactiva no se da en la práctica: así se ve que la guarda va antes del "ya está activa".
        var demo = await Data.CreateEstudianteAsync(activo: false, proteccion: ProteccionCuenta.Demo);
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.PostJsonAsync($"/api/v1/usuarios/{demo.UsuarioId}/reactivar", null);

        await ProblemDetailsAssertions.AssertCodeAsync(response, HttpStatusCode.Conflict, "RN-53");
        Assert.False(await ActivoAsync(demo.UsuarioId));
    }

    [Fact(DisplayName = "No se puede reenviar una temporal a una cuenta de demostración (RN-53)")]
    [Trait(TestTraits.Endpoint, ReenviarTemporal)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-53")]
    public async Task ResendTemporaryPassword_DemoAccount_Returns409WithoutEmail()
    {
        var demo = await Data.CreateProfesorAsync(proteccion: ProteccionCuenta.Demo);
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.PostJsonAsync($"/api/v1/usuarios/{demo.UsuarioId}/reenviar-temporal", null);

        await ProblemDetailsAssertions.AssertCodeAsync(response, HttpStatusCode.Conflict, "RN-53");
        // Ni correo ni temporal guardada.
        Assert.Empty(Email.SentTo(demo.Usuario.Correo));
        Assert.Null(await Db.QueryAsync(db => db.Usuarios.Where(u => u.Id == demo.UsuarioId).Select(u => u.TempPasswordHash).SingleAsync()));
    }

    [Fact(DisplayName = "No se puede desactivar al estudiante de demostración desde estudiantes (RN-53)")]
    [Trait(TestTraits.Endpoint, DesactivarEstudiante)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-53")]
    public async Task DeactivateEstudiante_DemoAccount_Returns409()
    {
        var demo = await Data.CreateEstudianteAsync(proteccion: ProteccionCuenta.Demo);
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.PostJsonAsync($"/api/v1/estudiantes/{demo.Id}/desactivar", null);

        await ProblemDetailsAssertions.AssertCodeAsync(response, HttpStatusCode.Conflict, "RN-53");
        Assert.True(await ActivoAsync(demo.UsuarioId));
    }

    [Fact(DisplayName = "No se puede reactivar al estudiante de demostración desde estudiantes (RN-53)")]
    [Trait(TestTraits.Endpoint, ReactivarEstudiante)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-53")]
    public async Task ReactivateEstudiante_InactiveDemoAccount_Returns409()
    {
        var demo = await Data.CreateEstudianteAsync(activo: false, proteccion: ProteccionCuenta.Demo);
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.PostJsonAsync($"/api/v1/estudiantes/{demo.Id}/reactivar", null);

        await ProblemDetailsAssertions.AssertCodeAsync(response, HttpStatusCode.Conflict, "RN-53");
        Assert.False(await ActivoAsync(demo.UsuarioId));
    }

    [Fact(DisplayName = "No se puede desactivar al profesor de demostración desde profesores (RN-53)")]
    [Trait(TestTraits.Endpoint, DesactivarProfesor)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-53")]
    public async Task DeactivateProfesor_DemoAccount_Returns409()
    {
        var demo = await Data.CreateProfesorAsync(proteccion: ProteccionCuenta.Demo);
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.PostJsonAsync($"/api/v1/profesores/{demo.Id}/desactivar", null);

        await ProblemDetailsAssertions.AssertCodeAsync(response, HttpStatusCode.Conflict, "RN-53");
        Assert.True(await ActivoAsync(demo.UsuarioId));
    }

    [Fact(DisplayName = "No se puede reactivar al profesor de demostración desde profesores (RN-53)")]
    [Trait(TestTraits.Endpoint, ReactivarProfesor)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-53")]
    public async Task ReactivateProfesor_InactiveDemoAccount_Returns409()
    {
        var demo = await Data.CreateProfesorAsync(activo: false, proteccion: ProteccionCuenta.Demo);
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.PostJsonAsync($"/api/v1/profesores/{demo.Id}/reactivar", null);

        await ProblemDetailsAssertions.AssertCodeAsync(response, HttpStatusCode.Conflict, "RN-53");
        Assert.False(await ActivoAsync(demo.UsuarioId));
    }

    [Fact(DisplayName = "No se pueden modificar los datos del administrador de demostración (RN-53)")]
    [Trait(TestTraits.Endpoint, ModificarAdministrador)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-53")]
    public async Task UpdateAdministrador_DemoAccount_Returns409()
    {
        var demo = await Data.CreateAdministradorAsync(proteccion: ProteccionCuenta.Demo);
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.PutJsonAsync($"/api/v1/administradores/{demo.Id}",
            new UpdateAdministradorRequest(demo.Cedula, "Otro", demo.Apellidos, demo.Telefono, "otro@pruebas.local"));

        await ProblemDetailsAssertions.AssertCodeAsync(response, HttpStatusCode.Conflict, "RN-53");
        Assert.Equal(demo.Usuario.Correo, await CorreoAsync(demo.UsuarioId));
    }

    [Fact(DisplayName = "No se pueden modificar los datos del estudiante de demostración (RN-53)")]
    [Trait(TestTraits.Endpoint, ModificarEstudiante)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-53")]
    public async Task UpdateEstudiante_DemoAccount_Returns409()
    {
        var demo = await Data.CreateEstudianteAsync(proteccion: ProteccionCuenta.Demo);
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.PutJsonAsync($"/api/v1/estudiantes/{demo.Id}",
            new UpdateEstudianteRequest(demo.Cedula, "Otro", demo.Apellidos, demo.Telefono, "otro@pruebas.local", null, null));

        await ProblemDetailsAssertions.AssertCodeAsync(response, HttpStatusCode.Conflict, "RN-53");
        Assert.Equal(demo.Usuario.Correo, await CorreoAsync(demo.UsuarioId));
    }

    [Fact(DisplayName = "No se pueden modificar los datos del profesor de demostración (RN-53)")]
    [Trait(TestTraits.Endpoint, ModificarProfesor)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-53")]
    public async Task UpdateProfesor_DemoAccount_Returns409()
    {
        var demo = await Data.CreateProfesorAsync(proteccion: ProteccionCuenta.Demo);
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.PutJsonAsync($"/api/v1/profesores/{demo.Id}",
            new UpdateProfesorRequest(demo.Cedula, "Otro", demo.Apellidos, demo.Telefono, "otro@pruebas.local", null, null));

        await ProblemDetailsAssertions.AssertCodeAsync(response, HttpStatusCode.Conflict, "RN-53");
        Assert.Equal(demo.Usuario.Correo, await CorreoAsync(demo.UsuarioId));
    }

    [Fact(DisplayName = "No se puede eliminar al estudiante de demostración (RN-53)")]
    [Trait(TestTraits.Endpoint, EliminarEstudiante)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-53")]
    public async Task DeleteEstudiante_DemoAccount_Returns409()
    {
        // Sin matrículas: sin la protección, se podría eliminar (RN-34).
        var demo = await Data.CreateEstudianteAsync(proteccion: ProteccionCuenta.Demo);
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.DeletePathAsync($"/api/v1/estudiantes/{demo.Id}");

        await ProblemDetailsAssertions.AssertCodeAsync(response, HttpStatusCode.Conflict, "RN-53");
        Assert.True(await Db.QueryAsync(db => db.Estudiantes.AnyAsync(e => e.Id == demo.Id)));
    }

    [Fact(DisplayName = "No se puede eliminar al profesor de demostración (RN-53)")]
    [Trait(TestTraits.Endpoint, EliminarProfesor)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-53")]
    public async Task DeleteProfesor_DemoAccount_Returns409()
    {
        // Sin grupos: sin la protección, se podría eliminar (RN-34).
        var demo = await Data.CreateProfesorAsync(proteccion: ProteccionCuenta.Demo);
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.DeletePathAsync($"/api/v1/profesores/{demo.Id}");

        await ProblemDetailsAssertions.AssertCodeAsync(response, HttpStatusCode.Conflict, "RN-53");
        Assert.True(await Db.QueryAsync(db => db.Profesores.AnyAsync(p => p.Id == demo.Id)));
    }

    // ---- Cuenta del propietario ----

    [Fact(DisplayName = "Otro administrador no puede desactivar al propietario (RN-53)")]
    [Trait(TestTraits.Endpoint, DesactivarUsuario)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-53")]
    public async Task DeactivateUsuario_PropietarioByAnotherAdministrador_Returns409()
    {
        var propietario = await Data.CreateAdministradorAsync(proteccion: ProteccionCuenta.Propietario);
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.PostJsonAsync($"/api/v1/usuarios/{propietario.UsuarioId}/desactivar", null);

        await ProblemDetailsAssertions.AssertCodeAsync(response, HttpStatusCode.Conflict, "RN-53");
        Assert.True(await ActivoAsync(propietario.UsuarioId));
    }

    [Fact(DisplayName = "Otro administrador no puede reactivar al propietario (RN-53)")]
    [Trait(TestTraits.Endpoint, ReactivarUsuario)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-53")]
    public async Task ReactivateUsuario_PropietarioByAnotherAdministrador_Returns409()
    {
        var propietario = await Data.CreateAdministradorAsync(activo: false, proteccion: ProteccionCuenta.Propietario);
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.PostJsonAsync($"/api/v1/usuarios/{propietario.UsuarioId}/reactivar", null);

        await ProblemDetailsAssertions.AssertCodeAsync(response, HttpStatusCode.Conflict, "RN-53");
        Assert.False(await ActivoAsync(propietario.UsuarioId));
    }

    [Fact(DisplayName = "Otro administrador no puede reenviarle una temporal al propietario (RN-53)")]
    [Trait(TestTraits.Endpoint, ReenviarTemporal)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-53")]
    public async Task ResendTemporaryPassword_PropietarioByAnotherAdministrador_Returns409WithoutEmail()
    {
        var propietario = await Data.CreateAdministradorAsync(proteccion: ProteccionCuenta.Propietario);
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.PostJsonAsync($"/api/v1/usuarios/{propietario.UsuarioId}/reenviar-temporal", null);

        await ProblemDetailsAssertions.AssertCodeAsync(response, HttpStatusCode.Conflict, "RN-53");
        Assert.Empty(Email.SentTo(propietario.Usuario.Correo));
    }

    [Fact(DisplayName = "Otro administrador no puede cambiar el correo del propietario (RN-53)")]
    [Trait(TestTraits.Endpoint, ModificarAdministrador)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-53")]
    public async Task UpdateAdministrador_PropietarioByAnotherAdministrador_Returns409()
    {
        // Es el primer paso para quedarse con la cuenta: cambiar el correo y después reenviar una temporal.
        var propietario = await Data.CreateAdministradorAsync(proteccion: ProteccionCuenta.Propietario);
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.PutJsonAsync($"/api/v1/administradores/{propietario.Id}",
            new UpdateAdministradorRequest(propietario.Cedula, propietario.Nombre, propietario.Apellidos, propietario.Telefono, "troll@pruebas.local"));

        await ProblemDetailsAssertions.AssertCodeAsync(response, HttpStatusCode.Conflict, "RN-53");
        Assert.Equal(propietario.Usuario.Correo, await CorreoAsync(propietario.UsuarioId));
    }

    [Fact(DisplayName = "El propietario sí puede modificar sus propios datos y su correo (RN-53)")]
    [Trait(TestTraits.Endpoint, ModificarAdministrador)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    [Trait(TestTraits.Rule, "RN-53")]
    public async Task UpdateAdministrador_PropietarioHimself_Returns200()
    {
        var propietario = await Data.CreateAdministradorAsync(proteccion: ProteccionCuenta.Propietario);
        var sesion = await Auth.LoginAsync(propietario.Usuario.Correo, TestDataBuilder.Password, propietario.UsuarioId, propietario.Id);

        var actualizado = await (await sesion.Client.PutJsonAsync($"/api/v1/administradores/{propietario.Id}",
                new UpdateAdministradorRequest(propietario.Cedula, "Fernando", propietario.Apellidos, propietario.Telefono, "propietario@pruebas.local")))
            .ReadAsAsync<AdministradorResponse>();

        Assert.Equal(("Fernando", "propietario@pruebas.local"), (actualizado.Nombre, actualizado.Correo));
    }

    [Fact(DisplayName = "El propietario sí puede desactivar su propia cuenta si hay otro administrador activo (RN-53, RN-30)")]
    [Trait(TestTraits.Endpoint, DesactivarUsuario)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    [Trait(TestTraits.Rule, "RN-53")]
    [Trait(TestTraits.Rule, "RN-30")]
    public async Task DeactivateUsuario_PropietarioHimself_Returns204()
    {
        // Otro administrador activo, para que RN-30 no lo impida: así solo queda en juego la protección.
        await Data.CreateAdministradorAsync();
        var propietario = await Data.CreateAdministradorAsync(proteccion: ProteccionCuenta.Propietario);
        var sesion = await Auth.LoginAsync(propietario.Usuario.Correo, TestDataBuilder.Password, propietario.UsuarioId, propietario.Id);

        await (await sesion.Client.PostJsonAsync($"/api/v1/usuarios/{propietario.UsuarioId}/desactivar", null))
            .ShouldBeAsync(HttpStatusCode.NoContent);

        Assert.False(await ActivoAsync(propietario.UsuarioId));
    }

    // ---- Acciones de la propia cuenta (T3) ----

    [Fact(DisplayName = "Una cuenta de demostración no puede cambiar su contraseña (RN-53)")]
    [Trait(TestTraits.Endpoint, CambiarContrasena)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-53")]
    public async Task ChangePassword_DemoAccount_Returns409AndKeepsPassword()
    {
        var demo = await Data.CreateAdministradorAsync(proteccion: ProteccionCuenta.Demo);
        var sesion = await Auth.LoginAsync(demo.Usuario.Correo, TestDataBuilder.Password, demo.UsuarioId, demo.Id);

        var response = await sesion.Client.PostJsonAsync("/api/v1/auth/cambiar-contrasena",
            new ChangePasswordRequest(TestDataBuilder.Password, "Cambiada2026", "Cambiada2026"));

        await ProblemDetailsAssertions.AssertCodeAsync(response, HttpStatusCode.Conflict, "RN-53");
        // La contraseña publicada sigue sirviendo para los demás visitantes, y no sale el aviso de cambio (RN-33).
        await (await Auth.Anonymous().PostJsonAsync("/api/v1/auth/login", new LoginRequest(demo.Usuario.Correo, TestDataBuilder.Password)))
            .ShouldBeAsync(HttpStatusCode.OK);
        Assert.Empty(Email.SentTo(demo.Usuario.Correo));
    }

    [Fact(DisplayName = "El propietario sí puede cambiar su contraseña (RN-53)")]
    [Trait(TestTraits.Endpoint, CambiarContrasena)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    [Trait(TestTraits.Rule, "RN-53")]
    public async Task ChangePassword_Propietario_Returns200()
    {
        var propietario = await Data.CreateAdministradorAsync(proteccion: ProteccionCuenta.Propietario);
        var sesion = await Auth.LoginAsync(propietario.Usuario.Correo, TestDataBuilder.Password, propietario.UsuarioId, propietario.Id);

        await (await sesion.Client.PostJsonAsync("/api/v1/auth/cambiar-contrasena",
                new ChangePasswordRequest(TestDataBuilder.Password, "Cambiada2026", "Cambiada2026")))
            .ShouldBeAsync(HttpStatusCode.OK);

        await (await Auth.Anonymous().PostJsonAsync("/api/v1/auth/login", new LoginRequest(propietario.Usuario.Correo, "Cambiada2026")))
            .ShouldBeAsync(HttpStatusCode.OK);
    }

    [Fact(DisplayName = "El olvido de contraseña no hace nada en una cuenta de demostración y responde lo de siempre (RN-53, RN-28)")]
    [Trait(TestTraits.Endpoint, OlvidoContrasena)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-53")]
    [Trait(TestTraits.Rule, "RN-28")]
    public async Task ForgotPassword_DemoAccount_SameMessageWithoutTemporal()
    {
        var demo = await Data.CreateEstudianteAsync(proteccion: ProteccionCuenta.Demo);

        var respuesta = await (await Auth.Anonymous().PostJsonAsync("/api/v1/auth/olvido-contrasena", new ForgotPasswordRequest(demo.Usuario.Correo)))
            .ReadAsAsync<MessageResponse>();

        // El mismo mensaje que para cualquier correo, para no revelar que la cuenta es de demostración.
        Assert.Equal(AuthService.ForgotPasswordMessage, respuesta.Mensaje);
        Assert.Empty(Email.SentTo(demo.Usuario.Correo));
        Assert.Null(await Db.QueryAsync(db => db.Usuarios.Where(u => u.Id == demo.UsuarioId).Select(u => u.TempPasswordHash).SingleAsync()));
    }

    [Fact(DisplayName = "El estudiante de demostración no puede editar sus datos de contacto (RN-53)")]
    [Trait(TestTraits.Endpoint, DatosContacto)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-53")]
    public async Task UpdateContacto_DemoEstudiante_Returns409()
    {
        var demo = await Data.CreateEstudianteAsync(proteccion: ProteccionCuenta.Demo);
        var sesion = await Auth.LoginAsync(demo.Usuario.Correo, TestDataBuilder.Password, demo.UsuarioId, demo.Id);

        var response = await sesion.Client.PutJsonAsync("/api/v1/me/datos-contacto", new UpdateContactoRequest("7777-0000", "Otra dirección"));

        await ProblemDetailsAssertions.AssertCodeAsync(response, HttpStatusCode.Conflict, "RN-53");
        Assert.Equal(demo.Telefono, await Db.QueryAsync(db => db.Estudiantes.Where(e => e.Id == demo.Id).Select(e => e.Telefono).SingleAsync()));
    }

    // ---- proteccion en las respuestas (T3) ----

    [Fact(DisplayName = "El perfil propio indica la protección de la cuenta")]
    [Trait(TestTraits.Endpoint, Perfil)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    [Trait(TestTraits.Rule, "RN-53")]
    public async Task GetProfile_DemoAccount_ReturnsProteccion()
    {
        var demo = await Data.CreateProfesorAsync(proteccion: ProteccionCuenta.Demo);
        var sesion = await Auth.LoginAsync(demo.Usuario.Correo, TestDataBuilder.Password, demo.UsuarioId, demo.Id);

        var perfil = await (await sesion.Client.GetPathAsync("/api/v1/me")).ReadAsAsync<ProfileResponse>();

        Assert.Equal(ProteccionCuenta.Demo, perfil.Proteccion);
    }

    [Fact(DisplayName = "El detalle de un administrador indica si es el propietario")]
    [Trait(TestTraits.Endpoint, DetalleAdministrador)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    [Trait(TestTraits.Rule, "RN-53")]
    public async Task GetAdministrador_Propietario_ReturnsProteccion()
    {
        var propietario = await Data.CreateAdministradorAsync(proteccion: ProteccionCuenta.Propietario);
        var admin = await Auth.AsAdministradorAsync();

        var json = await (await admin.Client.GetPathAsync($"/api/v1/administradores/{propietario.Id}")).ShouldBeAsync(HttpStatusCode.OK);

        // Como texto, igual que los demás enums (JsonStringEnumConverter).
        Assert.Contains("\"proteccion\":\"Propietario\"", await json.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact(DisplayName = "El listado de estudiantes indica la protección de cada cuenta")]
    [Trait(TestTraits.Endpoint, ListadoEstudiantes)]
    [Trait(TestTraits.Case, TestCases.Listing)]
    [Trait(TestTraits.Rule, "RN-53")]
    public async Task ListEstudiantes_MixedAccounts_ReturnsProteccion()
    {
        var demo = await Data.CreateEstudianteAsync(proteccion: ProteccionCuenta.Demo);
        var normal = await Data.CreateEstudianteAsync();
        var admin = await Auth.AsAdministradorAsync();

        var pagina = await (await admin.Client.GetPathAsync("/api/v1/estudiantes")).ReadAsAsync<PagedResult<EstudianteResponse>>();

        Assert.Equal(ProteccionCuenta.Demo, pagina.Items.Single(e => e.Id == demo.Id).Proteccion);
        Assert.Equal(ProteccionCuenta.Ninguna, pagina.Items.Single(e => e.Id == normal.Id).Proteccion);
    }

    [Fact(DisplayName = "El detalle de un profesor indica la protección de su cuenta")]
    [Trait(TestTraits.Endpoint, DetalleProfesor)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    [Trait(TestTraits.Rule, "RN-53")]
    public async Task GetProfesor_DemoAccount_ReturnsProteccion()
    {
        var demo = await Data.CreateProfesorAsync(proteccion: ProteccionCuenta.Demo);
        var admin = await Auth.AsAdministradorAsync();

        var profesor = await (await admin.Client.GetPathAsync($"/api/v1/profesores/{demo.Id}")).ReadAsAsync<ProfesorResponse>();

        Assert.Equal(ProteccionCuenta.Demo, profesor.Proteccion);
    }

    private Task<bool> ActivoAsync(int usuarioId) =>
        Db.QueryAsync(db => db.Usuarios.Where(u => u.Id == usuarioId).Select(u => u.Activo).SingleAsync());

    private Task<string> CorreoAsync(int usuarioId) =>
        Db.QueryAsync(db => db.Usuarios.Where(u => u.Id == usuarioId).Select(u => u.Correo).SingleAsync());
}
