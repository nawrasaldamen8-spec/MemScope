# MemScope — Design System
> Midnight precision instrument for virtual memory simulation & live OS inspection

**Theme:** Dark (Default)

MemScope's design system is a midnight command center built on near-black surfaces (`#08090a`) with crisp white typography and a single electric acid-lime accent (`#e4f222`) that functions as a functional flashlight — small, high-contrast, and used sparingly to signal primary actions (e.g., `Next Step`, `Scan Memory`). The interface treats darkness as a substrate rather than a theme: text sits in clean grey-to-white scales at tight tracking (`-0.022em`), weights stay in a refined `400–510` band rather than heavy bold, and hairline borders (`0.5px–1px`) let geometry define structure without visual clutter. Components feel precision-machined — `6px` and `12px` radii, compact `8–12px` paddings, and zero decorative ornament — keeping the focus entirely on the memory translation pipeline, diagnostic charts, and live hex inspection tables.

---

## Tokens — Colors

| Name | Value | Token | Role in MemScope |
|------|-------|-------|------------------|
| Void | `#08090a` | `--color-void` | Page canvas, full-bleed app background |
| Carbon | `#0f1011` | `--color-carbon` | Card surfaces, TLB/Page Table panels, top navigation bar |
| Obsidian | `#161718` | `--color-obsidian` | Elevated panels, nested simulation steps, modal drawers |
| Graphite | `#23252a` | `--color-graphite` | Subtle borders, table dividers, ghost button outlines |
| Smoke | `#383b3f` | `--color-smoke` | Higher-contrast hairline borders, active section separators |
| Ash | `#62666d` | `--color-ash` | Muted metadata, inactive icons, disabled states |
| Fog | `#8a8f98` | `--color-fog` | Tertiary text, table headers, placeholder copy |
| Mist | `#d0d6e0` | `--color-mist` | Body copy, plain-language narrator text, secondary button labels |
| Bone | `#e5e5e6` | `--color-bone` | High-contrast neutral fills and secondary highlights |
| Paper | `#ffffff` | `--color-paper` | Primary headings, active values, brand wordmark |
| Acid Lime | `#e4f222` | `--color-acid-lime` | **Single primary action per view** (`Next Step`, `Run Simulation`, `Scan Memory`) |
| Pulse Green | `#27a644` | `--color-pulse-green` | `TLB Hit`, stable system health, `PAGE_READWRITE` (safe to edit) badge |
| Coral Red | `#eb5757` | `--color-coral-red` | `Page Fault`, `Thrashing` warning, `PAGE_READONLY` (locked) badge |
| Signal Teal | `#02b8cc` | `--color-signal-teal` | Chart series (e.g., LRU), informational highlights, `RAM Hit` indicator |
| Iris Violet | `#6366f1` | `--color-iris-violet` | Chart series (e.g., Optimal), algorithm tags, category badges |
| Lavender | `#8b5cf6` | `--color-lavender` | Chart series (e.g., FIFO), secondary metadata tags |

---

## Tokens — Typography

### Inter Variable — Primary UI & Narrative Typeface · `--font-inter-variable`
- **Substitute:** Inter (Google Fonts), or `system-ui` as fallback
- **Weights:** `300`, `400`, `510`, `590`
- **OpenType features:** `"cv01" on, "ss03" on, "zero" on`
- **Role:** Navigation, headings, buttons, plain-language narrator box, tooltips, and diagnostic cards.

### JetBrains Mono — Technical & Memory Metadata · `--font-mono`
- **Substitute:** Berkeley Mono, IBM Plex Mono, or `ui-monospace`
- **Weights:** `400`, `500`
- **Sizes:** `12px`, `13px`, `14px`
- **Line height:** `1.40–1.71`
- **Letter spacing:** `-0.013em`
- **Role:** Virtual addresses (`0x00F4A120`), page/frame numbers, binary splits, EAT formulas, keyboard shortcuts, and hex/byte previews.

### Type Scale

| Role | Size | Weight | Line Height | Letter Spacing | Token |
|------|------|--------|-------------|----------------|-------|
| Micro | `10px` | `510` | `1.5` | default | `--text-micro` |
| Label | `12px` | `400` | `1.4` | default | `--text-label` |
| Caption | `13px` | `400` | `1.2` | default | `--text-caption` |
| Body Small | `15px` | `400` | `1.6` | `-0.165px` | `--text-body-sm` |
| Body | `16px` | `400` | `1.5` | default | `--text-body` |
| Body Large | `20px` | `590` | `1.33` | `-0.24px` | `--text-body-lg` |
| Subheading | `24px` | `400` | `1.33` | `-0.288px` | `--text-subheading` |
| Heading Small | `32px` | `400` | `1.13` | `-0.704px` | `--text-heading-sm` |
| Heading | `48px` | `510` | `1.0` | `-1.056px` | `--text-heading` |
| Hero | `64px` | `510` | `1.0` | `-1.408px` | `--text-heading-lg` |

