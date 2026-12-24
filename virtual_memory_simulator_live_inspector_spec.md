# Virtual Memory Simulator & Live OS Memory Inspector

## 1. Project Overview
Computer Architecture and Operating Systems concepts—such as Virtual Memory, Paging, Translation Lookaside Buffers (TLB), Page Faults, Effective Access Time (EAT), and Thrashing—are often perceived as abstract and difficult to visualize. Traditional academic simulators display raw tables and hexadecimal numbers without connecting them to real-world system performance or making them intuitive for beginners.

This project bridges the gap between **academic theory** and **real-world OS behavior** through a unified, cross-platform application built with **C# and Blazor**:
1. **Interactive Educational Simulator (Web & Desktop):** Visualizes address translation step-by-step with plain-language explanations, algorithm comparisons, and automated diagnostics to recommend optimal RAM frame allocation.
2. **Live Windows Memory Inspector & Safe Editor (Desktop Only):** Connects directly to the Windows OS via Win32 APIs to monitor real-time memory telemetry and safely inspect/modify live values (numbers and text) in offline applications, demonstrating Virtual Address Spaces and Page Protection Bits in action.

---

## 2. Target Audience & Value Proposition
* **CS / Computer Engineering Students & Instructors:** Provides a modern, interactive lab tool for understanding paging, EAT calculations, Belady's Anomaly, and Thrashing without requiring complex setup.
* **Non-Technical Observers:** Translates dry hardware metrics into plain-language narratives, visual pipelines, and live demonstrations on real running programs.
* **Software Engineering Portfolio:** Showcases a clean, decoupled **Cross-Platform Service-Based Architecture** sharing a single UI and core engine across Blazor WebAssembly and Blazor Hybrid (Desktop) without requiring a backend API.

---

## 3. System Architecture
Instead of traditional MVC or a client-server API, the application uses a **Layered, Service-Based Architecture with Dependency Injection (DI)**. All computations and OS interactions happen locally on the client machine.

The solution is structured into **4 decoupled projects**:

| Project | Type | Responsibility |
| :--- | :--- | :--- |
| **`MemScope.Core`** | Class Library | Pure domain logic: Virtual memory simulation engine, replacement algorithms (FIFO, LRU, Optimal), EAT calculator, models/DTOs, and **Service Interfaces**. Zero UI or OS dependencies. |
| **`MemScope.UI`** | Razor Class Library (RCL) | Shared Blazor components and styling (Tailwind CSS). Consumes services via DI and adapts its navigation based on the active platform (`IAppPlatform`). |
| **`MemScope.Web`** | Blazor WebAssembly | Hosts `MemScope.UI` as a static web app. Registers `MemScope.Core` services and sets `IAppPlatform.IsDesktop = false`, displaying only the shared simulation and diagnostic features. |
| **`MemScope.Desktop`** | WPF / WinForms Blazor Hybrid | Hosts the exact same `MemScope.UI`. Sets `IAppPlatform.IsDesktop = true` and registers native Windows implementations (`Win32` P/Invoke & Performance Counters) for live telemetry and memory editing. |

### Key Service Interfaces (`MemScope.Core`)
* `IAppPlatform`: Exposes `bool IsDesktop` to toggle desktop-exclusive tabs cleanly in the UI.
* `IVirtualMemorySimulator`: Runs step-by-step or full simulations, calculates EAT, detects Thrashing, and compares algorithms.
* `ISystemMemoryMonitor` *(Desktop)*: Reads live RAM usage, Commit Charge, and `Page Faults/sec` from Windows.
* `IProcessMemoryEditor` *(Desktop)*: Lists safe offline processes, scans/filters memory for integers and strings, verifies page protection, writes safely, and supports instant undo.

---

## 4. Feature Breakdown

### A. Shared Features (Web & Desktop)
Powered entirely by `MemScope.Core` and `MemScope.UI`, these features fulfill all core academic requirements:

