namespace TrailheadApi;

public record AuthRequest(string Email, string Password);
public record UserSummary(string Id, string Email);
public record AuthResponse(string Token, UserSummary User);
public record ErrorResponse(string Error);

public static class AuthEndpoints
{
    public static void MapAuthEndpoints(this WebApplication app)
    {
        app.MapPost("/api/register", async (AuthRequest req, UserStore store, TokenService tokens) =>
        {
            var email = (req.Email ?? "").Trim().ToLowerInvariant();
            if (email.Length == 0 || !email.Contains('@'))
                return Results.BadRequest(new ErrorResponse("A valid email is required."));
            if (string.IsNullOrEmpty(req.Password) || req.Password.Length < 8)
                return Results.BadRequest(new ErrorResponse("Password must be at least 8 characters."));

            if (await store.FindByEmailAsync(email) is not null)
                return Results.Conflict(new ErrorResponse("An account with that email already exists."));

            var hash = BCrypt.Net.BCrypt.HashPassword(req.Password);
            var user = await store.CreateAsync(email, hash);
            var token = tokens.IssueToken(user);
            return Results.Created("/api/me", new AuthResponse(token, new UserSummary(user.Id, user.Email)));
        });

        app.MapPost("/api/login", async (AuthRequest req, UserStore store, TokenService tokens) =>
        {
            var email = (req.Email ?? "").Trim().ToLowerInvariant();
            var user = await store.FindByEmailAsync(email);
            if (user is null || !BCrypt.Net.BCrypt.Verify(req.Password ?? "", user.PasswordHash))
                return Results.Json(new ErrorResponse("Invalid email or password."), statusCode: StatusCodes.Status401Unauthorized);

            var token = tokens.IssueToken(user);
            return Results.Ok(new AuthResponse(token, new UserSummary(user.Id, user.Email)));
        });
    }
}
