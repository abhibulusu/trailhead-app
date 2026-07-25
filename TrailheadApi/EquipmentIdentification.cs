using System.Text.Json;
using System.Text.Json.Serialization;

namespace TrailheadApi;

public record EquipmentIdentification(
    string EquipmentId,
    string? Brand,
    string MachineName,
    string Confidence,
    string Note);

static class EquipmentIdentificationParser
{
    public const string PromptJsonShape = """{"equipmentId": "...", "brand": "..." or null, "machineName": "...", "confidence": "high"|"medium"|"low", "note": "one short friendly sentence for the user"}""";

    public static string BuildPrompt()
    {
        var knownIds = string.Join(", ", EquipmentCatalog.KnownIds);
        return $"""
            You are helping identify gym equipment from a photo so a workout app can suggest exercises.
            Look at the image and identify the single piece of equipment it most prominently shows.

            Only choose "equipmentId" from this exact list: {knownIds}.
            If nothing in the photo clearly matches one of these, or the photo doesn't show gym equipment,
            set "equipmentId" to "unknown".

            Also try to read any visible brand name or logo on the machine (e.g. Life Fitness, Hammer Strength,
            Precor, Technogym, Cybex, Matrix, Nautilus), and give a natural, human-readable machine name
            (e.g. "Seated Leg Press").

            Respond with ONLY a JSON object, no markdown fences and no other text, in exactly this shape:
            {PromptJsonShape}
            """;
    }

    public static EquipmentIdentification Parse(string text)
    {
        var jsonStart = text.IndexOf('{');
        var jsonEnd = text.LastIndexOf('}');
        if (jsonStart < 0 || jsonEnd < jsonStart)
            return Fallback();

        var jsonSlice = text[jsonStart..(jsonEnd + 1)];
        try
        {
            var parsed = JsonSerializer.Deserialize<RawIdentification>(jsonSlice, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
                ?? throw new JsonException("null result");

            var equipmentId = EquipmentCatalog.IsKnown(parsed.EquipmentId) ? parsed.EquipmentId! : EquipmentCatalog.Unknown;

            return new EquipmentIdentification(
                equipmentId,
                string.IsNullOrWhiteSpace(parsed.Brand) ? null : parsed.Brand,
                string.IsNullOrWhiteSpace(parsed.MachineName) ? "Unrecognized equipment" : parsed.MachineName,
                parsed.Confidence is "high" or "medium" or "low" ? parsed.Confidence : "low",
                string.IsNullOrWhiteSpace(parsed.Note) ? "Take a look and confirm this is right." : parsed.Note);
        }
        catch (JsonException)
        {
            return Fallback();
        }
    }

    private static EquipmentIdentification Fallback() =>
        new(EquipmentCatalog.Unknown, null, "Unrecognized equipment", "low", "Couldn't make sense of that photo — try adding it manually.");

    private record RawIdentification(
        [property: JsonPropertyName("equipmentId")] string? EquipmentId,
        [property: JsonPropertyName("brand")] string? Brand,
        [property: JsonPropertyName("machineName")] string? MachineName,
        [property: JsonPropertyName("confidence")] string? Confidence,
        [property: JsonPropertyName("note")] string? Note);
}
