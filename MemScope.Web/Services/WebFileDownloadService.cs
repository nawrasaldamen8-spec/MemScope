using MemScope.UI.Services;
using Microsoft.JSInterop;

namespace MemScope.Web.Services;

public sealed class WebFileDownloadService(IJSRuntime jsRuntime) : IFileDownloadService
{
    public async Task DownloadTextAsync(string fileName, string content, string contentType)
    {
        await jsRuntime.InvokeVoidAsync("memscope.downloadFile", fileName, content, contentType);
    }
}
