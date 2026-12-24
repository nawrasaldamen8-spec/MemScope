using MemScope.Core.Engine;
using MemScope.Core.Models.Simulation;

namespace MemScope.Core.Tests;

public sealed class EatCalculatorTests
{
    [Fact]
    public void Calculate_ComputesExpectedEffectiveAccessTime()
    {
        var config = new SimulationConfig(
            tlbSize: 4,
            tlbAccessTimeNs: 10,
            ramAccessTimeNs: 100,
            pageFaultTimeNs: 1000);

        SimulationStep[] steps =
        [
            CreateStep(0, StepOutcome.TlbHit),
            CreateStep(1, StepOutcome.TlbHit),
            CreateStep(2, StepOutcome.PageHit),
            CreateStep(3, StepOutcome.PageFault)
        ];

        EatBreakdown result = EatCalculator.Calculate(config, steps);

        // 0.5 * (10+100) + 0.25 * (10+200) + 0.25 * (10+200+1000) = 55 + 52.5 + 302.5 = 410
        Assert.Equal(0.5, result.TlbHitRate, precision: 6);
        Assert.Equal(0.25, result.PageFaultRate, precision: 6);
        Assert.Equal(410.0, result.EffectiveAccessTimeNs, precision: 6);
        Assert.Contains("410.00 ns", result.FormulaSummary);
    }

    [Fact]
    public void Calculate_WithEmptySteps_ThrowsArgumentException()
    {
        var config = new SimulationConfig();
        Assert.Throws<ArgumentException>(() => EatCalculator.Calculate(config, []));
    }

    private static SimulationStep CreateStep(int index, StepOutcome outcome) =>
        new(index, 0, 0, 0, outcome, 0, null, false, 0, [], [], [], string.Empty);
}
