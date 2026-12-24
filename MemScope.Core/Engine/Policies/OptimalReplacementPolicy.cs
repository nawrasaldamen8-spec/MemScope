using MemScope.Core.Models.Simulation;

namespace MemScope.Core.Engine.Policies;

internal sealed class OptimalReplacementPolicy : IPageReplacementPolicy
{
    public int SelectVictimPage(IReadOnlyList<FrameEntry> frames, IReadOnlyList<int> futurePages, int currentIndex)
    {
        ArgumentNullException.ThrowIfNull(frames);
        ArgumentNullException.ThrowIfNull(futurePages);

        FrameEntry? victim = null;
        int farthestUseIndex = -1;

        foreach (FrameEntry frame in frames)
        {
            if (frame.PageNumber is not int pageNumber)
            {
                continue;
            }

            int nextUseIndex = FindNextUseIndex(pageNumber, futurePages, currentIndex + 1);
            if (nextUseIndex == int.MaxValue)
            {
                return pageNumber;
            }

            if (victim is null || nextUseIndex > farthestUseIndex)
            {
                victim = frame;
                farthestUseIndex = nextUseIndex;
            }
        }

        return victim?.PageNumber
            ?? throw new InvalidOperationException("Cannot select a victim page when no frames are occupied.");
    }

    private static int FindNextUseIndex(int pageNumber, IReadOnlyList<int> futurePages, int startIndex)
    {
        for (int i = startIndex; i < futurePages.Count; i++)
        {
            if (futurePages[i] == pageNumber)
            {
                return i;
            }
        }

        return int.MaxValue;
    }
}
