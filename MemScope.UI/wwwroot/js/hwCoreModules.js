import * as THREE from '../vendor/three/three.module.min.js';
import { HEX, createEdgeOutline } from './hwMaterials.js';
import { drawCpuScreen, drawNameplate, drawSlotCap } from './hwNodeTextures.js';
import { toBoard } from './hwLayout.js';
import { addTopCap, extrudedSlab, slotOffset } from './hwMeshPrimitives.js';

export function buildCpuModule(rect, layout, mats, maxAniso) {
  const grp = new THREE.Group();
  const bc = toBoard(rect.cx, rect.cy, layout);
  grp.position.set(bc.x, bc.y, 0);

  const { grp: socket } = extrudedSlab(rect.w, rect.h, 10, 10, mats.socket, HEX.graphite);
  grp.add(socket);

  const pinGeo = new THREE.BoxGeometry(3.5, 4.5, 3);
  for (let i = -3; i <= 3; i++) {
    const px = (i / 3.5) * (rect.w * 0.42);
    const pTop = new THREE.Mesh(pinGeo, mats.goldPin);
    pTop.position.set(px, rect.h / 2 - 1, 9);
    const pBot = new THREE.Mesh(pinGeo, mats.goldPin);
    pBot.position.set(px, -rect.h / 2 + 1, 9);
    grp.add(pTop, pBot);
  }

  const { grp: ihs } = extrudedSlab(rect.w - 16, rect.h - 18, 20, 8, mats.ihs, HEX.smoke);
  ihs.position.z = 10;
  grp.add(ihs);

  const { texEntry: plate, mesh: plateMesh } = addTopCap(grp, rect.w - 24, 24, 30.4, maxAniso);
  plateMesh.position.y = rect.h / 2 - 22;

  const scrW = rect.w - 30;
  const scrH = Math.max(46, rect.h - 74);
  const { texEntry: screen, mesh: screenMesh } = addTopCap(grp, scrW, scrH, 30.5, maxAniso);
  screenMesh.position.y = -6;

  const led = new THREE.Mesh(new THREE.BoxGeometry(rect.w * 0.48, 4, 3.5), mats.ledIdle);
  led.position.set(0, -rect.h / 2 + 12, 30.2);
  grp.add(led);

  drawNameplate(plate, 'CPU', 'IDLE', 'neutral');
  drawCpuScreen(screen, '0x0000', 'Offset --');

  return {
    group: grp,
    setState(dto, ledTone) {
      const hasStep = dto && dto.stepIndex >= 0;
      led.material = ledTone === 'hit' ? mats.ledHit : ledTone === 'fault' ? mats.ledFault : ledTone === 'lookup' ? mats.ledLookup : mats.ledIdle;
      drawNameplate(plate, 'CPU', hasStep ? `P${dto.pageNumber}` : 'IDLE', ledTone);
      drawCpuScreen(screen, hasStep ? `0x${dto.virtualAddress.toString(16).toUpperCase().padStart(4, '0')}` : '0x0000', hasStep ? `Page ${dto.pageNumber} · Off ${dto.offset}` : 'Offset --');
    }
  };
}

export function buildTlbModule(rect, layout, tlbSize, mats, maxAniso) {
  const grp = new THREE.Group();
  const bc = toBoard(rect.cx, rect.cy, layout);
  grp.position.set(bc.x, bc.y, 0);

  const { grp: body } = extrudedSlab(rect.w, rect.h, 22, 9, mats.chassis, HEX.smoke);
  grp.add(body);

  const { texEntry: plate, mesh: plateMesh } = addTopCap(grp, rect.w - 16, 24, 22.4, maxAniso);
  plateMesh.position.y = rect.h / 2 - 18;
  drawNameplate(plate, 'TLB', `Size ${tlbSize}`, 'neutral');

  const slotCount = tlbSize === 0 ? 1 : Math.min(6, tlbSize);
  const cols = slotCount > 3 ? 2 : 1;
  const rows = Math.ceil(slotCount / cols);
  const slotW = (rect.w - 22 - (cols - 1) * 6) / cols;
  const slotH = Math.min(26, (rect.h - 48 - (rows - 1) * 5) / rows);
  const slots = [];

  for (let i = 0; i < slotCount; i++) {
    const col = i % cols;
    const row = Math.floor(i / cols);
    const sg = new THREE.Group();
    const sx = -slotOffset(cols, slotW, 6) + col * (slotW + 6);
    const sy = (rect.h / 2 - 44) - row * (slotH + 5);
    sg.position.set(sx, sy, 22);

    const box = new THREE.Mesh(new THREE.BoxGeometry(slotW, slotH, 5), mats.keyIdle);
    box.position.z = 2.5;
    const edges = createEdgeOutline(box.geometry, HEX.graphite, 0.9);
    edges.position.z = 2.5;
    sg.add(box, edges);

    const { texEntry: cap } = addTopCap(sg, slotW - 2, slotH - 2, 5.2, maxAniso);
    drawSlotCap(cap, tlbSize === 0 ? 'Disabled' : '--', 'muted');
    grp.add(sg);
    slots.push({ sg, edges, cap, targetZ: 22 });
  }

  return {
    group: grp,
    slots,
    update(dto, tone) {
      const hasStep = dto && dto.stepIndex >= 0;
      drawNameplate(plate, 'TLB', `Size ${dto.tlbSize}`, tone);
      for (let i = 0; i < slots.length; i++) {
        const s = slots[i];
        if (dto.tlbSize === 0) {
          drawSlotCap(s.cap, 'Disabled (0)', 'muted');
          s.targetZ = 22;
          continue;
        }
        const entries = dto.tlbEntries || [];
        const isOverflow = i === slots.length - 1 && entries.length > slots.length;
        const entry = entries[i];
        if (isOverflow) {
          drawSlotCap(s.cap, `+${entries.length - i}`, 'lookup');
          s.targetZ = 22;
        } else if (hasStep && entry) {
          const hit = dto.outcome === 'TlbHit' && entry.pageNumber === dto.pageNumber && tone === 'hit';
          drawSlotCap(s.cap, `P${entry.pageNumber} → F${entry.frameNumber}`, hit ? 'hit' : 'neutral');
          s.targetZ = hit ? 28 : 22;
          s.edges.material.color.setHex(hit ? HEX.green : HEX.graphite);
        } else {
          drawSlotCap(s.cap, 'Empty', 'muted');
          s.targetZ = 22;
          s.edges.material.color.setHex(HEX.graphite);
        }
      }
    }
  };
}

