using System.Text.Json;
using System.Text.Json.Serialization;

namespace Matricula.IntegrationTests.Infrastructure;

/// <summary>
/// Opciones para enviar los cuerpos y leer las respuestas: camelCase y enums como texto, igual que <c>JsonSettings</c> de la API.
/// </summary>
public static class TestJson
{
    public static JsonSerializerOptions Options { get; } = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };
}
