using MemScope.Core.Contracts;
using MemScope.Core.Engine;
using MemScope.UI.Services;
using MemScope.UI.State;
using MemScope.Web;
using MemScope.Web.Services;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

builder.Services.AddScoped(_ => new HttpClient { BaseAddress = new Uri(builder.HostEnvironment.BaseAddress) });
builder.Services.AddSingleton<IAppPlatform, WebAppPlatform>();
builder.Services.AddSingleton<IVirtualMemorySimulator, VirtualMemorySimulator>();
builder.Services.AddSingleton<IWorkloadGenerator, WorkloadGenerator>();
builder.Services.AddSingleton<ISimulationExporter, SimulationExporter>();
builder.Services.AddScoped<IFileDownloadService, WebFileDownloadService>();
builder.Services.AddScoped<SimulatorSessionState>();

await builder.Build().RunAsync();
