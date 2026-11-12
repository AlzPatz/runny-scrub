namespace RunnyScrub.Scenes;

/// <summary>
/// What the platform builder plans a new platform for (<see cref="PlatformBuilder.Planner"/>): the run speed and the
/// difficulty at the moment the runner reaches the take-off edge (the builder's <c>PlatformFurthestRight</c>).
/// </summary>
public interface IRampPlanner
{
    /// <summary>The (speed, difficulty) the runner will have at <paramref name="takeOffX"/>.</summary>
    (double Speed, double Difficulty) PlanAt(double takeOffX);
}

/// <summary>
/// The game's planner: from the ramp time now (<c>rampTime</c>) and the runner's x now (<c>runnerX</c>), the arrival
/// time at the take-off edge by <see cref="DifficultyRamp.ArrivalTime"/>, and
/// the ramp's speed and difficulty then. Pure: draws nothing from any stream.
/// </summary>
public sealed class RampPlanner(DifficultyRamp ramp, Func<double> rampTime, Func<double> runnerX) : IRampPlanner
{
    public (double Speed, double Difficulty) PlanAt(double takeOffX)
    {
        var tNow = rampTime();
        var tArrival = ramp.ArrivalTime(tNow, takeOffX - runnerX());
        return (ramp.Speed(tArrival), ramp.Difficulty(tArrival));
    }
}
