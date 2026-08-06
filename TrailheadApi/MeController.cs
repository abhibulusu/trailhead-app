using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using TrailheadApi.Models;

namespace TrailheadApi;

public record GymRequest(string? Id, string Name, List<string>? Equipment);
public record WorkoutItemRequest(string EquipmentId, string? Source, string? MachineName, string? Brand, string? Confidence);
public record WorkoutRequest(string? WorkoutId, string? Name, List<WorkoutItemRequest>? Items, WorkoutItemRequest? Item);

public static class MeEndpoints
{
    public static void MapMeEndpoints(this WebApplication app)
    {
        var me = app.MapGroup("/api/me").RequireAuthorization();

        me.MapGet("/", async (ClaimsPrincipal principal, UserStore store) =>
        {
            var user = await RequireUserAsync(principal, store);
            return user is null
                ? Results.Unauthorized()
                : Results.Ok(new { user.Id, user.Email, user.Profile });
        });

        me.MapGet("/gyms", async (ClaimsPrincipal principal, UserStore store) =>
        {
            var user = await RequireUserAsync(principal, store);
            return user is null ? Results.Unauthorized() : Results.Ok(user.Gyms);
        });

        me.MapPost("/gyms", async (ClaimsPrincipal principal, UserStore store, GymRequest req) =>
        {
            var userId = GetUserId(principal);
            if (userId is null) return Results.Unauthorized();
            if (string.IsNullOrWhiteSpace(req.Name))
                return Results.BadRequest(new ErrorResponse("Gym name is required."));

            Gym? saved = null;
            var ok = await store.MutateAsync(userId, user =>
            {
                var existing = req.Id is not null ? user.Gyms.FirstOrDefault(g => g.Id == req.Id) : null;
                if (existing is not null)
                {
                    existing.Name = req.Name.Trim();
                    existing.Equipment = req.Equipment ?? new();
                    saved = existing;
                }
                else
                {
                    saved = new Gym { Id = Guid.NewGuid().ToString("N"), Name = req.Name.Trim(), Equipment = req.Equipment ?? new() };
                    user.Gyms.Add(saved);
                }
            });
            return !ok ? Results.Unauthorized() : Results.Created($"/api/me/gyms/{saved!.Id}", saved);
        });

        me.MapGet("/workouts", async (ClaimsPrincipal principal, UserStore store) =>
        {
            var user = await RequireUserAsync(principal, store);
            return user is null ? Results.Unauthorized() : Results.Ok(user.Workouts);
        });

        // Also doubles as the scan-confirm endpoint: pass workoutId + item to append a single
        // identified piece of equipment to an existing workout instead of creating a new one.
        me.MapPost("/workouts", async (ClaimsPrincipal principal, UserStore store, WorkoutRequest req) =>
        {
            var userId = GetUserId(principal);
            if (userId is null) return Results.Unauthorized();

            Workout? result = null;
            var workoutNotFound = false;
            var ok = await store.MutateAsync(userId, user =>
            {
                if (req.WorkoutId is not null)
                {
                    var workout = user.Workouts.FirstOrDefault(w => w.Id == req.WorkoutId);
                    if (workout is null) { workoutNotFound = true; return; }
                    if (req.Item is not null) workout.Items.Add(ToWorkoutItem(req.Item));
                    result = workout;
                }
                else
                {
                    var workout = new Workout
                    {
                        Id = Guid.NewGuid().ToString("N"),
                        Name = string.IsNullOrWhiteSpace(req.Name) ? "Workout" : req.Name.Trim(),
                        CreatedAt = DateTimeOffset.UtcNow,
                        Items = (req.Items ?? new()).Select(ToWorkoutItem).ToList()
                    };
                    if (req.Item is not null) workout.Items.Add(ToWorkoutItem(req.Item));
                    user.Workouts.Add(workout);
                    result = workout;
                }
            });

            if (!ok) return Results.Unauthorized();
            if (workoutNotFound) return Results.NotFound(new ErrorResponse("Workout not found."));
            return Results.Created($"/api/me/workouts/{result!.Id}", result);
        });
    }

    private static WorkoutItem ToWorkoutItem(WorkoutItemRequest r) => new()
    {
        EquipmentId = r.EquipmentId,
        Source = string.IsNullOrWhiteSpace(r.Source) ? "manual" : r.Source,
        MachineName = r.MachineName,
        Brand = r.Brand,
        Confidence = r.Confidence,
        Timestamp = DateTimeOffset.UtcNow
    };

    private static string? GetUserId(ClaimsPrincipal principal) =>
        principal.FindFirstValue(JwtRegisteredClaimNames.Sub) ?? principal.FindFirstValue(ClaimTypes.NameIdentifier);

    private static async Task<User?> RequireUserAsync(ClaimsPrincipal principal, UserStore store)
    {
        var id = GetUserId(principal);
        return id is null ? null : await store.FindByIdAsync(id);
    }
}
