import * as THREE from '../vendor/three/three.module.min.js';
import { HEX, createEdgeOutline } from './hwMaterials.js';
import { drawNameplate, drawSlotCap } from './hwNodeTextures.js';
import { toBoard } from './hwLayout.js';
import { addTopCap, extrudedSlab, slotOffset } from './hwMeshPrimitives.js';

export function buildRamModule(rect, layout, frameCount, algorithm, mats, maxAniso) {
  const grp = new THREE.Group();
  const bc = toBoard(rect.cx, rect.cy, layout);
  grp.position.set(bc.x, bc.y, 0);

  const { grp: rail } = extrudedSlab(rect.w, rect.h, 24, 9, mats.chassis, HEX.smoke);
  grp.add(rail);

  const clipGeo = new THREE.BoxGeometry(5, 16, 12);
  const cLeft = new THREE.Mesh(clipGeo, mats.port);
  cLeft.position.set(-rect.w / 2 + 1, 0, 16);
  const cRight = new THREE.Mesh(clipGeo, mats.port);
  cRight.position.set(rect.w / 2 - 1, 0, 16);
  const goldStrip = new THREE.Mesh(new THREE.BoxGeometry(rect.w * 0.7, 3, 2), mats.goldPin);
  goldStrip.position.set(-rect.w * 0.08, -rect.h / 2 + 2, 3);
  grp.add(cLeft, cRight, goldStrip);

  const { texEntry: plate, mesh: plateMesh } = addTopCap(grp, rect.w - 18, 24, 24.4, maxAniso);
  plateMesh.position.y = rect.h / 2 - 18;
  drawNameplate(plate, 'RAM', `${frameCount}F · ${algorithm}`, 'neutral');

  const visibleBays = Math.min(8, frameCount);
  const cols = visibleBays <= 4 ? visibleBays : 4;
  const rows = Math.ceil(visibleBays / cols);
  const bayW = Math.min(62, (rect.w - 24 - (cols - 1) * 6) / cols);
  const bayH = Math.min(34, (rect.h - 50 - (rows - 1) * 6) / rows);
  const bays = [];

  for (let i = 0; i < visibleBays; i++) {
    const col = i % cols;
    const row = Math.floor(i / cols);
    const bx = -slotOffset(cols, bayW, 6) + col * (bayW + 6);
    const by = (rect.h / 2 - 48) - row * (bayH + 6);

    const floor = new THREE.Mesh(new THREE.BoxGeometry(bayW, bayH, 2), mats.bayFloor);
    floor.position.set(bx, by, 23.5);
    const rim = createEdgeOutline(floor.geometry, HEX.smoke, 0.85);
    rim.position.copy(floor.position);
    grp.add(floor, rim);

    const blockGrp = new THREE.Group();
    blockGrp.position.set(bx, by, 25);
    const blockMesh = new THREE.Mesh(new THREE.BoxGeometry(bayW - 4, bayH - 4, 7), mats.pageBlock);
    blockMesh.position.z = 3.5;
    const blockEdges = createEdgeOutline(blockMesh.geometry, HEX.smoke, 0.9);
    blockEdges.position.z = 3.5;
    blockGrp.add(blockMesh, blockEdges);

    const { texEntry: cap } = addTopCap(blockGrp, bayW - 6, bayH - 6, 7.2, maxAniso);
    grp.add(blockGrp);
    bays.push({ bx, by, bayW, bayH, blockGrp, blockEdges, cap });
  }

  return {
    group: grp,
    bays,
    getBayBoardPos(frameNum) {
      const b = bays[Math.min(Math.max(0, frameNum), bays.length - 1)];
      return b ? { x: bc.x + b.bx, y: bc.y + b.by, z: 32 } : { x: bc.x, y: bc.y, z: 32 };
    },
    update(dto, tone, hideFrame = -1) {
      const hasStep = dto && dto.stepIndex >= 0;
      drawNameplate(plate, 'RAM', `${dto.frameCount}F · ${dto.algorithm}`, tone);
      const frames = hasStep && dto.frames?.length
        ? dto.frames
        : Array.from({ length: dto.frameCount }, (_, i) => ({ frameNumber: i, pageNumber: null }));

      for (let i = 0; i < bays.length; i++) {
        const bay = bays[i];
        const isOverflow = i === bays.length - 1 && frames.length > bays.length;
        const f = frames[i];
        if (isOverflow) {
          bay.blockGrp.visible = true;
          drawSlotCap(bay.cap, `+${frames.length - i}F`, 'lookup');
          continue;
        }
        if (!f || f.pageNumber === null || f.frameNumber === hideFrame) {
          bay.blockGrp.visible = false;
        } else {
          bay.blockGrp.visible = true;
          const active = hasStep && f.frameNumber === dto.frameNumber && tone !== 'neutral';
          drawSlotCap(bay.cap, `F${f.frameNumber}:P${f.pageNumber}`, active ? (tone === 'fault' ? 'fault' : 'hit') : 'neutral');
          bay.blockEdges.material.color.setHex(active ? (tone === 'fault' ? HEX.red : HEX.green) : HEX.smoke);
        }
      }
    }
  };
}

