namespace GarminDashboard.Services;

/// <summary>Hält den Trainingsplan, vorerst nur im Arbeitsspeicher.</summary>
public class TrainingPlan(MockTrainingPlan mock)
{
    private readonly List<Workout> _workouts = [.. mock.GetWorkouts(DateOnly.FromDateTime(DateTime.Now))];
    private readonly Lock _lock = new();

    public IReadOnlyList<Workout> Workouts
    {
        get
        {
            lock (_lock)
            {
                return _workouts.OrderBy(w => w.Date).ToList();
            }
        }
    }

    public void SetStatus(Workout workout, WorkoutStatus status)
    {
        lock (_lock)
        {
            var index = _workouts.IndexOf(workout);
            if (index >= 0)
            {
                _workouts[index] = workout with { Status = status };
            }
        }
    }
}
