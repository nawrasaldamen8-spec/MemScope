using MemScope.Core.Contracts;
using MemScope.Core.Engine.Policies;
using MemScope.Core.Models.Simulation;

namespace MemScope.Core.Engine;

/// <summary>
/// Simulates virtual-to-physical address translation with TLB caching and page replacement.
/// </summary>
public sealed class VirtualMemorySimulator : IVirtualMemorySimulator
{
    public SimulationResult Run(SimulationConfig config, IReadOnlyList<long> virtualAddresses)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(virtualAddresses);

        if (virtualAddresses.Count == 0)
        {
            throw new ArgumentException("At least one virtual address is required.", nameof(virtualAddresses));
        }

        int[] pages = ExtractAndValidatePages(config, virtualAddresses);
        IPageReplacementPolicy policy = CreatePolicy(config.Algorithm);

        var frames = CreateInitialFrames(config.FrameCount);
        var pageTable = new Dictionary<int, PageTableEntry>();
        var tlb = new List<TlbEntry>(config.TlbSize);
        var steps = new List<SimulationStep>(virtualAddresses.Count);

        for (int i = 0; i < virtualAddresses.Count; i++)
        {
            steps.Add(ExecuteStep(i, virtualAddresses[i], pages, config, policy, frames, pageTable, tlb));
        }

