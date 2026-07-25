using System.Text;
using System.Text.Json;

namespace TrailheadApi;

class AnthropicVisionService(HttpClient http, IConfiguration config, ILogger<AnthropicVisionService> logger)
{
    public async Task<EquipmentIdentification> IdentifyAsync(byte[] imageBytes, string mediaType, CancellationToken ct)
    {
        var apiKey = config["Anthropic:ApiKey"] ?? Environment.GetEnvironmentVariable("ANTHROPIC_API_KEY");
        if (string.IsNullOrWhiteSpace(apiKey))
            throw new InvalidOperationException("Anthropic API key is not configured. Set Anthropic:ApiKey (user-secrets) or the ANTHROPIC_API_KEY environment variable.");

        var model = config["Anthropic:Model"] ?? "claude-haiku-4-5-20251001";

        var payload = new
        {
            model,
            max_tokens = 300,
            messages = new object[]
            {
                new
                {
                    role = "user",
                    content = new object[]
                    {
                        new
                        {
                            type = "image",
                            source = new
                            {
                                type = "base64",
                                media_type = mediaType,
                                data = Convert.ToBase64String(imageBytes)
                            }
                        },
                        new { type = "text", text = EquipmentIdentificationParser.BuildPrompt() }
                    }
                }
            }
        };

        using var request = new HttpRequestMessage(HttpMethod.Post, "v1/messages");
        request.Headers.Add("x-api-key", apiKey);
        request.Headers.Add("anthropic-version", "2023-06-01");
        request.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");

        using var response = await http.SendAsync(request, ct);
        var body = await response.Content.ReadAsStringAsync(ct);

        if (!response.IsSuccessStatusCode)
        {
            logger.LogError("Anthropic API call failed ({Status}): {Body}", response.StatusCode, body);
            throw new InvalidOperationException($"Vision provider returned {(int)response.StatusCode}.");
        }

        using var doc = JsonDocument.Parse(body);
        var text = doc.RootElement.GetProperty("content")[0].GetProperty("text").GetString() ?? "";

        return EquipmentIdentificationParser.Parse(text);
    }
}
