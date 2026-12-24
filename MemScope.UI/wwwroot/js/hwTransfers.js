import * as THREE from '../vendor/three/three.module.min.js';
import { COLORS, HEX, createEdgeOutline } from './hwMaterials.js';
import { createCanvasTexture, drawSlotCap, drawSpritePill } from './hwNodeTextures.js';

const ROUTE_KEYS = ['cpu-tlb', 'tlb-pt', 'pt-ram', 'tlb-ram', 'pt-disk', 'ram-disk-evict', 'disk-ram', 'ram-cpu'];

function easeInOut(t) {
  return t < 0.5 ? 2 * t * t : 1 - Math.pow(-2 * t + 2, 2) / 2;
}

export function computeCausalTimeline(dto, elapsedMs, reducedMotion) {
  const hasStep = dto && dto.stepIndex >= 0;
  if (!hasStep) {
    return {
      done: true, settled: true, platterSpin: 0, armAngle: -2.25,
      cpuLed: 'neutral', tlbTone: 'neutral', ptTone: 'neutral', ramTone: 'neutral', diskTone: 'neutral',
      hideRamFrame: -1, routes: {}, flyingBlock: null
    };
  }

  const S = Math.max(120, dto.segmentDurationMs || (dto.outcome === 'PageFault' ? 850 : 550));
  const speed = dto.isPaused ? 0 : (dto.speedMultiplier ?? 1);
  const t = reducedMotion ? 1e9 : elapsedMs;
  const vaHex = `0x${dto.virtualAddress.toString(16).toUpperCase().padStart(4, '0')}`;
  const routes = {};
  const frac = (start, dur) => Math.min(1, Math.max(0, (t - start) / dur));

  let cpuLed = 'lookup';
  let tlbTone = 'neutral';
  let ptTone = 'neutral';
  let ramTone = 'neutral';
  let diskTone = 'neutral';
  let platterSpin = 0;
  let armAngle = -2.25;
  let hideRamFrame = -1;
  let flyingBlock = null;
  let totalDur = S * 1.9;

  routes['cpu-tlb'] = { p: frac(S * 0.08, S * 0.52), tone: 'lookup', label: `VA ${vaHex} · P${dto.pageNumber}` };
  if (t >= S * 0.55) tlbTone = dto.outcome === 'TlbHit' ? 'hit' : 'lookup';

  if (dto.outcome === 'TlbHit') {
    routes['tlb-ram'] = { p: frac(S * 0.65, S * 0.55), tone: 'hit', label: `HIT → F${dto.frameNumber}` };
    if (t >= S * 1.15) ramTone = 'hit';
    routes['ram-cpu'] = { p: frac(S * 1.25, S * 0.45), tone: 'hit', label: `F${dto.frameNumber} + Off ${dto.offset}` };
    if (t >= S * 1.65) cpuLed = 'hit';
  } else {
    routes['tlb-pt'] = { p: frac(S * 0.65, S * 0.52), tone: 'lookup', label: `TLB MISS · P${dto.pageNumber}` };
    if (t >= S * 1.15) ptTone = dto.outcome === 'PageHit' ? 'hit' : 'fault';

    if (dto.outcome === 'PageHit') {
      totalDur = S * 2.65;
      routes['pt-ram'] = { p: frac(S * 1.25, S * 0.55), tone: 'hit', label: `PAGE HIT → F${dto.frameNumber}` };
      if (t >= S * 1.75) ramTone = 'hit';
      routes['ram-cpu'] = { p: frac(S * 1.90, S * 0.48), tone: 'hit', label: `F${dto.frameNumber} + Off ${dto.offset}` };
      if (t >= S * 2.35) cpuLed = 'hit';
    } else {
      const hasEvict = dto.evictedPageNumber !== null && dto.evictedPageNumber !== undefined;
      totalDur = hasEvict ? S * 3.85 : S * 3.35;

      routes['pt-disk'] = { p: frac(S * 1.25, S * 0.50), tone: 'fault', label: `FAULT · P${dto.pageNumber}` };
      if (t >= S * 1.70 && t < totalDur) {
        diskTone = 'fault';
        const spinWindow = Math.sin(Math.min(1, (t - S * 1.70) / (totalDur - S * 1.70)) * Math.PI);
        platterSpin = (reducedMotion || speed <= 0) ? 0 : 0.14 * spinWindow * speed;
        armAngle = -2.25 + 0.48 * spinWindow;
      }

      if (hasEvict) {
        const pEv = frac(S * 1.80, S * 0.65);
        routes['ram-disk-evict'] = { p: pEv, tone: 'amber', dashed: true, label: `EVICT P${dto.evictedPageNumber}` };
        if (pEv > 0 && pEv < 1) {
          hideRamFrame = dto.frameNumber;
          flyingBlock = { route: 'ram-disk-evict', p: pEv, label: `P${dto.evictedPageNumber}`, tone: 'amber' };
        }
      }

      const loadStart = hasEvict ? S * 2.50 : S * 1.85;
      const pLoad = frac(loadStart, S * 0.68);
      routes['disk-ram'] = { p: pLoad, tone: 'hit', label: `LOAD P${dto.pageNumber} → F${dto.frameNumber}` };
      if (pLoad > 0 && pLoad < 1) {
        hideRamFrame = dto.frameNumber;
        flyingBlock = { route: 'disk-ram', p: pLoad, label: `P${dto.pageNumber}`, tone: 'hit' };
      }

      const resolveStart = loadStart + S * 0.65;
      if (t >= resolveStart) ramTone = 'hit';
      routes['ram-cpu'] = { p: frac(resolveStart + S * 0.05, S * 0.45), tone: 'hit', label: `F${dto.frameNumber} + Off ${dto.offset}` };
      if (t >= resolveStart + S * 0.45) {
        cpuLed = 'fault';
        diskTone = 'fault';
      }
    }
  }

  const paused = !reducedMotion && speed <= 0 && t < totalDur;
  return {
    done: reducedMotion || t >= totalDur || paused,
    settled: reducedMotion || t >= totalDur,
    platterSpin, armAngle, cpuLed, tlbTone, ptTone, ramTone, diskTone, hideRamFrame, routes, flyingBlock
  };
}

