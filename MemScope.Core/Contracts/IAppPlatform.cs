namespace MemScope.Core.Contracts;

/// <summary>
/// Exposes runtime host platform capabilities to the shared UI.
/// </summary>
public interface IAppPlatform
{
    bool IsDesktop { get; }
}
