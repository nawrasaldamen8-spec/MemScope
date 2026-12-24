using MemScope.Core.Contracts;

namespace MemScope.Web.Services;

public sealed class WebAppPlatform : IAppPlatform
{
    public bool IsDesktop => false;
}
