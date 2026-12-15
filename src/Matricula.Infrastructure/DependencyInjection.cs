using Matricula.Application.Abstractions;
using Matricula.Infrastructure.Email;
using Matricula.Infrastructure.Persistence;
using Matricula.Infrastructure.Persistence.Audit;
using Matricula.Infrastructure.Persistence.ErrorLog;
using Matricula.Infrastructure.Persistence.Interceptors;
using Matricula.Infrastructure.Seed;
using Matricula.Infrastructure.Seed.TestData;
using Matricula.Infrastructure.Security;
using Matricula.Infrastructure.Time;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Matricula.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Matricula")
            ?? throw new InvalidOperationException("Falta la cadena de conexión 'Matricula'.");

        services.AddSingleton(TimeProvider.System);
        services.AddOptions<InstituteOptions>()
            .Bind(configuration.GetSection(InstituteOptions.SectionName))
            .Validate(
                options => options.HasValidTimeZone(),
                "La opción 'Institute:TimeZone' debe ser una zona horaria válida, por ejemplo America/Costa_Rica.")
            .ValidateOnStart();
        services.AddSingleton<ILocalClock, LocalClock>();
        services.AddSingleton<IPasswordHashService, PasswordHashService>();
        services.AddSingleton<IPasswordGenerator, PasswordGenerator>();
        services.AddScoped<TimestampsInterceptor>();
        services.AddScoped<AuditCapture>();

        services.AddDbContext<AppDbContext>((sp, options) => options
            .UseNpgsql(connectionString)
            // Tablas y columnas en snake_case (estudiante, fecha_creacion), la convención de PostgreSQL:
            // evita tener que poner comillas en los nombres al escribir SQL a mano.
            .UseSnakeCaseNamingConvention()
            .AddInterceptors(sp.GetRequiredService<TimestampsInterceptor>()));
        services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<AppDbContext>());
        services.AddScoped<IErrorRecorder, DbErrorRecorder>();
        services.AddOptions<ErrorLogOptions>()
            .Bind(configuration.GetSection(ErrorLogOptions.SectionName))
            .Validate(options => options.RetentionDays >= 1, "La opción 'ErrorLog:RetentionDays' debe ser 1 o mayor.")
            .ValidateOnStart();
        services.AddHostedService<ErrorLogPurgeService>();

        services.AddOptions<SmtpOptions>()
            .Bind(configuration.GetSection(SmtpOptions.SectionName))
            .Validate(o => o.HasValidTimeout(), SmtpOptions.TimeoutValidationMessage)
            .ValidateOnStart();
        services.AddScoped<IEmailSender, SmtpEmailSender>();

        // RN-54: una sola cuota para toda la API, por eso singleton.
        services.AddOptions<EmailLimitOptions>()
            .Bind(configuration.GetSection(EmailLimitOptions.SectionName))
            .Validate(o => o.IsValid(), EmailLimitOptions.ValidationMessage)
            .ValidateOnStart();
        services.AddSingleton<MemoryEmailQuota>();
        services.AddSingleton<IEmailQuota>(sp => sp.GetRequiredService<MemoryEmailQuota>());

        services.AddOptions<AdminSeedOptions>().Bind(configuration.GetSection(AdminSeedOptions.SectionName));
        services.AddScoped<AdminSeedService>();

        // Sin ValidateOnStart: las opciones se validan solo cuando la siembra va a ejecutarse (spec datos-prueba).
        services.AddOptions<TestDataOptions>().Bind(configuration.GetSection(TestDataOptions.SectionName));
        services.AddScoped<TestDataSeedService>();

        // Igual que los datos de prueba: Demo:Password se valida solo si Demo:Enabled está activo (SPEC-15, RF-62).
        services.AddOptions<DemoOptions>().Bind(configuration.GetSection(DemoOptions.SectionName));
        services.AddScoped<DemoSeedService>();

        return services;
    }
}
