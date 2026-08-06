namespace TrailheadApi.Models;

public class User
{
    public string Id { get; set; } = "";
    public string Email { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public UserProfile? Profile { get; set; }
    public List<Gym> Gyms { get; set; } = new();
    public List<Workout> Workouts { get; set; } = new();
}

public class UserProfile
{
    public int? Age { get; set; }
    public string? Sex { get; set; }
    public int? HeightFt { get; set; }
    public int? HeightIn { get; set; }
    public double? WeightLb { get; set; }
    public string? ActivityLevel { get; set; }
    public int? MaintenanceCalories { get; set; }
}

public class Gym
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public List<string> Equipment { get; set; } = new();
}

public class Workout
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
    public List<WorkoutItem> Items { get; set; } = new();
}

public class WorkoutItem
{
    public string EquipmentId { get; set; } = "";
    public string Source { get; set; } = "manual";
    public string? MachineName { get; set; }
    public string? Brand { get; set; }
    public string? Confidence { get; set; }
    public DateTimeOffset Timestamp { get; set; }
}