---

## Tokens — Spacing & Shapes

**Base unit:** `4px` | **Density:** Compact

### Border Radius

| Element | Value |
|---------|-------|
| Cards & Panels | `12px` |
| Buttons & Inputs | `6px` |
| Status Badges | `4px` |
| Small Indicators | `2px` |
| Pills / Filter Chips | `9999px` |

### Layout
- **Page max-width:** `1200px` (or full-width fluid workspace for dense simulation/telemetry views)
- **Card padding:** `20px–24px`
- **Element gap:** `8px–12px`
- **Section gap:** `32px–48px` (app workspace) / `96px` (landing/overview sections)

---

## Components

### Primary Action Button (Acid Lime)
- **Role:** High-emphasis primary trigger — **only one per view** (e.g., `Next Step`, `Start Scan`, `Apply Edit`).
- **Style:** Background `#e4f222`, text `#08090a`, border-radius `6px`, padding `10px 16px`, Inter `14px` / weight `510`, letter-spacing `-0.011em`.

### Ghost / Outline Button
- **Role:** Secondary controls (`Previous`, `Reset`, `Export CSV`, `Undo / Restore`).
- **Style:** Transparent background, border `1px solid #23252a`, text `#d0d6e0`, border-radius `6px`, padding `8px 12px`, Inter `13px` / weight `400`.

### Nav Top Bar
- **Role:** Platform-aware navigation (`Simulator`, `Diagnostics`, `Live Telemetry`, `Memory Lab`).
- **Style:** Background `#08090a`, bottom hairline border `1px solid #23252a`. Left-aligned **MemScope** wordmark (`#ffffff`, `16px`, weight `510`) + minimal geometric SVG glyph. Nav links in `#d0d6e0` (`13px`, weight `400`).

### Panel Card (Simulator / Telemetry Frame)
- **Role:** Container for TLB, Page Table, RAM Frames, Charts, and Live Process Tables.
- **Style:** Background `#0f1011`, border-radius `12px`, inset border `1px solid #23252a` (or `box-shadow: rgb(35,37,42) 0 0 0 1px inset`), padding `20px–24px`. No outer glow or heavy drop shadow.

### Subtle Nested Card
- **Role:** Plain-language narrator box, "Behind-the-Scenes" educational card, individual RAM Frame slots.
- **Style:** Background `rgba(255,255,255,0.02)`, border-radius `6px`, border `1px solid rgba(255,255,255,0.06)`, padding `12px`.

### Text & Config Input
- **Role:** Reference string input, system config numbers, live memory search fields.
- **Style:** Background `rgba(255,255,255,0.02)`, border `1px solid rgba(255,255,255,0.08)`, text `#d0d6e0`, border-radius `6px`, padding `10px 12px`, `14px` (use `JetBrains Mono` for hex/numeric inputs). Focus border brightens to `#d0d6e0`.

### Status & Protection Badges
- **Role:** `TLB Hit`, `Page Fault`, `PAGE_READWRITE`, `PAGE_READONLY`, algorithm labels.
- **Style:** Border-radius `4px`, padding `2px 6px`, `12px` weight `400`.
  - **Safe / Hit:** `rgba(39, 166, 68, 0.15)` bg, `#27a644` text/border.
  - **Locked / Fault / Thrashing:** `rgba(235, 87, 87, 0.15)` bg, `#eb5757` text/border.
  - **Neutral / Metadata:** `rgba(255, 255, 255, 0.05)` bg, `#8a8f98` text.

---

## Do's and Don'ts

### Do
- Use `#e4f222` (Acid Lime) **exclusively** for the single primary action per view.
- Use `JetBrains Mono` for all memory addresses, page numbers, offsets, and EAT formulas.
- Separate surfaces using `1px` hairline borders (`#23252a` / `#383b3f`) and subtle surface stepping (`#08090a` → `#0f1011` → `#161718`).
- Keep card radius at `12px`, button/input radius at `6px`, and badge radius at `4px`.