export function buildDiskModule(rect, layout, platterRect, diskButtons, mats, maxAniso) {
  const grp = new THREE.Group();
  const bc = toBoard(rect.cx, rect.cy, layout);
  grp.position.set(bc.x, bc.y, 0);

  const { grp: chassis } = extrudedSlab(rect.w, rect.h, 30, 10, mats.chassis, HEX.smoke);
  grp.add(chassis);

  const { texEntry: plate, mesh: plateMesh } = addTopCap(grp, rect.w - platterRect.reserveRight - 16, 24, 30.4, maxAniso);
  plateMesh.position.set(-platterRect.reserveRight / 2, rect.h / 2 - 18, 30.4);
  drawNameplate(plate, 'DISK · SWAP', 'IDLE', 'neutral');

  const px = platterRect.cx - rect.cx;
  const py = rect.cy - platterRect.cy;
  const wellGeo = new THREE.CylinderGeometry(platterRect.radius + 4, platterRect.radius + 4, 3, 32);
  wellGeo.rotateX(Math.PI / 2);
  const well = new THREE.Mesh(wellGeo, mats.bayFloor);
  well.position.set(px, py, 29.2);
  grp.add(well);

  const platterGrp = new THREE.Group();
  platterGrp.position.set(px, py, 31);
  const discGeo = new THREE.CylinderGeometry(platterRect.radius, platterRect.radius, 2.2, 36);
  discGeo.rotateX(Math.PI / 2);
  const hubGeo = new THREE.CylinderGeometry(platterRect.radius * 0.28, platterRect.radius * 0.28, 3.0, 20);
  hubGeo.rotateX(Math.PI / 2);
  const notch = new THREE.Mesh(new THREE.BoxGeometry(platterRect.radius * 0.6, 2, 2.6), mats.hub);
  notch.position.x = platterRect.radius * 0.42;
  platterGrp.add(new THREE.Mesh(discGeo, mats.platter), new THREE.Mesh(hubGeo, mats.hub), notch);
  grp.add(platterGrp);

  const armPivot = new THREE.Group();
  armPivot.position.set(px + platterRect.radius * 0.88, py - platterRect.radius * 0.82, 33.4);
  const armBar = new THREE.Mesh(new THREE.BoxGeometry(platterRect.radius * 0.95, 2.6, 1.8), mats.hub);
  armBar.position.set(-platterRect.radius * 0.42, 0, 0);
  armPivot.rotation.z = -2.25;
  armPivot.add(armBar);
  grp.add(armPivot);

  const pageKeyMeshes = [];
  const keys = [];
  for (const btn of diskButtons) {
    const kx = btn.lx + btn.w / 2 - rect.w / 2;
    const ky = rect.h / 2 - (btn.ly + btn.h / 2);
    const keyMesh = new THREE.Mesh(new THREE.BoxGeometry(btn.w, btn.h, 6), mats.keyIdle);
    keyMesh.position.set(kx, ky, 33);
    keyMesh.userData.pageNumber = btn.page;
    const { texEntry: cap } = addTopCap(keyMesh, btn.w - 2, btn.h - 2, 3.2, maxAniso);
    drawSlotCap(cap, `P${btn.page}`, 'neutral');
    grp.add(keyMesh);
    pageKeyMeshes.push(keyMesh);
    keys.push({ page: btn.page, kx, ky, keyMesh, cap });
  }

  return {
    group: grp,
    platterGrp,
    armPivot,
    pageKeyMeshes,
    getKeyBoardPos(pageNum) {
      const k = keys[Math.min(Math.max(0, pageNum), keys.length - 1)];
      return k ? { x: bc.x + k.kx, y: bc.y + k.ky, z: 36 } : { x: bc.x, y: bc.y, z: 36 };
    },
    update(dto, tone, hoveredPage = -1, pressedPage = -1) {
      const hasStep = dto && dto.stepIndex >= 0;
      const status = !hasStep ? 'IDLE'
        : dto.outcome === 'PageFault' && dto.evictedPageNumber !== null ? `SWAP P${dto.evictedPageNumber}→P${dto.pageNumber}`
        : dto.outcome === 'PageFault' ? `LOAD P${dto.pageNumber}` : 'IDLE';
      drawNameplate(plate, 'DISK · SWAP', status, tone);

      for (const k of keys) {
        const isLoad = hasStep && dto.outcome === 'PageFault' && dto.pageNumber === k.page;
        const isEvict = hasStep && dto.outcome === 'PageFault' && dto.evictedPageNumber === k.page;
        const isHover = hoveredPage === k.page;
        const isPress = pressedPage === k.page;
        k.keyMesh.material = isPress ? mats.keyPressed : isHover ? mats.keyHover : mats.keyIdle;
        k.keyMesh.position.z = isPress ? 31.2 : isHover ? 34.5 : 33;
        const st = isLoad ? 'fault' : isEvict ? 'amber' : isPress ? 'active' : isHover ? 'hover' : 'neutral';
        drawSlotCap(k.cap, `P${k.page}`, st);
      }
    }
  };
}