1. **System Configuration Panel:** Customize Virtual Address size, Page Size, RAM Frame count, TLB size, and access times (TLB Time, RAM Time, Page Fault Time).
2. **Workload Generator & Presets:**
   * Manual reference string input or random generation.
   * Built-in educational presets (e.g., **Thrashing Scenario** and **Belady's Anomaly** demonstration).
3. **Visual Step-by-Step Translation Pipeline:**
   * Interactive controls (`Next`, `Previous`, `Play/Pause`, `Reset`).
   * Color-coded visual flow: `Virtual Address [Page | Offset]` $\rightarrow$ `TLB` $\rightarrow$ `Page Table` $\rightarrow$ `RAM Frames` (with a visual drop to `Disk` on Page Faults).
4. **Plain-Language Narrator & Tooltips:**
   * A live explanation box that describes *what just happened* in simple, human-readable sentences at every step.
   * Quick `?` tooltips explaining technical terms (`TLB`, `Page Fault`, `Thrashing`, `EAT`) using everyday analogies.
5. **Replacement Algorithms (`FIFO`, `LRU`, `Optimal`):**
   * Implements **FIFO**, **LRU**, and **Optimal** in `MemScope.Core` with visual highlighting for evicted and newly loaded pages in **Tab 1 (`Simulator`)**.
   * No separate Algorithms Comparison tab — the differences between **FIFO**, **LRU**, and **Optimal** (including `Belady's Anomaly`) are explained concisely inside a `?` guide dialog on **Tab 2 (`EAT & Optimizer`)**.
6. **EAT Calculator & Optimal Frames Recommender (Tab 2 — `EAT & Optimizer`):**
   * Displays the live Effective Access Time formula with real-time numerical substitution.
   * Automatically tests multiple frame counts to plot the Page Fault curve, highlight the **Knee Point (Optimal RAM capacity)**, and warn against **Thrashing**.
   * Includes a `?` guide button covering `EAT`, `Knee Point`, `Thrashing`, and **FIFO vs LRU vs Optimal**.
7. **Data Export:** Export step-by-step trace tables (`CSV` or `JSON`) from Tab 1 for technical reports.

---

### B. Desktop-Exclusive Features (Windows Native Only)
Leveraging Win32 APIs (`OpenProcess`, `VirtualQueryEx`, `ReadProcessMemory`, `WriteProcessMemory`) and Windows Performance Counters:

1. **Live System Memory Telemetry:**
   * Monitors real-time physical RAM usage, available memory, and `Page Faults/sec`.
   * Classifies current system health (Stable / Moderate Pressure / Thrashing Risk) with actionable feedback.
2. **Smart App Picker (Safety First):**
   * Automatically filters out sensitive Windows system processes (e.g., `svchost.exe`, `explorer.exe`, `csrss.exe`).
   * Displays only standard user-facing offline applications with their icons and window titles.
3. **Live Numeric & Text Memory Editor:**
   * **Integer Scanner/Editor:** Locate and modify live numeric values inside a running offline application.
   * **Text Scanner/Editor:** Locate and modify live strings supporting both **UTF-8 (ASCII)** and **UTF-16 (Unicode)** encodings.
4. **User-Friendly Assistance & Safety Guards:**
   * **Guided Step-by-Step Scan (`Next Scan`):** Walks the user through narrowing down hundreds of initial memory addresses to the exact target address.
   * **Page Protection Safety Badge (`VirtualQueryEx`):** Inspects memory pages before allowing edits. Displays a green badge (`PAGE_READWRITE` + `MEM_COMMIT` + `MEM_PRIVATE`) for safe addresses and locks protected pages (`PAGE_READONLY` / `PAGE_EXECUTE`) with a red badge.
   * **Live Text Length Guard:** Restricts replacement text to the exact length of the original string (padding shorter strings safely) to prevent buffer overflows and application crashes.
   * **Context Preview:** Displays surrounding characters before and after a matched string to ensure the user selects the correct text.
   * **Instant Undo / Restore History:** Stores original bytes prior to any modification, allowing one-click restoration.
5. **"Behind-the-Scenes" Educational Card:**
   * After any live edit or blocked attempt, displays a summary linking the action to Computer Architecture concepts: the **Virtual Address**, **Page Number**, **Page Protection Bits**, and exact bytes modified.

---

## 5. Platform Availability Summary

| Feature Category | Web (`MemScope.Web`) | Desktop (`MemScope.Desktop`) |
| :--- | :---: | :---: |
| Tab 1: Core Paging, TLB & 3D Simulator | ✅ | ✅ |
| Tab 2: EAT Calculator, Thrashing, Optimal Frames & Algorithm Guide (`?`) | ✅ | ✅ |
| Tab 3: Live Windows RAM & Page Faults Telemetry | ❌ | ✅ |
| Tab 4: Safe Live Memory Editor & Page Protection Inspector | ❌ | ✅ |