### Don't
- Do not use heavy bold weights (`700+`); cap typography weights at `590`.
- Do not use decorative neon glows, glassmorphism blurs, or gradients on cards and buttons.
- Do not use chromatic text colors for body paragraphs; keep all explanatory text in `#d0d6e0` / `#8a8f98`.
- Do not exceed `12px` border-radius on cards or panels.

---

## Surfaces

| Level | Name | Value | Purpose |
|-------|------|-------|---------|
| 0 | Void | `#08090a` | App canvas — default full-bleed background |
| 1 | Carbon | `#0f1011` | Primary cards, simulator tables, nav bar |
| 2 | Obsidian | `#161718` | Elevated panels, active modals, dropdowns |
| 3 | Slate | `#23252a` | Interactive hover tint, ghost button borders, dividers |

---

## Agent Prompt Guide (For AI Code Generation)

**Quick Reference for MemScope (`MemScope.UI`):**
- Canvas: `#08090a` | Card: `#0f1011` | Elevated: `#161718` | Hairline Border: `#23252a`
- Text: `#ffffff` (headings), `#d0d6e0` (body), `#8a8f98` (muted)
- Primary CTA: `#e4f222` bg with `#08090a` text (max 1 per view)
- Semantic Accents: `#27a644` (Hit / Safe), `#eb5757` (Fault / Locked), `#02b8cc` (LRU / Info), `#6366f1` (Optimal / Tag)
- Fonts: `Inter` for UI & prose, `JetBrains Mono` for hex addresses & numbers

---

## Quick Start

### CSS Custom Properties

```css
:root {
  /* Colors */
  --color-void: #08090a;
  --color-carbon: #0f1011;
  --color-obsidian: #161718;
  --color-graphite: #23252a;
  --color-smoke: #383b3f;
  --color-ash: #62666d;
  --color-fog: #8a8f98;
  --color-mist: #d0d6e0;
  --color-bone: #e5e5e6;
  --color-paper: #ffffff;
  --color-acid-lime: #e4f222;
  --color-pulse-green: #27a644;
  --color-coral-red: #eb5757;
  --color-signal-teal: #02b8cc;
  --color-iris-violet: #6366f1;
  --color-lavender: #8b5cf6;

  /* Typography */
  --font-inter-variable: 'Inter Variable', 'Inter', ui-sans-serif, system-ui, -apple-system, sans-serif;
  --font-mono: 'JetBrains Mono', 'Berkeley Mono', ui-monospace, SFMono-Regular, Menlo, Consolas, monospace;

  /* Border Radius */
  --radius-small: 2px;
  --radius-badges: 4px;
  --radius-inputs: 6px;
  --radius-buttons: 6px;
  --radius-cards: 12px;
  --radius-pills: 9999px;

  /* Shadows */
  --shadow-sm: rgba(0, 0, 0, 0.4) 0px 2px 4px 0px;
  --shadow-subtle: rgb(35, 37, 42) 0px 0px 0px 1px inset;
  --shadow-xl: rgba(8, 9, 10, 0.6) 0px 4px 32px 0px;
}
```

### Tailwind v4 (`@theme`)

```css
@theme {
  /* Colors */
  --color-void: #08090a;
  --color-carbon: #0f1011;
  --color-obsidian: #161718;
  --color-graphite: #23252a;
  --color-smoke: #383b3f;
  --color-ash: #62666d;
  --color-fog: #8a8f98;
  --color-mist: #d0d6e0;
  --color-bone: #e5e5e6;
  --color-paper: #ffffff;
  --color-acid-lime: #e4f222;
  --color-pulse-green: #27a644;
  --color-coral-red: #eb5757;
  --color-signal-teal: #02b8cc;
  --color-iris-violet: #6366f1;
  --color-lavender: #8b5cf6;

  /* Typography */
  --font-sans: 'Inter Variable', 'Inter', ui-sans-serif, system-ui, -apple-system, sans-serif;
  --font-mono: 'JetBrains Mono', 'Berkeley Mono', ui-monospace, SFMono-Regular, Menlo, Consolas, monospace;

  /* Border Radius */
  --radius-sm: 2px;
  --radius-badge: 4px;
  --radius-md: 6px;
  --radius-xl: 12px;
  --radius-full: 9999px;

  /* Shadows */
  --shadow-sm: rgba(0, 0, 0, 0.4) 0px 2px 4px 0px;
  --shadow-subtle: rgb(35, 37, 42) 0px 0px 0px 1px inset;
  --shadow-xl: rgba(8, 9, 10, 0.6) 0px 4px 32px 0px;
}
```