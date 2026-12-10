namespace Matricula.IntegrationTests.Infrastructure;

/// <summary>
/// Colección única de las pruebas de integración: comparten una API y una BD, así que corren en serie (la ejecución
/// en paralelo está desactivada en <c>AssemblyInfo.cs</c>). Cada clase de prueba lleva
/// <c>[Collection(IntegrationTestCollection.Name)]</c>.
/// </summary>
[CollectionDefinition(Name)]
public sealed class IntegrationTestCollection : ICollectionFixture<MatriculaApiFactory>
{
    public const string Name = "Integracion";
}