export function buildTransferSystem(layout, mats, maxAniso) {
  const group = new THREE.Group();
  const routes = {};

  const coneGeo = new THREE.ConeGeometry(4.2, 10, 8);
  coneGeo.rotateX(Math.PI / 2);

  for (const key of ROUTE_KEYS) {
    const pts = layout.curves[key].map(p => new THREE.Vector3(p.x, p.y, p.z));
    const curve = new THREE.CatmullRomCurve3(pts);

    // Faint static guide curve
    const guidePts = curve.getPoints(32);
    const guideLine = new THREE.Line(new THREE.BufferGeometry().setFromPoints(guidePts), mats.guide);
    group.add(guideLine);

    let activeObj;
    if (key === 'ram-disk-evict') {
      activeObj = new THREE.Line(new THREE.BufferGeometry().setFromPoints(guidePts), mats.wireEvict);
      activeObj.computeLineDistances();
    } else {
      const tubeGeo = new THREE.TubeGeometry(curve, 36, 1.8, 8, false);
      activeObj = new THREE.Mesh(tubeGeo, mats.wireLookup);
    }
    activeObj.visible = false;
    group.add(activeObj);

    const arrow = new THREE.Mesh(coneGeo, mats.wireLookup);
    arrow.visible = false;
    group.add(arrow);

    const spriteTex = createCanvasTexture(220, 44, maxAniso);
    const spriteMat = new THREE.SpriteMaterial({ map: spriteTex.tex, transparent: true, depthTest: false });
    const sprite = new THREE.Sprite(spriteMat);
    sprite.scale.set(112, 22, 1);
    sprite.renderOrder = 20;
    sprite.visible = false;
    group.add(sprite);

    routes[key] = { curve, activeObj, arrow, sprite, spriteTex, lastLabel: '' };
  }

  // Physical 3D flying Page Block
  const blockGrp = new THREE.Group();
  const blockBox = new THREE.Mesh(new THREE.BoxGeometry(34, 24, 9), mats.pageBlock);
  const blockEdges = createEdgeOutline(blockBox.geometry, HEX.amber, 0.95);
  const blockCapTex = createCanvasTexture(48, 32, maxAniso);
  const blockCap = new THREE.Mesh(
    new THREE.PlaneGeometry(32, 22),
    new THREE.MeshBasicMaterial({ map: blockCapTex.tex, transparent: true, side: THREE.FrontSide })
  );
  blockCap.position.z = 4.7;
  blockGrp.add(blockBox, blockEdges, blockCap);
  blockGrp.visible = false;
  group.add(blockGrp);

  let lastBlockKey = '';

  function update(tl, reducedMotion) {
    for (const key of ROUTE_KEYS) {
      const r = routes[key];
      const state = tl.routes[key];
      if (!state || state.p <= 0) {
        r.activeObj.visible = false;
        r.arrow.visible = false;
        r.sprite.visible = false;
        continue;
      }

      const mat = state.tone === 'hit' ? mats.wireHit
        : state.tone === 'fault' ? mats.wireFault
        : state.tone === 'amber' ? mats.wireEvict
        : mats.wireLookup;

      r.activeObj.visible = true;
      r.activeObj.material = mat;

      const u = easeInOut(state.p);
      const pos = r.curve.getPointAt(u);
      const tan = r.curve.getTangentAt(u);

      if (state.p < 1 && !reducedMotion) {
        r.arrow.visible = true;
        r.arrow.material = state.tone === 'amber' ? mats.wireFault : mat;
        r.arrow.position.copy(pos);
        r.arrow.lookAt(pos.clone().add(tan));

        const cacheKey = `${state.label}|${state.tone}`;
        if (r.lastLabel !== cacheKey) {
          r.lastLabel = cacheKey;
          const accent = state.tone === 'hit' ? COLORS.green
            : state.tone === 'fault' ? COLORS.red
            : state.tone === 'amber' ? COLORS.amber
            : COLORS.teal;
          drawSpritePill(r.spriteTex, state.label, accent);
        }
        r.sprite.visible = true;
        r.sprite.position.set(pos.x, pos.y + 8, pos.z + 18);
      } else {
        r.arrow.visible = false;
        r.sprite.visible = false;
      }
    }

    if (tl.flyingBlock && !reducedMotion) {
      const fb = tl.flyingBlock;
      const r = routes[fb.route];
      if (r) {
        const u = easeInOut(fb.p);
        const pos = r.curve.getPointAt(u);
        blockGrp.visible = true;
        blockGrp.position.set(pos.x, pos.y, pos.z + 4);
        const key = `${fb.label}|${fb.tone}`;
        if (lastBlockKey !== key) {
          lastBlockKey = key;
          drawSlotCap(blockCapTex, fb.label, fb.tone);
          blockEdges.material.color.setHex(fb.tone === 'amber' ? HEX.amber : HEX.green);
        }
      }
    } else {
      blockGrp.visible = false;
    }
  }

  function samplePoint(key, p) {
    const r = routes[key];
    if (!r) return null;
    const u = easeInOut(Math.min(1, Math.max(0, p)));
    const pt = r.curve.getPointAt(u);
    return { x: pt.x, y: pt.y, z: pt.z };
  }

  return { group, update, samplePoint };
}
