function rect(x, y, w, h) {
  return { x, y, w, h, right: x + w, bottom: y + h, cx: x + w / 2, cy: y + h / 2 };
}

export function getRequiredHeight(width) {
  if (width > 960) return 410;
  if (width > 600) return 530;
  return 760;
}

export function toBoard(x, y, layout) {
  return { x: x - layout.width / 2, y: layout.height / 2 - y };
}

export function computeLayout(width) {
  const w = Math.max(300, Math.round(width));
  const height = getRequiredHeight(w);
  let nodes;
  let mode;

  if (w > 960) {
    mode = 'desktop';
    const padX = 24;
    const innerW = w - padX * 2;
    const cpuW = innerW * 0.18;
    const tlbW = innerW * 0.21;
    const ptW = innerW * 0.21;
    const ramW = innerW * 0.28;
    const gap = (innerW - (cpuW + tlbW + ptW + ramW)) / 3;
    const topY = 54;
    const topH = 156;
    const cpuX = padX;
    const tlbX = cpuX + cpuW + gap;
    const ptX = tlbX + tlbW + gap;
    const ramX = ptX + ptW + gap;

    nodes = {
      cpu: rect(cpuX, topY, cpuW, topH),
      tlb: rect(tlbX, topY, tlbW, topH),
      pt: rect(ptX, topY, ptW, topH),
      ram: rect(ramX, topY, ramW, topH),
      disk: rect(ptX, topY + topH + 48, ramX + ramW - ptX, 132)
    };
  } else if (w > 600) {
    mode = 'tablet';
    const padX = 20;
    const colGap = 42;
    const rowGap = 44;
    const colW = (w - padX * 2 - colGap) / 2;
    const cpuW = Math.min(340, (w - padX * 2) * 0.52);

    nodes = {
      cpu: rect((w - cpuW) / 2, 20, cpuW, 132),
      tlb: rect(padX, 196, colW, 146),
      pt: rect(padX + colW + colGap, 196, colW, 146),
      ram: rect(padX, 196 + 146 + rowGap, colW, 142),
      disk: rect(padX + colW + colGap, 196 + 146 + rowGap, colW, 142)
    };
  } else {
    mode = 'mobile';
    const padX = 16;
    const cardW = w - padX - 36;
    const gap = 28;
    let y = 16;
    const cpu = rect(padX, y, cardW, 118); y += 118 + gap;
    const tlb = rect(padX, y, cardW, 128); y += 128 + gap;
    const pt = rect(padX, y, cardW, 128); y += 128 + gap;
    const ram = rect(padX, y, cardW, 130); y += 130 + gap;
    const disk = rect(padX, y, cardW, 128);
    nodes = { cpu, tlb, pt, ram, disk };
  }

  const platter = mode === 'desktop'
    ? { cx: nodes.disk.right - 56, cy: nodes.disk.cy + 4, radius: 34, reserveRight: 110 }
    : { cx: nodes.disk.right - 34, cy: nodes.disk.bottom - 32, radius: 22, reserveRight: 66 };

  const diskButtons = computeDiskButtons(nodes.disk, platter);
  const layout = { width: w, height, mode, nodes, platter, diskButtons };
  layout.ports = computePorts(layout);
  layout.curves = computeCurves(layout);
  return layout;
}

function computeDiskButtons(diskRect, platter) {
  const padX = 14;
  const startY = 48;
  const gap = 6;
  const availW = Math.max(110, diskRect.w - padX * 2 - platter.reserveRight);
  const btnH = 26;
  const cols = availW >= 290 ? 8 : 4;
  const btnW = Math.min(42, Math.floor((availW - gap * (cols - 1)) / cols));
  const buttons = [];

  for (let p = 0; p < 8; p++) {
    const col = p % cols;
    const row = Math.floor(p / cols);
    const lx = padX + col * (btnW + gap);
    const ly = startY + row * (btnH + gap);
    buttons.push({ page: p, lx, ly, w: btnW, h: btnH, x: diskRect.x + lx, y: diskRect.y + ly });
  }
  return buttons;
}

function pt3(x, y, z, layout) {
  const b = toBoard(x, y, layout);
  return { x: b.x, y: b.y, z };
}

