using FluentValidation;
using Matricula.Application.Administradores;
using Matricula.Application.Auditoria;
using Matricula.Application.Aulas;
using Matricula.Application.CambiosEstado;
using Matricula.Application.Auth;
using Matricula.Application.Email;
using Matricula.Application.Cuentas;
using Matricula.Application.Cursos;
using Matricula.Application.Errores;
using Matricula.Application.Estudiantes;
using Matricula.Application.Grupos;
using Matricula.Application.Grupos.Queries;
using Matricula.Application.Matriculas;
using Matricula.Application.Periodos;
using Matricula.Application.Profesores;
using Microsoft.Extensions.DependencyInjection;

namespace Matricula.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly);

        services.AddScoped<EmailDispatcher>();
        services.AddScoped<AuthService>();
        services.AddScoped<CuentaService>();
        services.AddScoped<UsuarioService>();
        services.AddScoped<AdministradorService>();
        services.AddScoped<EstudianteService>();
        services.AddScoped<ProfesorService>();
        services.AddScoped<CursoService>();
        services.AddScoped<AulaService>();
        services.AddScoped<PeriodoService>();
        services.AddScoped<GrupoService>();
        services.AddScoped<OfertaAcademicaService>();
        services.AddScoped<HorarioSemanalService>();
        services.AddScoped<MatriculaService>();
        services.AddScoped<AuditoriaService>();
        services.AddScoped<ErroresService>();
        services.AddScoped<CambioEstadoService>();

        return services;
    }
}
