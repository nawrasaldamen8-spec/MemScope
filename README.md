<p align="center">
  <img src="MemScope.UI/wwwroot/images/logo.svg" alt="MemScope Logo" width="72" height="72" />
</p>

<h1 align="center">MemScope</h1>

<p align="center">
  Virtual memory simulator and live Windows memory inspector.
</p>

<p align="center">
  <a href="https://github.com/nawrasaldamen8-spec/MemScope/releases/latest/download/MemScope-Setup.exe">Download Desktop Installer (Windows x64)</a>
  &nbsp;|&nbsp;
  <a href="https://github.com/nawrasaldamen8-spec/MemScope/releases/tag/v1.0.0">Release v1.0.0</a>
</p>

---

## Idea

Operating system memory concepts such as TLB lookups, page tables, page faults, and replacement policies are difficult to grasp from static diagrams alone. **MemScope** turns those concepts into an interactive 3D simulation on the web and pairs it with real-time Windows memory monitoring and safe process inspection on desktop.

Everything runs locally with no cloud services, accounts, or external APIs.

---

## Modules

### Simulator (Web & Desktop)
Interactive 3D workbench showing how virtual addresses move through the CPU, TLB, Page Table, RAM frames, and Disk Swap. Includes plain-English step narration, Follow Cam, variable playback speed, timeline scrubbing, and CSV/JSON export.

![Virtual Memory Simulator](MemScope.UI/wwwroot/images/modules/simulator.jpg)

### EAT & Optimizer (Web & Desktop)
Sweeps frame counts across FIFO, LRU, and Optimal replacement policies in real time. Highlights Belady's Anomaly, the optimal knee point, and Effective Access Time in milliseconds with an expandable formula breakdown.

![EAT and Optimizer](MemScope.UI/wwwroot/images/modules/optimizer.jpg)

### System Monitor (Desktop Only)
Tracks live Physical RAM, Commit Charge, and Soft vs Hard Page Faults/sec via native Windows APIs. Groups running processes by application, supports freezing processes to reclaim RAM without closing them, and guards termination with two-click confirmation.

![System Monitor](MemScope.UI/wwwroot/images/modules/monitor.jpg)

### Memory Inspector (Desktop Only)
Scans running Windows applications for Int32 values or UTF-8/UTF-16 text, displays OS page protection flags (`PAGE_READWRITE` vs `PAGE_READONLY`), enforces safe byte-bounded writes with Undo history, and ships with the **MemScope PracticeTarget** sandbox app.

![Memory Inspector](MemScope.UI/wwwroot/images/modules/inspector.jpg)

---

## Technologies & Why They Were Used

| Technology | Role in MemScope | Why It Was Chosen |
| --- | --- | --- |
| **.NET 10 / C#** | Core simulation engine, tests, Desktop, and Web host | Strongly typed, fast, and shared directly across both Web and Desktop without duplicating logic. |
| **Blazor (Shared RCL: `MemScope.UI`)** | Common UI components, pages, and state | Lets Web (`Blazor WebAssembly`) and Desktop (`BlazorWebView`) share one UI codebase while isolating platform-specific features behind `IAppPlatform`. |
| **Three.js** | 3D virtual memory hardware scene & Hero showcase | Hardware-accelerated WebGL rendering that works identically in browsers and WPF WebView2 with zero external server dependency. |
| **WPF + WebView2 (`MemScope.Desktop`)** | Windows desktop shell | Grants direct access to native Win32 APIs while hosting the shared Blazor UI. |
| **Win32 P/Invoke (`[LibraryImport]`)** | `GlobalMemoryStatusEx`, `K32GetPerformanceInfo`, `VirtualQueryEx`, `NtSuspendProcess`, `K32EmptyWorkingSet` | Source-generated native calls for accurate live OS telemetry, page protection inspection, and process control with minimal overhead. |
| **xUnit (`MemScope.Core.Tests`)** | Automated verification of simulation logic | Verifies replacement policies, EAT math, frame analysis, narration, and exporters (`40/40` tests passing). |
| **Inno Setup 6** | Windows installer (`MemScope-Setup.exe`) | Produces a self-contained single-file installer bundling `MemScope.Desktop` and `MemScope.PracticeTarget` with no separate .NET install required. |

---

## Running Locally

```bash
# Run unit tests
dotnet test MemScope.Core.Tests/MemScope.Core.Tests.csproj

# Run Web edition (http://localhost:5092)
dotnet run --project MemScope.Web/MemScope.Web.csproj --launch-profile http

# Run Desktop edition (Windows x64)
dotnet run --project MemScope.Desktop/MemScope.Desktop.csproj
```

---

## Team

- **Nawras Essam** (Supervisor)
- Mohammad Mahmoud
- Yahya Sami
- Issa Mohammad
- Mohammad Taha
- Yazan Ali
