using System.Globalization;
using MemScope.Core.Contracts;
using MemScope.Core.Models.Simulation;

namespace MemScope.Core.Engine;

/// <summary>
/// Generates preset, random, and user-supplied virtual address workloads.
/// </summary>
public sealed class WorkloadGenerator : IWorkloadGenerator
{
    private static readonly char[] Separators = [',', ';', ' ', '\t', '\r', '\n'];
    private static readonly int[] BeladysPages = [1, 2, 3, 4, 1, 2, 5, 1, 2, 3, 4, 5];

    public IReadOnlyList<long> GeneratePreset(WorkloadPreset preset, SimulationConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);

        long maxPage = GetMaxPageNumber(config);
        int[] pages = preset switch
        {
            WorkloadPreset.BeladysAnomaly => BuildBeladysPages(maxPage),
            WorkloadPreset.Thrashing => BuildThrashingPages(config.FrameCount, maxPage),
            WorkloadPreset.LocalityOfReference => BuildLocalityPages(config.FrameCount, maxPage),
            _ => throw new ArgumentOutOfRangeException(nameof(preset), preset, "Unsupported workload preset.")
        };

        return pages.Select(p => (long)p * config.PageSizeBytes).ToArray();
    }

    public IReadOnlyList<long> GenerateRandom(SimulationConfig config, int length, int? seed = null)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentOutOfRangeException.ThrowIfLessThan(length, 1);

        Random random = seed.HasValue ? new Random(seed.Value) : Random.Shared;
        long exclusiveMax = 1L << config.VirtualAddressBits;

        var addresses = new long[length];
        for (int i = 0; i < length; i++)
        {
            addresses[i] = random.NextInt64(0, exclusiveMax);
        }

        return addresses;
    }

    public bool TryParseReferenceString(
        string input,
        SimulationConfig config,
        out IReadOnlyList<long> addresses,
        out string? errorMessage,
        bool inputIsPageNumbers = false)
    {
        ArgumentNullException.ThrowIfNull(config);

        addresses = [];
        if (string.IsNullOrWhiteSpace(input))
        {
            errorMessage = "Reference string cannot be empty.";
            return false;
        }

        string[] tokens = input.Split(Separators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (tokens.Length == 0)
        {
            errorMessage = "Reference string contains no valid entries.";
            return false;
        }

        long maxAddress = (1L << config.VirtualAddressBits) - 1L;
        long maxPage = GetMaxPageNumber(config);
        var parsed = new long[tokens.Length];

        for (int i = 0; i < tokens.Length; i++)
        {
            if (!TryParseToken(tokens[i], out long value))
            {
                errorMessage = $"Invalid number '{tokens[i]}' at position {i + 1}. Use decimal or 0x hex.";
                return false;
            }

            if (inputIsPageNumbers)
            {
                if (value < 0 || value > maxPage)
                {
                    errorMessage = $"Page number {value} at position {i + 1} is out of range (0..{maxPage}).";
                    return false;
                }

                parsed[i] = value * config.PageSizeBytes;
                continue;
            }

            if (value < 0 || value > maxAddress)
            {
                errorMessage = $"Virtual address {value} at position {i + 1} is out of range (0..{maxAddress}).";
                return false;
            }

            parsed[i] = value;
        }

        addresses = parsed;
        errorMessage = null;
        return true;
    }

    private static bool TryParseToken(string token, out long value)
    {
        if (token.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            return long.TryParse(token.AsSpan(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value);
        }

        return long.TryParse(token, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
    }

    private static long GetMaxPageNumber(SimulationConfig config)
    {
        int cappedVpnBits = Math.Min(config.VpnBits, 30);
        return (1L << cappedVpnBits) - 1L;
    }

    private static int[] BuildBeladysPages(long maxPage)
    {
        if (maxPage < 5)
        {
            throw new ArgumentException("Virtual address space must support at least page 5 for Belady's Anomaly preset.");
        }

        return BeladysPages;
    }

    private static int[] BuildThrashingPages(int frameCount, long maxPage)
    {
        int workingSetSize = (int)Math.Min(frameCount + 2L, maxPage + 1L);
        if (workingSetSize <= frameCount)
        {
            throw new ArgumentException("Virtual address space is too small to exceed the configured frame count.");
        }

        const int cycles = 3;
        var pages = new int[workingSetSize * cycles];
        for (int i = 0; i < pages.Length; i++)
        {
            pages[i] = i % workingSetSize;
        }

        return pages;
    }

    private static int[] BuildLocalityPages(int frameCount, long maxPage)
    {
        int hotSetSize = (int)Math.Max(1, Math.Min(frameCount, maxPage + 1L));
        int coldPage = hotSetSize <= maxPage ? hotSetSize : 0;

        var pages = new List<int>(16);
        for (int round = 0; round < 3; round++)
        {
            for (int p = 0; p < hotSetSize; p++)
            {
                pages.Add(p);
                pages.Add(p);
            }
            pages.Add(coldPage);
        }

        return pages.ToArray();
    }
}
