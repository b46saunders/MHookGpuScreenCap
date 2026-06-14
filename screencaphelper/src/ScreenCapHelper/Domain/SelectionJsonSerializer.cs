using System.Text.Json;

namespace ScreenCapHelper.Domain;

public static class SelectionJsonSerializer
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = false,
    };

    public static string Serialize(SelectionResult selection)
    {
        return JsonSerializer.Serialize(selection, Options);
    }
}
