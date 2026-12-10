using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Matricula.Api.Common;

/// <summary>
/// 400 cuando el cuerpo falta o no es un JSON válido. Los mensajes del framework están en inglés y
/// pueden describir tipos internos, así que se reemplazan por textos en español.
/// </summary>
public static class InvalidModelStateResponse
{
    public static IActionResult Create(ActionContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var errores = new ModelStateDictionary();
        foreach (var (clave, entrada) in context.ModelState)
        {
            if (entrada.Errors.Count == 0)
            {
                continue;
            }

            var esElCuerpo = string.IsNullOrEmpty(clave) || clave == "$";
            errores.AddModelError(clave, esElCuerpo
                ? "Falta el cuerpo de la solicitud o no es un JSON válido."
                : "El valor enviado no tiene el formato esperado.");
        }

        var factory = context.HttpContext.RequestServices.GetRequiredService<ProblemDetailsFactory>();
        var problem = factory.CreateValidationProblemDetails(
            context.HttpContext, errores, StatusCodes.Status400BadRequest, "Los datos enviados no son válidos");

        // JsonResult y no BadRequestObjectResult: [Produces("application/json")] de ApiControllerBase reescribe el
        // tipo de las ObjectResult, y el 400 debe salir como application/problem+json, igual que el resto de los
        // errores (RFC 9457, COR-09).
        return new JsonResult(problem) { StatusCode = StatusCodes.Status400BadRequest, ContentType = "application/problem+json" };
    }
}