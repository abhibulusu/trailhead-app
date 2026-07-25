using System.Text;
using System.Text.Json;

namespace TrailheadApi;

// Uses Google's Gemini API (free tier via Google AI Studio: https://aistudio.google.com/apikey)
// as a no-cost stand-in for the Anthropic vision call, for testing the camera-scan flow.
class GeminiVisionService(HttpClient http, IConfiguration config, ILogger<GeminiVisionService> logger)
{
    public async Task<EquipmentIdentification> IdentifyAsync(byte[] imageBytes, string mediaType, CancellationToken ct)
    {
        var apiKey = config["Gemini:ApiKey"] ?? Environment.GetEnvironmentVariable("GEMINI_API_KEY");
        if (string.IsNullOrWhiteSpace(apiKey))
            throw new InvalidOperationException("Gemini API key is not configured. Set Gemini:ApiKey (user-secrets) or the GEMINI_API_KEY environment variable. Get a free key at https://aistudio.google.com/apikey.");

        var model = config["Gemini:Model"] ?? "gemini-flash-latest";

        var payload = new
        {
            contents = new object[]
            {
                new
                {
                    parts = new object[]
                    {
                        new { text = EquipmentIdentificationParser.BuildPrompt() },
                        new
                        {
                            inline_data = new
                            {
                                mime_type = mediaType,
                                data = Convert.ToBase64String(imageBytes)
                            }
                        }
                    }
                }
            },
            generationConfig = new { response_mime_type = "application/json" }
        };

        using var request = new HttpRequestMessage(HttpMethod.Post, $"v1beta/models/{model}:generateContent");
        request.Headers.Add("x-goog-api-key", apiKey);
        request.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");

        using var response = await http.SendAsync(request, ct);
        var body = await response.Content.ReadAsStringAsync(ct);

        if (!response.IsSuccessStatusCode)
        {
            logger.LogError("Gemini API call failed ({Status}): {Body}", response.StatusCode, body);
            throw new InvalidOperationException($"Vision provider returned {(int)response.StatusCode}.");
        }

        using var doc = JsonDocument.Parse(body);
        var text = doc.RootElement
            .GetProperty("candidates")[0]
            .GetProperty("content")
            .GetProperty("parts")[0]
            .GetProperty("text")
            .GetString() ?? "";

        return EquipmentIdentificationParser.Parse(text);
    }
}