function computePorts(layout) {
  const { nodes, mode } = layout;
  const { cpu, tlb, pt, ram, disk } = nodes;
  if (mode === 'desktop') {
    return {
      cpuRight: pt3(cpu.right, cpu.cy, 16, layout),
      cpuTop: pt3(cpu.cx, cpu.y, 16, layout),
      tlbLeft: pt3(tlb.x, tlb.cy, 14, layout),
      tlbRight: pt3(tlb.right, tlb.cy, 14, layout),
      tlbTop: pt3(tlb.cx, tlb.y, 14, layout),
      ptLeft: pt3(pt.x, pt.cy, 14, layout),
      ptRight: pt3(pt.right, pt.cy, 14, layout),
      ptBottom: pt3(pt.cx + pt.w * 0.14, pt.bottom, 14, layout),
      ramLeft: pt3(ram.x, ram.cy, 16, layout),
      ramTop: pt3(ram.cx - ram.w * 0.12, ram.y, 16, layout),
      ramTopBypass: pt3(ram.cx + ram.w * 0.12, ram.y, 16, layout),
      ramEvict: pt3(ram.cx - ram.w * 0.18, ram.bottom, 16, layout),
      ramLoad: pt3(ram.right - ram.w * 0.14, ram.bottom, 16, layout),
      diskFault: pt3(pt.cx + pt.w * 0.14, disk.y, 20, layout),
      diskEvict: pt3(ram.cx - ram.w * 0.18, disk.y, 20, layout),
      diskLoad: pt3(ram.right - ram.w * 0.14, disk.y, 20, layout)
    };
  }
  return {
    cpuRight: pt3(cpu.cx, cpu.bottom, 16, layout),
    cpuTop: pt3(cpu.cx - cpu.w * 0.22, cpu.y, 16, layout),
    tlbLeft: pt3(tlb.cx, tlb.y, 14, layout),
    tlbRight: mode === 'tablet' ? pt3(tlb.right, tlb.cy, 14, layout) : pt3(tlb.cx, tlb.bottom, 14, layout),
    tlbTop: pt3(tlb.cx, tlb.bottom, 14, layout),
    ptLeft: mode === 'tablet' ? pt3(pt.x, pt.cy, 14, layout) : pt3(pt.cx, pt.y, 14, layout),
    ptRight: mode === 'tablet' ? pt3(pt.cx - pt.w * 0.18, pt.bottom, 14, layout) : pt3(pt.cx, pt.bottom, 14, layout),
    ptBottom: pt3(pt.cx + pt.w * 0.18, pt.bottom, 14, layout),
    ramLeft: mode === 'tablet' ? pt3(ram.cx + ram.w * 0.18, ram.y, 16, layout) : pt3(ram.cx, ram.y, 16, layout),
    ramTop: pt3(ram.cx - ram.w * 0.2, ram.y, 16, layout),
    ramTopBypass: pt3(ram.cx, ram.y, 16, layout),
    ramEvict: mode === 'tablet' ? pt3(ram.right, ram.cy + 16, 16, layout) : pt3(ram.cx - 22, ram.bottom, 16, layout),
    ramLoad: mode === 'tablet' ? pt3(ram.right, ram.cy - 16, 16, layout) : pt3(ram.cx + 22, ram.bottom, 16, layout),
    diskFault: pt3(disk.cx, disk.y, 20, layout),
    diskEvict: mode === 'tablet' ? pt3(disk.x, disk.cy + 16, 20, layout) : pt3(disk.cx - 22, disk.y, 20, layout),
    diskLoad: mode === 'tablet' ? pt3(disk.x, disk.cy - 16, 20, layout) : pt3(disk.cx + 22, disk.y, 20, layout)
  };
}

function arc(a, b, peakZ, liftY = 0) {
  const mx = (a.x + b.x) / 2;
  const my = (a.y + b.y) / 2 + liftY;
  return [
    a,
    { x: a.x + (b.x - a.x) * 0.25, y: a.y + (my - a.y) * 0.6, z: peakZ * 0.78 },
    { x: mx, y: my, z: peakZ },
    { x: a.x + (b.x - a.x) * 0.75, y: b.y + (my - b.y) * 0.6, z: peakZ * 0.78 },
    b
  ];
}

function computeCurves(layout) {
  const p = layout.ports;
  const topLift = layout.mode === 'desktop' ? 28 : 12;
  return {
    'cpu-tlb': arc(p.cpuRight, p.tlbLeft, 56),
    'tlb-pt': arc(p.tlbRight, p.ptLeft, 56),
    'pt-ram': arc(p.ptRight, p.ramLeft, 60),
    'tlb-ram': arc(p.tlbTop, p.ramTopBypass, 76, topLift),
    'pt-disk': arc(p.ptBottom, p.diskFault, 56),
    'ram-disk-evict': arc(p.ramEvict, p.diskEvict, 68, -8),
    'disk-ram': arc(p.diskLoad, p.ramLoad, 82, 10),
    'ram-cpu': arc(p.ramTop, p.cpuTop, 88, topLift + 14)
  };
}
