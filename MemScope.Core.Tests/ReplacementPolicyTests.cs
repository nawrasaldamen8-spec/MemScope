using MemScope.Core.Engine.Policies;
using MemScope.Core.Models.Simulation;

namespace MemScope.Core.Tests;

public sealed class ReplacementPolicyTests
{
    [Fact]
    public void FifoPolicy_SelectsOldestLoadedFrame()
    {
        var policy = new FifoReplacementPolicy();
        FrameEntry[] frames =
        [
            new(0, PageNumber: 10, LoadedAtStep: 3, LastAccessedStep: 9),
            new(1, PageNumber: 20, LoadedAtStep: 1, LastAccessedStep: 10),
            new(2, PageNumber: 30, LoadedAtStep: 2, LastAccessedStep: 5)
        ];

        int victim = policy.SelectVictimPage(frames, [10, 20, 30], 0);

        Assert.Equal(20, victim);
    }

    [Fact]
    public void LruPolicy_SelectsLeastRecentlyAccessedFrame()
    {
        var policy = new LruReplacementPolicy();
        FrameEntry[] frames =
        [
            new(0, PageNumber: 10, LoadedAtStep: 1, LastAccessedStep: 8),
            new(1, PageNumber: 20, LoadedAtStep: 2, LastAccessedStep: 4),
            new(2, PageNumber: 30, LoadedAtStep: 3, LastAccessedStep: 6)
        ];

        int victim = policy.SelectVictimPage(frames, [10, 20, 30], 0);

        Assert.Equal(20, victim);
    }

    [Fact]
    public void OptimalPolicy_SelectsPageNeverUsedAgainFirst()
    {
        var policy = new OptimalReplacementPolicy();
        FrameEntry[] frames =
        [
            new(0, PageNumber: 1, LoadedAtStep: 0, LastAccessedStep: 0),
            new(1, PageNumber: 2, LoadedAtStep: 1, LastAccessedStep: 1),
            new(2, PageNumber: 3, LoadedAtStep: 2, LastAccessedStep: 2)
        ];
        int[] futurePages = [0, 0, 0, 99, 1, 3];

        int victim = policy.SelectVictimPage(frames, futurePages, currentIndex: 3);

        Assert.Equal(2, victim);
    }

    [Fact]
    public void OptimalPolicy_SelectsFarthestFutureUse_WhenAllPagesReused()
    {
        var policy = new OptimalReplacementPolicy();
        FrameEntry[] frames =
        [
            new(0, PageNumber: 1, LoadedAtStep: 0, LastAccessedStep: 0),
            new(1, PageNumber: 2, LoadedAtStep: 1, LastAccessedStep: 1),
            new(2, PageNumber: 3, LoadedAtStep: 2, LastAccessedStep: 2)
        ];
        int[] futurePages = [0, 2, 1, 3];

        int victim = policy.SelectVictimPage(frames, futurePages, currentIndex: 0);

        Assert.Equal(3, victim);
    }
}
