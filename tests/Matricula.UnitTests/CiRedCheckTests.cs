namespace Matricula.UnitTests;

/// <summary>Temporal (despliegue T3): comprueba que una prueba rota deja la CI en rojo. Se revierte enseguida.</summary>
public class CiRedCheckTests
{
    [Fact(DisplayName = "Prueba rota a propósito para verificar la CI")]
    public void Ci_BrokenTest_Fails() => Assert.Fail("Prueba rota a propósito (despliegue T3).");
}
