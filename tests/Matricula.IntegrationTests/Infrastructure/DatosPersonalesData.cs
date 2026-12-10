namespace Matricula.IntegrationTests.Infrastructure;

/// <summary>
/// Datos personales inválidos (<c>DatosPersonalesRules</c>), comunes a administradores, estudiantes y profesores:
/// cédula, nombre, apellidos, teléfono y correo, con el campo que debe aparecer en <c>errors</c>. Cada clase arma su
/// request con estos valores y completa el resto con datos válidos.
/// </summary>
public static class DatosPersonalesData
{
    public static TheoryData<string, string, string, string, string, string> Invalid => new()
    {
        { "", "Marta", "Solís", "88880101", "m@pruebas.local", "Cedula" },                         // sin cédula
        { "1 0101 0101", "Marta", "Solís", "88880101", "m@pruebas.local", "Cedula" },              // espacios en la cédula
        { new string('1', 21), "Marta", "Solís", "88880101", "m@pruebas.local", "Cedula" },        // cédula de 21 caracteres
        { "1-0101-0101", "", "Solís", "88880101", "m@pruebas.local", "Nombre" },                   // sin nombre
        { "1-0101-0101", new string('a', 101), "Solís", "88880101", "m@pruebas.local", "Nombre" }, // nombre de 101
        { "1-0101-0101", "Marta", "", "88880101", "m@pruebas.local", "Apellidos" },                // sin apellidos
        { "1-0101-0101", "Marta", "Solís", "8888", "m@pruebas.local", "Telefono" },                // teléfono corto
        { "1-0101-0101", "Marta", "Solís", "8888-ABCD", "m@pruebas.local", "Telefono" },           // letras en el teléfono
        { "1-0101-0101", "Marta", "Solís", "88880101", "", "Correo" },                             // sin correo
        { "1-0101-0101", "Marta", "Solís", "88880101", "no-es-un-correo", "Correo" },              // sin formato de correo
    };
}
