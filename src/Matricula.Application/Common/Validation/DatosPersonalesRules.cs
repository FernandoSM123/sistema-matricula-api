using FluentValidation;
using Matricula.Application.Abstractions;

namespace Matricula.Application.Common.Validation;

/// <summary>
/// Formato de los datos personales, compartido por administradores, estudiantes y profesores
/// (supuesto 6 de specs/SPEC-02-acceso.md).
/// </summary>
public static class DatosPersonalesRules
{
    /// <summary>Admite cédulas nacionales, de residencia y pasaportes.</summary>
    public static IRuleBuilderOptions<T, string> Cedula<T>(this IRuleBuilder<T, string> rule) =>
        rule
            .NotEmpty().WithMessage("Indique la cédula.")
            .MaximumLength(20).WithMessage("La cédula no puede superar los 20 caracteres.")
            .Matches("^[A-Za-z0-9-]+$").WithMessage("La cédula solo admite letras, números y guiones.");

    public static IRuleBuilderOptions<T, string> NombrePersona<T>(this IRuleBuilder<T, string> rule, string campo) =>
        rule
            .NotEmpty().WithMessage($"Indique {campo}.")
            .MaximumLength(100).WithMessage($"El campo {campo} no puede superar los 100 caracteres.");

    public static IRuleBuilderOptions<T, string> Telefono<T>(this IRuleBuilder<T, string> rule) =>
        rule
            .NotEmpty().WithMessage("Indique el teléfono.")
            .Length(8, 20).WithMessage("El teléfono debe tener entre 8 y 20 caracteres.")
            .Matches(@"^[0-9 +\-]+$").WithMessage("El teléfono solo admite números, espacios, + y -.");

    public static IRuleBuilderOptions<T, string> Correo<T>(this IRuleBuilder<T, string> rule) =>
        rule
            .NotEmpty().WithMessage("Indique el correo.")
            .MaximumLength(256).WithMessage("El correo no puede superar los 256 caracteres.")
            .EmailAddress().WithMessage("El correo no tiene un formato válido.");

    public static IRuleBuilderOptions<T, string?> Direccion<T>(this IRuleBuilder<T, string?> rule) =>
        rule
            .MaximumLength(250).WithMessage("La dirección no puede superar los 250 caracteres.");

    /// <summary>Opcional; no futura ni anterior a 1900 (supuesto 7 de specs/SPEC-03-estudiantes.md).</summary>
    public static IRuleBuilderOptions<T, DateOnly?> FechaNacimiento<T>(this IRuleBuilder<T, DateOnly?> rule, ILocalClock localClock) =>
        rule
            .Must(fecha => fecha is null || fecha <= localClock.Today())
                .WithMessage("La fecha de nacimiento no puede ser futura.")
            .Must(fecha => fecha is null || fecha >= FechaMinima)
                .WithMessage("La fecha de nacimiento no puede ser anterior a 1900.");

    public static IRuleBuilderOptions<T, string?> Especialidad<T>(this IRuleBuilder<T, string?> rule) =>
        rule
            .MaximumLength(100).WithMessage("La especialidad no puede superar los 100 caracteres.");

    /// <summary>Opcional; admite fechas futuras, pero no anteriores a 1900 (supuesto 3 de specs/SPEC-04-profesores.md).</summary>
    public static IRuleBuilderOptions<T, DateOnly?> FechaContratacion<T>(this IRuleBuilder<T, DateOnly?> rule) =>
        rule
            .Must(fecha => fecha is null || fecha >= FechaMinima)
                .WithMessage("La fecha de contratación no puede ser anterior a 1900.");

    private static readonly DateOnly FechaMinima = new(1900, 1, 1);
}