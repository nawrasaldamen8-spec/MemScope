import { toBoard } from './hwLayout.js';

const DEG = Math.PI / 180;
const FOLLOW_ELEV_DEG = 65;
const OVERVIEW_ELEV_DEG = 34;
const FOLLOW_AZ_DEG = 0;

function nodeCenter(id, layout, z = 24) {
  const r = layout.nodes[id];
  const b = toBoard(r.cx, r.cy, layout);
  return { x: b.x, y: b.y, z };
}

function activeSlotPos(list, dto, fallbackId, layout, matchFn) {
  const idx = list.findIndex((_, i) => matchFn(i, dto));
  if (idx >= 0) {
    const r = layout.nodes[fallbackId];
    const b = toBoard(r.cx, r.cy, layout);
    const sg = list[idx].sg;
    return { x: b.x + sg.position.x, y: b.y + sg.position.y, z: sg.position.z + 4 };
  }
  return nodeCenter(fallbackId, layout, 24);
}

function shot(pos, zoom = 0.42, zOffset = 0) {
  return {
    panX: pos.x,
    panY: pos.y,
    targetZ: Math.max(12, pos.z + zOffset),
    zoom,
    elevation: FOLLOW_ELEV_DEG * DEG,
    azimuth: FOLLOW_AZ_DEG * DEG
  };
}

function followRoute(key, p, transfers, fallback, zoom = 0.44) {
  const pt = transfers?.samplePoint?.(key, p);
  return shot(pt || fallback, zoom, pt ? -6 : 0);
}

/**
 * Computes the close-up steady dolly camera target matching the 3/4 straight-on perspective.
 * Returns null when idle or finished so the camera smoothly returns to overview.
 */
export function computeFollowShot(dto, elapsedMs, layout, modules, transfers) {
  if (!dto || dto.stepIndex < 0 || !layout || !modules) {
    return null;
  }

  const S = Math.max(120, dto.segmentDurationMs || (dto.outcome === 'PageFault' ? 850 : 550));
  const t = elapsedMs;
  const frac = (start, dur) => Math.min(1, Math.max(0, (t - start) / dur));

  const cpuPos = nodeCenter('cpu', layout, 24);
  const tlbSlotPos = activeSlotPos(
    modules.tlb.slots,
    dto,
    'tlb',
    layout,
    (i, d) => d.tlbEntries?.[i]?.pageNumber === d.pageNumber
  );
  const ptRowPos = activeSlotPos(
    modules.pt.slats,
    dto,
    'pt',
    layout,
    (i, d) => d.pageTableEntries?.[i]?.pageNumber === d.pageNumber
  );
  const ramBayPos = modules.ram.getBayBoardPos(dto.frameNumber);
  const platterB = toBoard(layout.platter.cx, layout.platter.cy, layout);
  const diskFocusPos = { x: platterB.x - 18, y: platterB.y, z: 30 };

  // Phase 0: CPU -> TLB
  if (t < S * 0.08) {
    return shot(cpuPos, 0.42);
  }
  if (t < S * 0.55) {
    return followRoute('cpu-tlb', frac(S * 0.08, S * 0.52), transfers, cpuPos, 0.44);
  }
  if (t < S * 0.68) {
    return shot(tlbSlotPos, 0.42);
  }

  // Branch A: TLB Hit
  if (dto.outcome === 'TlbHit') {
    if (t < S * 1.15) {
      return followRoute('tlb-ram', frac(S * 0.65, S * 0.55), transfers, tlbSlotPos, 0.48);
    }
    if (t < S * 1.32) {
      return shot(ramBayPos, 0.42);
    }
    if (t < S * 1.72) {
      return followRoute('ram-cpu', frac(S * 1.25, S * 0.45), transfers, ramBayPos, 0.48);
    }
    if (t < S * 1.98) {
      return shot(cpuPos, 0.42);
    }
    return null;
  }

  // Shared miss path: TLB -> Page Table
  if (t < S * 1.15) {
    return followRoute('tlb-pt', frac(S * 0.65, S * 0.52), transfers, tlbSlotPos, 0.44);
  }
  if (t < S * 1.32) {
    return shot(ptRowPos, 0.42);
  }

  // Branch B: Page Hit
  if (dto.outcome === 'PageHit') {
    if (t < S * 1.78) {
      return followRoute('pt-ram', frac(S * 1.25, S * 0.55), transfers, ptRowPos, 0.44);
    }
    if (t < S * 1.96) {
      return shot(ramBayPos, 0.42);
    }
    if (t < S * 2.40) {
      return followRoute('ram-cpu', frac(S * 1.90, S * 0.48), transfers, ramBayPos, 0.48);
    }
    if (t < S * 2.75) {
      return shot(cpuPos, 0.42);
    }
    return null;
  }

  // Branch C: Page Fault
  const hasEvict = dto.evictedPageNumber !== null && dto.evictedPageNumber !== undefined;
  const totalDur = hasEvict ? S * 3.85 : S * 3.35;
  if (t < S * 1.72) {
    return followRoute('pt-disk', frac(S * 1.25, S * 0.50), transfers, ptRowPos, 0.44);
  }
  if (t < S * 1.86) {
    return shot(diskFocusPos, 0.42);
  }
  if (hasEvict && t < S * 2.48) {
    return followRoute('ram-disk-evict', frac(S * 1.80, S * 0.65), transfers, diskFocusPos, 0.48);
  }

  const loadStart = hasEvict ? S * 2.50 : S * 1.85;
  if (t < loadStart + S * 0.68) {
    return followRoute('disk-ram', frac(loadStart, S * 0.68), transfers, diskFocusPos, 0.46);
  }

  const resolveStart = loadStart + S * 0.65;
  if (t < resolveStart + S * 0.20) {
    return shot(ramBayPos, 0.42);
  }
  if (t < resolveStart + S * 0.56) {
    return followRoute('ram-cpu', frac(resolveStart + S * 0.05, S * 0.45), transfers, ramBayPos, 0.48);
  }
  if (t < totalDur + S * 0.12) {
    return shot(cpuPos, 0.42);
  }
  return null;
}

export function getOverviewShot() {
  return {
    panX: 0,
    panY: 0,
    targetZ: 12,
    zoom: 1.18,
    elevation: OVERVIEW_ELEV_DEG * DEG,
    azimuth: FOLLOW_AZ_DEG * DEG
  };
}
