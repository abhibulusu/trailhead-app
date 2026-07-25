# TrailheadApi

Small ASP.NET Core minimal API that backs the camera-scan feature in [trailhead-fitness.html](../trailhead-fitness.html). It exists solely to keep the vision-provider API key off the client — the frontend stays a static, buildless PWA.

## Setup

**Currently wired to Google's Gemini API (free tier)** — `Program.cs` uses `GeminiVisionService` for testing without any billing setup. `AnthropicVisionService` (Claude) is still in the codebase and can be swapped back in by changing the `GeminiVisionService` parameter in `/api/identify-equipment` to `AnthropicVisionService`.

```
dotnet user-secrets set "Gemini:ApiKey" "your-key"
dotnet run
```

Get a free Gemini API key at [aistudio.google.com/apikey](https://aistudio.google.com/apikey) — no billing required to start. Note Google's free tier has tighter rate limits than paid usage, and may use free-tier prompts to improve their models (check their current terms if that matters to you).

Plain `dotnet run` (no `--launch-profile` flag) binds `http://localhost:5218` — this is what `API_BASE` in `trailhead-fitness.html` expects. Passing `--launch-profile https` also brings up `https://localhost:7171`, but you'd need to update `API_BASE` to match and accept the dev-cert warning in your browser, so there's no reason to use it for local testing.

Never put the API key in `appsettings.json` — use `dotnet user-secrets` locally, and an environment variable (`GEMINI_API_KEY` / `ANTHROPIC_API_KEY`) or your host's secret store in production.

### Testing on a phone

`localhost` on a phone means the phone itself, not your PC — so the camera-scan feature won't reach the API unless you point it at your PC's LAN IP instead:

1. Find your PC's LAN IP: `ipconfig` (Windows) → look for `IPv4 Address` under your active adapter (usually `192.168.x.x`).
2. Bind Kestrel to all interfaces instead of just loopback — run with an explicit URL: `dotnet run --urls "http://0.0.0.0:5218"`.
3. Change `API_BASE` in `trailhead-fitness.html` to `http://<your-PC-LAN-IP>:5218`, and open the file on your phone (same Wi-Fi network).
4. Windows Firewall may prompt to allow the connection the first time — allow it for private networks.

## Endpoint

`POST /api/identify-equipment` — `multipart/form-data` with a `photo` field (JPEG/PNG/WebP, max 8 MB).

Response body:

```json
{
  "equipmentId": "legPress",
  "brand": "Life Fitness",
  "machineName": "Seated Leg Press",
  "confidence": "high",
  "note": "Looks like a standard plate-loaded leg press."
}
```

`equipmentId` is always one of the ids in `EquipmentCatalog.KnownIds` (kept in sync with the `EQUIPMENT` array in `trailhead-fitness.html`) or `"unknown"` if the model can't place it.

## CORS

With no `AllowedOrigins` configured, the API allows any origin — fine for local development where the frontend may be opened as a `file://` page. Before deploying publicly, set `AllowedOrigins` in `appsettings.json` (or an environment-specific override) to the real origin(s) serving `trailhead-fitness.html`.
