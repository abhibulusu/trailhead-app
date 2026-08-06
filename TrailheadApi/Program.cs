using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using TrailheadApi;

const long MaxPhotoBytes = 8 * 1024 * 1024; // 8 MB
var allowedMediaTypes = new HashSet<string> { "image/jpeg", "image/png", "image/webp" };

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddHttpClient<AnthropicVisionService>(client =>
{
    client.BaseAddress = new Uri("https://api.anthropic.com/");
    client.Timeout = TimeSpan.FromSeconds(20);
});

// Active provider for now — Gemini's free tier, for testing without an Anthropic API key.
// Swap the endpoint below back to AnthropicVisionService to switch providers.
builder.Services.AddHttpClient<GeminiVisionService>(client =>
{
    client.BaseAddress = new Uri("https://generativelanguage.googleapis.com/");
    client.Timeout = TimeSpan.FromSeconds(20);
});

builder.Services.AddCors(options =>
{
    options.AddPolicy("Trailhead", policy =>
    {
        var origins = builder.Configuration.GetSection("AllowedOrigins").Get<string[]>();
        if (origins is { Length: > 0 })
            policy.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod();
        else
            policy.SetIsOriginAllowed(_ => true).AllowAnyHeader().AllowAnyMethod(); // dev fallback: no origins configured
    });
});

// JWT signing key — set via `dotnet user-secrets set "Jwt:Secret" "<value>"` locally, or the
// JWT__SECRET environment variable in production, so it survives restarts and is shared across
// instances. Falling back to a random key keeps the API usable out of the box for local testing,
// but every issued token stops validating the moment the process restarts.
var jwtSecret = builder.Configuration["Jwt:Secret"];
if (string.IsNullOrWhiteSpace(jwtSecret))
{
    jwtSecret = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
    Console.WriteLine("WARNING: Jwt:Secret is not configured — using a temporary signing key for this run. " +
        "Existing tokens will stop working on restart. Set it via `dotnet user-secrets set Jwt:Secret <value>`.");
}
var jwtKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret));

builder.Services.AddSingleton(new TokenService(jwtKey));
builder.Services.AddSingleton<UserStore>();

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = jwtKey,
            ValidateIssuer = false,
            ValidateAudience = false,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(2)
        };
    });
builder.Services.AddAuthorization();

var app = builder.Build();

app.UseCors("Trailhead");
app.UseAuthentication();
app.UseAuthorization();

app.MapAuthEndpoints();
app.MapMeEndpoints();

app.MapGet("/", () => "Trailhead API is running.");

app.MapPost("/api/identify-equipment", async (HttpRequest request, GeminiVisionService vision, ILogger<Program> logger, CancellationToken ct) =>
{
    if (!request.HasFormContentType)
        return Results.BadRequest(new { error = "Send the photo as multipart/form-data with a 'photo' field." });

    var form = await request.ReadFormAsync(ct);
    var photo = form.Files["photo"];
    if (photo is null || photo.Length == 0)
        return Results.BadRequest(new { error = "Missing 'photo' file." });

    if (photo.Length > MaxPhotoBytes)
        return Results.BadRequest(new { error = "Photo is too large. Please keep it under 8 MB." });

    var mediaType = photo.ContentType.ToLowerInvariant();
    if (!allowedMediaTypes.Contains(mediaType))
        return Results.BadRequest(new { error = "Unsupported image type. Use JPEG, PNG, or WebP." });

    using var stream = new MemoryStream();
    await photo.CopyToAsync(stream, ct);

    try
    {
        var result = await vision.IdentifyAsync(stream.ToArray(), mediaType, ct);
        return Results.Ok(result);
    }
    // Catches everything the vision call can throw (timeouts, rate limits, malformed/safety-filtered
    // responses missing the expected shape) — not just the narrow case GeminiVisionService itself
    // recognizes. Without this, those failures escaped as unhandled exceptions with no exception
    // middleware configured, which skips CORS header attachment and makes the browser report a
    // perfectly-running API as an opaque network failure indistinguishable from "server is down".
    // Excludes the case where the caller's own request was cancelled (browser navigated away) —
    // nothing to respond to there.
    catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
    {
        logger.LogError(ex, "Equipment identification failed");
        var message = ex is InvalidOperationException
            ? ex.Message
            : "The vision provider didn't return a usable response. Try again, or add the equipment manually.";
        return Results.Problem(message, statusCode: StatusCodes.Status502BadGateway);
    }
});

app.Run();
