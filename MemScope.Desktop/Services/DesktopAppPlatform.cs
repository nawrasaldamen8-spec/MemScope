using MemScope.Core.Contracts;

namespace MemScope.Desktop.Services;

public sealed class DesktopAppPlatform : IAppPlatform
{
    public bool IsDesktop => true;
}
