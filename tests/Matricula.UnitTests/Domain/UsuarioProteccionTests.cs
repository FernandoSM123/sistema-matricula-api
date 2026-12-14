using Matricula.Domain.Entities;
using Matricula.Domain.Enums;

namespace Matricula.UnitTests.Domain;

public class UsuarioProteccionTests
{
    private const int PropioId = 7;
    private const int OtroId = 8;

    // El Id lo asigna PostgreSQL al guardar; aquí se fija a mano para compararlo con el usuario actual.
    private static Usuario NuevoUsuario(ProteccionCuenta proteccion)
    {
        var usuario = new Usuario("ana@instituto.local", Rol.Administrador, OrigenRegistro.Administrador) { Id = PropioId };
        usuario.Protect(proteccion);
        return usuario;
    }

    [Fact(DisplayName = "Una cuenta nueva no tiene protección")]
    public void Constructor_NewAccount_HasNoProteccion()
    {
        var usuario = new Usuario("ana@instituto.local", Rol.Estudiante, OrigenRegistro.RegistroPublico);

        Assert.Equal(ProteccionCuenta.Ninguna, usuario.Proteccion);
    }

    [Fact(DisplayName = "Protect asigna la protección indicada (RN-53)")]
    public void Protect_Demo_SetsProteccion()
    {
        var usuario = NuevoUsuario(ProteccionCuenta.Demo);

        Assert.Equal(ProteccionCuenta.Demo, usuario.Proteccion);
    }

    // Filas: protección de la cuenta, usuario que intenta el cambio (null = sin sesión) y si puede hacerlo.
    [Theory(DisplayName = "Quién puede cambiar una cuenta según su protección (RN-53)")]
    [InlineData(ProteccionCuenta.Ninguna, PropioId, true)]
    [InlineData(ProteccionCuenta.Ninguna, OtroId, true)]
    [InlineData(ProteccionCuenta.Ninguna, null, true)]
    [InlineData(ProteccionCuenta.Propietario, PropioId, true)]
    [InlineData(ProteccionCuenta.Propietario, OtroId, false)]
    [InlineData(ProteccionCuenta.Propietario, null, false)]
    [InlineData(ProteccionCuenta.Demo, PropioId, false)]
    [InlineData(ProteccionCuenta.Demo, OtroId, false)]
    [InlineData(ProteccionCuenta.Demo, null, false)]
    public void CanBeChangedBy_ByProteccionAndActor_ReturnsExpected(ProteccionCuenta proteccion, int? usuarioActualId, bool esperado)
    {
        var usuario = NuevoUsuario(proteccion);

        Assert.Equal(esperado, usuario.CanBeChangedBy(usuarioActualId));
    }
}
