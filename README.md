# Trailhead

**Title:** Trailhead — Gym Workout Builder
**Start & End Date:** July 2026 – Present
**Project URL:** https://github.com/abhibulusu/trailhead-app

## Description

Trailhead is a mobile-first web app that takes the guesswork out of walking into an unfamiliar gym. Users tap the equipment they see on the floor (or snap a photo and let the camera scan identify it), pick a focus for the day (full body, upper body, lower body, or just getting moving), and Trailhead builds a guided workout route with step-by-step instructions and form tips for each exercise. A visual trail indicator tracks progress through the flow.

An optional Google Sign-In personalizes the experience; a Profile & Stats panel calculates estimated daily maintenance calories from age/sex/height/weight/activity level (Mifflin-St Jeor equation) and uses activity level to pre-select a sensible default workout focus. Users can save multiple named gyms with their own equipment lists — tapping a saved gym's chip on step 1 instantly pre-fills the floor instead of re-tapping everything — and completed workouts are logged to a local history visible in the profile panel.

## Tech

The frontend ([trailhead-fitness.html](trailhead-fitness.html)) is a single-file HTML/CSS/JavaScript progressive web app (PWA) — no build step required. Equipment and workout data are defined client-side, with workout selection logic that mixes exercises by movement pattern (squat, hinge, push, pull, core, cardio) based on the user's goal and available equipment.

**Everything account-related (profile, saved gyms, workout history, Google identity) lives only in the browser's `localStorage`** — there is no backend database or server-side accounts. Google Sign-In only personalizes the greeting (name/photo); it does not sync data across devices or browsers. See "Setting up Google Sign-In" below.

### Setting up Google Sign-In

Sign-in is entirely optional — every other feature (equipment tapping, camera scan, profile/calories, saved gyms, workout history) works fully without it. Without a real Client ID configured, the sign-in button area just shows a "needs setup" note.

To enable it:

1. Go to [console.cloud.google.com/apis/credentials](https://console.cloud.google.com/apis/credentials) (create a project first if you don't have one).
2. **Create Credentials → OAuth client ID → Web application.**
3. Under **Authorized JavaScript origins**, add the exact origin you'll serve this page from (e.g. `http://localhost:8080`). **Google Identity Services requires the page be served over http(s) — it will not initialize if you open `trailhead-fitness.html` directly as a `file://` page.** A quick way to serve it locally: `python -m http.server 8080` (or any static file server) from the `trailhead-app` folder, then open `http://localhost:8080/trailhead-fitness.html`.
4. Copy the generated Client ID (`....apps.googleusercontent.com`) and paste it into the `GOOGLE_CLIENT_ID` constant near the top of the `<script>` block in `trailhead-fitness.html`.

The optional camera-scan feature ("Scan equipment with camera" on step 1) is backed by a small ASP.NET Core minimal API — [TrailheadApi](TrailheadApi) — that proxies the photo to a vision API to identify the equipment's brand and machine type, then maps it to one of Trailhead's known equipment ids. This exists because sending photos straight to a vision API from client-side JS would expose the API key; manual equipment tapping still works with zero backend if you don't run the API.

Currently wired to **Google Gemini's free tier** for testing (no billing setup needed) — see [TrailheadApi/README.md](TrailheadApi/README.md) for how to swap back to Claude.

### Running the camera-scan backend

```
cd TrailheadApi
dotnet user-secrets set "Gemini:ApiKey" "your-key"
dotnet run
```

The API listens on `http://localhost:5218` by default — that's what `API_BASE` in [trailhead-fitness.html](trailhead-fitness.html) expects. If you change the port, testing on a phone, or deploy elsewhere, see [TrailheadApi/README.md](TrailheadApi/README.md) and update `API_BASE` near the top of the `<script>` block in [trailhead-fitness.html](trailhead-fitness.html) to match.
