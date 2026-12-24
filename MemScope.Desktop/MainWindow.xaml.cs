using System.Windows;
using MemScope.Core.Contracts;
using MemScope.Core.Engine;
using MemScope.Desktop.Services;
using MemScope.UI.Services;
using MemScope.UI.State;
using Microsoft.Extensions.DependencyInjection;

namespace MemScope.Desktop;

public partial class MainWindow : Window
{
    private readonly ServiceProvider _serviceProvider;

    public MainWindow()
    {
        var services = new ServiceCollection();
        services.AddWpfBlazorWebView();

        services.AddSingleton<IAppPlatform, DesktopAppPlatform>();
        services.AddSingleton<IVirtualMemorySimulator, VirtualMemorySimulator>();
        services.AddSingleton<IWorkloadGenerator, WorkloadGenerator>();
        services.AddSingleton<ISimulationExporter, SimulationExporter>();
        services.AddSingleton<ISystemMemoryMonitor, WindowsSystemMemoryMonitor>();
        services.AddSingleton<IProcessMemoryEditor, WindowsProcessMemoryEditor>();
        services.AddSingleton<IProcessLifecycleService, WindowsProcessLifecycleService>();
        services.AddScoped<IFileDownloadService, DesktopFileDownloadService>();
        services.AddScoped<SimulatorSessionState>();

        _serviceProvider = services.BuildServiceProvider();
        Resources.Add("services", _serviceProvider);

        InitializeComponent();
        Closed += (_, _) => _serviceProvider.Dispose();
    }
}