        SimulationSummary summary = BuildSummary(config, steps);
        EatBreakdown eat = EatCalculator.Calculate(config, steps);
        return new SimulationResult(config, steps, summary, eat);
    }

    public AlgorithmComparisonResult CompareAlgorithms(SimulationConfig config, IReadOnlyList<long> virtualAddresses)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(virtualAddresses);

        ReplacementAlgorithm[] algorithms =
        [
            ReplacementAlgorithm.Fifo,
            ReplacementAlgorithm.Lru,
            ReplacementAlgorithm.Optimal
        ];

        var metrics = new List<AlgorithmMetrics>(algorithms.Length);
        foreach (ReplacementAlgorithm algorithm in algorithms)
        {
            var variantConfig = new SimulationConfig(
                config.VirtualAddressBits,
                config.PageSizeBytes,
                config.FrameCount,
                config.TlbSize,
                config.TlbAccessTimeNs,
                config.RamAccessTimeNs,
                config.PageFaultTimeNs,
                algorithm);

            SimulationResult result = Run(variantConfig, virtualAddresses);
            metrics.Add(new AlgorithmMetrics(algorithm, result.Summary, result.Eat));
        }

        return new AlgorithmComparisonResult(metrics);
    }

    public FrameAnalysisResult AnalyzeOptimalFrames(
        SimulationConfig config,
        IReadOnlyList<long> virtualAddresses,
        int maxFramesToTest)
    {
        return OptimalFramesAnalyzer.Analyze(this, config, virtualAddresses, maxFramesToTest);
    }

    private static SimulationStep ExecuteStep(
        int stepIndex,
        long virtualAddress,
        int[] allPages,
        SimulationConfig config,
        IPageReplacementPolicy policy,
        FrameEntry[] frames,
        Dictionary<int, PageTableEntry> pageTable,
        List<TlbEntry> tlb)
    {
        int pageNumber = allPages[stepIndex];
        long offset = virtualAddress & config.OffsetMask;

        StepOutcome outcome;
        int frameNumber;
        int? evictedPage = null;
        bool evictedFromTlb = false;

        int tlbIndex = config.TlbSize > 0 ? tlb.FindIndex(e => e.PageNumber == pageNumber) : -1;
        if (tlbIndex >= 0)
        {
            outcome = StepOutcome.TlbHit;
            frameNumber = tlb[tlbIndex].FrameNumber;
            tlb[tlbIndex] = tlb[tlbIndex] with { LastUsedStep = stepIndex };
            frames[frameNumber] = frames[frameNumber] with { LastAccessedStep = stepIndex };
        }
        else if (pageTable.TryGetValue(pageNumber, out PageTableEntry? ptEntry) && ptEntry.IsValid && ptEntry.FrameNumber is int existingFrame)
        {
            outcome = StepOutcome.PageHit;
            frameNumber = existingFrame;
            frames[frameNumber] = frames[frameNumber] with { LastAccessedStep = stepIndex };
            UpsertTlb(tlb, config.TlbSize, pageNumber, frameNumber, stepIndex);
        }
        else
        {
            outcome = StepOutcome.PageFault;
            (frameNumber, evictedPage, evictedFromTlb) = HandlePageFault(
                stepIndex, pageNumber, allPages, config, policy, frames, pageTable, tlb);
        }

        double accessTimeNs = ComputeStepAccessTime(config, outcome);
        string narrative = SimulationNarrator.Describe(pageNumber, offset, outcome, frameNumber, evictedPage, evictedFromTlb);

        return new SimulationStep(
            stepIndex,
            virtualAddress,
            pageNumber,
            offset,
            outcome,
            frameNumber,
            evictedPage,
            evictedFromTlb,
            accessTimeNs,
            tlb.ToArray(),
            pageTable.Values.OrderBy(e => e.PageNumber).ToArray(),
            frames.ToArray(),
            narrative);
    }

    private static (int FrameNumber, int? EvictedPage, bool EvictedFromTlb) HandlePageFault(
        int stepIndex,
        int pageNumber,
        int[] allPages,
        SimulationConfig config,
        IPageReplacementPolicy policy,
        FrameEntry[] frames,
        Dictionary<int, PageTableEntry> pageTable,
        List<TlbEntry> tlb)
    {
        int freeFrameIndex = Array.FindIndex(frames, f => f.PageNumber is null);
        int? evictedPage = null;
        bool evictedFromTlb = false;

        if (freeFrameIndex < 0)
        {
            int victimPage = policy.SelectVictimPage(frames, allPages, stepIndex);
            freeFrameIndex = Array.FindIndex(frames, f => f.PageNumber == victimPage);
            evictedPage = victimPage;

            pageTable[victimPage] = new PageTableEntry(victimPage, null, IsValid: false);
            evictedFromTlb = tlb.RemoveAll(e => e.PageNumber == victimPage) > 0;
        }

        frames[freeFrameIndex] = new FrameEntry(freeFrameIndex, pageNumber, stepIndex, stepIndex);
        pageTable[pageNumber] = new PageTableEntry(pageNumber, freeFrameIndex, IsValid: true);
        UpsertTlb(tlb, config.TlbSize, pageNumber, freeFrameIndex, stepIndex);

        return (freeFrameIndex, evictedPage, evictedFromTlb);
    }

    private static void UpsertTlb(List<TlbEntry> tlb, int tlbSize, int pageNumber, int frameNumber, int stepIndex)
    {
        if (tlbSize == 0)
        {
            return;
        }

        int existingIndex = tlb.FindIndex(e => e.PageNumber == pageNumber);
        if (existingIndex >= 0)
        {
            tlb[existingIndex] = new TlbEntry(pageNumber, frameNumber, stepIndex);
            return;
        }

        if (tlb.Count >= tlbSize)
        {
            int lruIndex = 0;
            for (int i = 1; i < tlb.Count; i++)
            {
                if (tlb[i].LastUsedStep < tlb[lruIndex].LastUsedStep)
                {
                    lruIndex = i;
                }
            }
            tlb.RemoveAt(lruIndex);
        }

        tlb.Add(new TlbEntry(pageNumber, frameNumber, stepIndex));
    }

    private static int[] ExtractAndValidatePages(SimulationConfig config, IReadOnlyList<long> virtualAddresses)
    {
        long maxAddress = (1L << config.VirtualAddressBits) - 1L;
        var pages = new int[virtualAddresses.Count];

        for (int i = 0; i < virtualAddresses.Count; i++)
        {
            long addr = virtualAddresses[i];
            if (addr < 0 || addr > maxAddress)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(virtualAddresses),
                    addr,
                    $"Virtual address at index {i} must be between 0 and {maxAddress}.");
            }

            long rawPage = (addr & config.PageMask) >> config.OffsetBits;
            if (rawPage > int.MaxValue)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(virtualAddresses),
                    addr,
                    "Page number exceeds Int32 range.");
            }

            pages[i] = (int)rawPage;
        }

        return pages;
    }

    private static IPageReplacementPolicy CreatePolicy(ReplacementAlgorithm algorithm) => algorithm switch
    {
        ReplacementAlgorithm.Fifo => new FifoReplacementPolicy(),
        ReplacementAlgorithm.Lru => new LruReplacementPolicy(),
        ReplacementAlgorithm.Optimal => new OptimalReplacementPolicy(),
        _ => throw new ArgumentOutOfRangeException(nameof(algorithm), algorithm, "Unsupported replacement algorithm.")
    };

    private static FrameEntry[] CreateInitialFrames(int frameCount)
    {
        var frames = new FrameEntry[frameCount];
        for (int i = 0; i < frameCount; i++)
        {
            frames[i] = new FrameEntry(i, null, -1, -1);
        }
        return frames;
    }

    private static double ComputeStepAccessTime(SimulationConfig config, StepOutcome outcome)
    {
        double tlbTime = config.TlbSize > 0 ? config.TlbAccessTimeNs : 0;
        return outcome switch
        {
            StepOutcome.TlbHit => tlbTime + config.RamAccessTimeNs,
            StepOutcome.PageHit => tlbTime + (2 * config.RamAccessTimeNs),
            StepOutcome.PageFault => tlbTime + (2 * config.RamAccessTimeNs) + config.PageFaultTimeNs,
            _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, null)
        };
    }

    private static SimulationSummary BuildSummary(SimulationConfig config, IReadOnlyList<SimulationStep> steps)
    {
        int total = steps.Count;
        int tlbHits = steps.Count(s => s.Outcome == StepOutcome.TlbHit);
        int pageHits = steps.Count(s => s.Outcome == StepOutcome.PageHit);
        int pageFaults = steps.Count(s => s.Outcome == StepOutcome.PageFault);
        int tlbMisses = total - tlbHits;
        double hitRatio = (double)(tlbHits + pageHits) / total;
        double pageFaultRate = (double)pageFaults / total;
        bool isThrashing = total > config.FrameCount && pageFaultRate >= 0.5;

        return new SimulationSummary(
            total,
            tlbHits,
            tlbMisses,
            pageHits,
            pageFaults,
            hitRatio,
            pageFaultRate,
            isThrashing);
    }
}
