using MemScope.Core.Models.Simulation;

namespace MemScope.UI.State;

internal static class SimulationTiming
{
    public const double MinSpeed = 0.0;
    public const double MaxSpeed = 3.0;
    public const double DefaultSpeed = 0.2;
    private const double BaseBufferMs = 350.0;

    public static double ClampSpeed(double speedMultiplier) =>
        Math.Clamp(speedMultiplier, MinSpeed, MaxSpeed);

    public static double GetBaseSegmentMs(StepOutcome outcome) =>
        outcome == StepOutcome.PageFault ? 850.0 : 550.0;

    public static double GetBaseStepDurationMs(StepOutcome outcome) =>
        (GetSegmentCount(outcome) * GetBaseSegmentMs(outcome)) + BaseBufferMs;

    public static int GetSegmentCount(StepOutcome outcome) => outcome switch
    {
        StepOutcome.TlbHit => 2,
        StepOutcome.PageHit => 3,
        StepOutcome.PageFault => 4,
        _ => 2
    };
}
