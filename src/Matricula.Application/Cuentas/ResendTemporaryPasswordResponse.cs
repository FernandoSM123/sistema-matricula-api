namespace Matricula.Application.Cuentas;

/// <summary>
/// Con <see cref="CorreoEnviado"/> en false la temporal quedó asignada, pero el correo no salió: se puede reintentar.
/// <see cref="TopeCorreoAlcanzado"/> en true indica que no se intentó por el tope diario (RN-54): reintentar no sirve hasta el día siguiente (COR-12).
/// </summary>
public record ResendTemporaryPasswordResponse(bool CorreoEnviado, bool TopeCorreoAlcanzado);