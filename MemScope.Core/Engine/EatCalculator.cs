using System.Globalization;
using MemScope.Core.Models.Simulation;

namespace MemScope.Core.Engine;

internal static class EatCalculator
{
    public static EatBreakdown Calculate(SimulationConfig config, IReadOnlyList<SimulationStep> steps)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(steps);

        if (steps.Count == 0)
        {
            throw new ArgumentException("At least one simulation step is required to calculate EAT.", nameof(steps));
        }

        int total = steps.Count;
        int tlbHits = steps.Count(step => step.Outcome == StepOutcome.TlbHit);
        int pageHits = steps.Count(step => step.Outcome == StepOutcome.PageHit);
        int pageFaults = steps.Count(step => step.Outcome == StepOutcome.PageFault);

        double tlbHitRate = (double)tlbHits / total;
        double pageHitRate = (double)pageHits / total;
        double pageFaultRate = (double)pageFaults / total;

        double tlbTime = config.TlbSize > 0 ? config.TlbAccessTimeNs : 0;
        double tlbHitCost = tlbTime + config.RamAccessTimeNs;
        double pageHitCost = tlbTime + (2 * config.RamAccessTimeNs);
        double pageFaultCost = tlbTime + (2 * config.RamAccessTimeNs) + config.PageFaultTimeNs;

        double eatNs = (tlbHitRate * tlbHitCost)
            + (pageHitRate * pageHitCost)
            + (pageFaultRate * pageFaultCost);

        string summary = string.Format(
            CultureInfo.InvariantCulture,
            "({0:P1} × {1:N0} ns) + ({2:P1} × {3:N0} ns) + ({4:P1} × {5:N0} ns) = {6:N2} ns",
            tlbHitRate, tlbHitCost,
            pageHitRate, pageHitCost,
            pageFaultRate, pageFaultCost,
            eatNs);

        return new EatBreakdown(tlbHitRate, pageFaultRate, eatNs, summary);
    }
}
