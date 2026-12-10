using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

using Matricula.Application.Auth;
using Matricula.Domain.Enums;

namespace Matricula.IntegrationTests.Infrastructure;

/// <summary>
/// Cuentas con sesión para las pruebas: crea la persona con <see cref="TestDataBuilder"/>, inicia sesión con
/// <c>POST /api/v1/auth/login</c> (el mismo camino que el SPA) y devuelve un cliente con el token. Dentro de una prueba,
/// <c>AsXxxAsync</c> reutiliza la misma cuenta por rol; <c>NewXxxAsync</c> crea otra, por ejemplo para probar lo
/// ajeno (RN-18). Los clientes se liberan al terminar la prueba.
/// </summary>
public sealed class TestAuth(MatriculaApiFactory factory, TestDataBuilder data) : IDisposable
{
    private readonly Dictionary<Rol, TestAccount> _cache = [];
    private readonly List<HttpClient> _clients = [];

    public async Task<TestAccount> AsAdministradorAsync() => await CachedAsync(Rol.Administrador, NewAdministradorAsync);

    public async Task<TestAccount> AsProfesorAsync() => await CachedAsync(Rol.Profesor, NewProfesorAsync);

    public async Task<TestAccount> AsEstudianteAsync() => await CachedAsync(Rol.Estudiante, NewEstudianteAsync);

    public async Task<TestAccount> NewAdministradorAsync()
    {
        var administrador = await data.CreateAdministradorAsync();
        return await LoginAsync(administrador.Usuario.Correo, TestDataBuilder.Password, administrador.UsuarioId, administrador.Id);
    }

    public async Task<TestAccount> NewProfesorAsync()
    {
        var profesor = await data.CreateProfesorAsync();
        return await LoginAsync(profesor.Usuario.Correo, TestDataBuilder.Password, profesor.UsuarioId, profesor.Id);
    }

    public async Task<TestAccount> NewEstudianteAsync()
    {
        var estudiante = await data.CreateEstudianteAsync();
        return await LoginAsync(estudiante.Usuario.Correo, TestDataBuilder.Password, estudiante.UsuarioId, estudiante.Id);
    }

    /// <summary>
    /// Una cuenta que ingresó con su contraseña temporal: el token tiene el cambio pendiente, así que solo sirve para
    /// el cambio obligatorio y el logout (RN-24). <see cref="TestAccount.PersonaId"/> es 0: la prueba no lo necesita.
    /// </summary>
    public async Task<TestAccount> AsTemporalAsync(Rol rol = Rol.Estudiante)
    {
        var usuario = await data.CreateUsuarioWithTemporaryPasswordAsync(rol);
        return await LoginAsync(usuario.Correo, TestDataBuilder.TemporaryPassword, usuario.Id, 0);
    }

    /// <summary>Inicia sesión con las credenciales indicadas y falla la prueba si el login no responde 200.</summary>
    public async Task<TestAccount> LoginAsync(string correo, string contrasena, int usuarioId, int personaId)
    {
        var client = Track(factory.CreateClient());
        var response = await client.PostAsJsonAsync(
            new Uri("/api/v1/auth/login", UriKind.Relative), new LoginRequest(correo, contrasena));
        Assert.True(
            response.StatusCode == HttpStatusCode.OK,
            $"El login de {correo} respondió {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");

        var token = (await response.Content.ReadFromJsonAsync<TokenResponse>(TestJson.Options))!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.AccessToken);
        return new TestAccount(client, correo, usuarioId, personaId, token);
    }

    /// <summary>Un cliente con el token de acceso indicado, por ejemplo uno que debería haber dejado de servir.</summary>
    public HttpClient ClientWithToken(string accessToken)
    {
        var client = Track(factory.CreateClient());
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return client;
    }

    /// <summary>Un cliente sin token que se libera al terminar la prueba.</summary>
    public HttpClient Anonymous() => Track(factory.CreateClient());

    public void Dispose()
    {
        foreach (var client in _clients)
        {
            client.Dispose();
        }

        _clients.Clear();
        _cache.Clear();
    }

    private HttpClient Track(HttpClient client)
    {
        _clients.Add(client);
        return client;
    }

    private async Task<TestAccount> CachedAsync(Rol rol, Func<Task<TestAccount>> create)
    {
        if (!_cache.TryGetValue(rol, out var cuenta))
        {
            cuenta = await create();
            _cache[rol] = cuenta;
        }

        return cuenta;
    }
}

/// <summary>
/// Una cuenta con sesión: el cliente ya lleva el token. <see cref="PersonaId"/> es el id del administrador, profesor o
/// estudiante, el que usan las rutas (<c>/estudiantes/{id}</c>).
/// </summary>
public sealed record TestAccount(HttpClient Client, string Correo, int UsuarioId, int PersonaId, TokenResponse Token);
