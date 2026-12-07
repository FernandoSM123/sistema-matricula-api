using Matricula.Api.Common;
using Matricula.Api.Security;
using Matricula.Application.Auth;
using Matricula.Application.Common.Pagination;
using Matricula.Application.Estudiantes;
using Matricula.Application.Grupos;
using Matricula.Application.Grupos.Queries;
using Matricula.Application.Matriculas;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Matricula.Api.Controllers;

/// <summary>
/// Recursos del usuario autenticado ("lo mío").
/// </summary>
public class MeController(
    AuthService authService,
    EstudianteService estudianteService,
    GrupoService grupoService,
    HorarioSemanalService horarioService,
    MatriculaService matriculaService) : ApiControllerBase
{
    /// <summary>
    /// Matrículas del estudiante de la sesión (RF-20, RF-54): sin estado es su historial de matrículas y retiros; con
    /// estado=Activa, los cursos y grupos en que está matriculado. Filtro por periodo; search busca en el curso y el NRC.
    /// </summary>
    [HttpGet("matriculas")]
    [Authorize(Policy = Policies.Estudiante)]
    [ProducesResponseType<PagedResult<MatriculaResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PagedResult<MatriculaResponse>>> ListMyMatriculas(
        [FromQuery] ListMatriculasRequest request, CancellationToken cancellationToken) =>
        Ok(await matriculaService.ListMineAsync(request, cancellationToken));

    /// <summary>
    /// El estudiante de la sesión se matricula en un grupo (RF-51). El grupo debe estar Abierto y dentro del rango de
    /// matrícula; responde RN-02, RN-03, RN-04, RN-05, RN-06, RN-11 o CONCURRENCIA. El Location apunta a
    /// /matriculas/{id}.
    /// </summary>
    [HttpPost("matriculas")]
    [Authorize(Policy = Policies.Estudiante)]
    [ProducesResponseType<MatriculaResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<MatriculaResponse>> EnrollMe(
        EnrollMeRequest request, CancellationToken cancellationToken)
    {
        var matricula = await matriculaService.EnrollMeAsync(request, cancellationToken);
        return CreatedAtAction(
            nameof(MatriculasController.Get), "Matriculas", new { id = matricula.Id }, matricula);
    }

    /// <summary>
    /// Grupos del profesor de la sesión en todos los estados (RF-27), con filtro por periodo; search busca en el NRC
    /// y en el código o el nombre del curso (COR-06).
    /// </summary>
    [HttpGet("grupos")]
    [Authorize(Policy = Policies.Profesor)]
    [ProducesResponseType<PagedResult<GrupoResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PagedResult<GrupoResponse>>> ListMyGrupos(
        [FromQuery] ListGruposProfesorRequest request, CancellationToken cancellationToken) =>
        Ok(await grupoService.ListMineAsync(request, cancellationToken));

    /// <summary>
    /// Horario semanal de la sesión: para el profesor, sus grupos (RF-28); para el estudiante, los grupos en que tiene
    /// una matrícula activa (RF-21). Sin grupos cancelados. Sin periodoId usa el vigente; si no hay vigente responde 404
    /// pidiendo el periodoId.
    /// </summary>
    [HttpGet("horario")]
    [Authorize(Policy = Policies.ProfesorOrEstudiante)]
    [ProducesResponseType<IReadOnlyList<BloqueHorarioResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<BloqueHorarioResponse>>> GetMyHorario(
        [FromQuery] int? periodoId, CancellationToken cancellationToken) =>
        Ok(await horarioService.GetMyHorarioAsync(periodoId, cancellationToken));

    /// <summary>
    /// Perfil propio: datos de la cuenta, rol y datos personales (RF-13).
    /// </summary>
    [HttpGet]
    [ProducesResponseType<ProfileResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<ProfileResponse>> GetProfile(CancellationToken cancellationToken) =>
        Ok(await authService.GetProfileAsync(cancellationToken));

    /// <summary>
    /// El estudiante edita su teléfono y su dirección. El correo y los demás datos los cambia un administrador.
    /// Devuelve el perfil actualizado.
    /// </summary>
    [HttpPut("datos-contacto")]
    [Authorize(Policy = Policies.Estudiante)]
    [ProducesResponseType<ProfileResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<ProfileResponse>> UpdateContacto(
        UpdateContactoRequest request, CancellationToken cancellationToken)
    {
        await estudianteService.UpdateContactoAsync(request, cancellationToken);
        return Ok(await authService.GetProfileAsync(cancellationToken));
    }
}
