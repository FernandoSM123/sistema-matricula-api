using System.Net;
using System.Security.Cryptography;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;

namespace Matricula.IntegrationTests.Infrastructure;

/// <summary>
/// Da a cada petición de prueba una IP de cliente, al inicio del pipeline. Las políticas de rate limiting particionan
/// por IP y el servidor de pruebas no tiene ninguna, así que sin esto todas las pruebas compartirían el mismo límite
/// de login. Con el encabezado <see cref="HeaderName"/> una prueba fija la IP para provocar el <c>429</c> a propósito.
/// </summary>
public sealed class TestClientIpStartupFilter : IStartupFilter
{
    public const string HeaderName = "X-Test-Client-Ip";

    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.Use((context, nextMiddleware) =>
        {
            context.Connection.RemoteIpAddress =
                context.Request.Headers.TryGetValue(HeaderName, out var ip) && IPAddress.TryParse(ip, out var fija)
                    ? fija
                    : new IPAddress(RandomNumberGenerator.GetBytes(4));
            return nextMiddleware(context);
        });
        next(app);
    };
}
