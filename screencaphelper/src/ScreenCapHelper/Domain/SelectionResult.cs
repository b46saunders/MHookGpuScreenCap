using System.Text.Json.Serialization;

namespace ScreenCapHelper.Domain;

public readonly record struct SelectionResult(
    [property: JsonPropertyName("x"), JsonPropertyOrder(0)] int X,
    [property: JsonPropertyName("y"), JsonPropertyOrder(1)] int Y,
    [property: JsonPropertyName("width"), JsonPropertyOrder(2)] int Width,
    [property: JsonPropertyName("height"), JsonPropertyOrder(3)] int Height);
