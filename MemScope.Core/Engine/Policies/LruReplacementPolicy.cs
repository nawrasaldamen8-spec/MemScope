using MemScope.Core.Models.Simulation;

namespace MemScope.Core.Engine.Policies;

internal sealed class LruReplacementPolicy : IPageReplacementPolicy
{
    public int SelectVictimPage(IReadOnlyList<FrameEntry> frames, IReadOnlyList<int> futurePages, int currentIndex)
    {
        ArgumentNullException.ThrowIfNull(frames);

        FrameEntry? victim = null;
        foreach (FrameEntry frame in frames)
        {
            if (frame.PageNumber is null)
            {
                continue;
            }

            if (victim is null || frame.LastAccessedStep < victim.LastAccessedStep)
            {
                victim = frame;
            }
        }

        return victim?.PageNumber
            ?? throw new InvalidOperationException("Cannot select a victim page when no frames are occupied.");
    }
}
