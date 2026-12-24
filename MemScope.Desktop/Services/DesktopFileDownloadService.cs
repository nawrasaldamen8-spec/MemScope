using System.IO;
using MemScope.UI.Services;
using Microsoft.Win32;

namespace MemScope.Desktop.Services;

public sealed class DesktopFileDownloadService : IFileDownloadService
{
    public async Task DownloadTextAsync(string fileName, string content, string contentType)
    {
        string extension = Path.GetExtension(fileName);
        var dialog = new SaveFileDialog
        {
            FileName = fileName,
            DefaultExt = extension,
            Filter = extension.Equals(".json", StringComparison.OrdinalIgnoreCase)
                ? "JSON files (*.json)|*.json|All files (*.*)|*.*"
                : "CSV files (*.csv)|*.csv|All files (*.*)|*.*"
        };

        if (dialog.ShowDialog() == true)
        {
            await File.WriteAllTextAsync(dialog.FileName, content);
        }
    }
}
