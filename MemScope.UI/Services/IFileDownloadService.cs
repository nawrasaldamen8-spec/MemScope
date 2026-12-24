namespace MemScope.UI.Services;

/// <summary>
/// Saves exported text content on the active host platform.
/// </summary>
public interface IFileDownloadService
{
    Task DownloadTextAsync(string fileName, string content, string contentType);
}
