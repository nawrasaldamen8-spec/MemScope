using MemScope.Core.Models.Simulation;

namespace MemScope.Core.Engine.Policies;

internal interface IPageReplacementPolicy
{
    int SelectVictimPage(IReadOnlyList<FrameEntry> frames, IReadOnlyList<int> futurePages, int currentIndex);
}
