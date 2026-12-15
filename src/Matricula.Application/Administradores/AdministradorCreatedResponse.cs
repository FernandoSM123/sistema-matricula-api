namespace Matricula.Application.Administradores;

/// <summary>
/// Con <see cref="CorreoEnviado"/> en false la cuenta quedó creada, pero la temporal no llegó: se puede reenviar.
/// <see cref="TopeCorreoAlcanzado"/> en true indica que no se intentó por el tope diario (RN-54): reintentar no sirve hasta el día siguiente (COR-12).
/// </summary>
public record AdministradorCreatedResponse(AdministradorResponse Administrador, bool CorreoEnviado, bool TopeCorreoAlcanzado);