export function buildPageTableModule(rect, layout, mats, maxAniso) {
  const grp = new THREE.Group();
  const bc = toBoard(rect.cx, rect.cy, layout);
  grp.position.set(bc.x, bc.y, 0);

  const { grp: body } = extrudedSlab(rect.w, rect.h, 24, 9, mats.chassis, HEX.smoke);
  grp.add(body);

  const { texEntry: plate, mesh: plateMesh } = addTopCap(grp, rect.w - 16, 24, 24.4, maxAniso);
  plateMesh.position.y = rect.h / 2 - 18;
  drawNameplate(plate, 'PAGE TABLE', 'READY', 'neutral');

  const slatCount = 6;
  const cols = 2;
  const rows = 3;
  const slatW = (rect.w - 22 - 6) / cols;
  const slatH = Math.min(25, (rect.h - 48 - 10) / rows);
  const slats = [];

  for (let i = 0; i < slatCount; i++) {
    const col = i % cols;
    const row = Math.floor(i / cols);
    const sg = new THREE.Group();
    sg.position.set(-slotOffset(cols, slatW, 6) + col * (slatW + 6), (rect.h / 2 - 44) - row * (slatH + 5), 24);
    const box = new THREE.Mesh(new THREE.BoxGeometry(slatW, slatH, 4.5), mats.keyIdle);
    box.position.z = 2.25;
    const edges = createEdgeOutline(box.geometry, HEX.graphite, 0.9);
    edges.position.z = 2.25;
    sg.add(box, edges);
    const { texEntry: cap } = addTopCap(sg, slatW - 2, slatH - 2, 4.7, maxAniso);
    drawSlotCap(cap, '--', 'muted');
    grp.add(sg);
    slats.push({ sg, edges, cap, targetZ: 24 });
  }

  return {
    group: grp,
    slats,
    update(dto, tone) {
      const hasStep = dto && dto.stepIndex >= 0;
      const badge = !hasStep ? 'READY' : dto.outcome === 'TlbHit' ? 'BYPASS' : dto.outcome === 'PageHit' ? 'HIT' : 'FAULT';
      drawNameplate(plate, 'PAGE TABLE', badge, tone);
      const entries = dto?.pageTableEntries || [];
      for (let i = 0; i < slats.length; i++) {
        const s = slats[i];
        const isOverflow = i === slats.length - 1 && entries.length > slats.length;
        const entry = entries[i];
        if (isOverflow) {
          drawSlotCap(s.cap, `+${entries.length - i}`, 'lookup');
          s.targetZ = 24;
        } else if (hasStep && entry) {
          const active = entry.pageNumber === dto.pageNumber && tone !== 'neutral';
          const lbl = `P${entry.pageNumber}: ${entry.isValid && entry.frameNumber !== null ? `F${entry.frameNumber}` : 'Disk'}`;
          const st = active ? (tone === 'fault' ? 'fault' : 'hit') : (entry.isValid ? 'neutral' : 'muted');
          drawSlotCap(s.cap, lbl, st);
          s.targetZ = active ? 29 : 24;
          s.edges.material.color.setHex(active ? (tone === 'fault' ? HEX.red : HEX.green) : HEX.graphite);
        } else {
          drawSlotCap(s.cap, '--', 'muted');
          s.targetZ = 24;
          s.edges.material.color.setHex(HEX.graphite);
        }
      }
    }
  };
}
