import * as THREE from '../vendor/three/three.module.min.js';
import { HEX, createHardwareMaterials, disposeObjectTree, whenFontsReady } from './hwMaterials.js';
import { computeLayout } from './hwLayout.js';
import { buildPcbBase } from './hwMeshPrimitives.js';
import { buildCpuModule, buildPageTableModule, buildTlbModule } from './hwCoreModules.js';
import { buildDiskModule, buildRamModule } from './hwStorageModules.js';
import { buildTransferSystem, computeCausalTimeline } from './hwTransfers.js';
import { computeFollowShot, getOverviewShot } from './hwCameraDirector.js';
import { createCameraController } from './hwCameraController.js';
import { hitTestFallback2D, renderFallback2D } from './hwFallback2d.js';

export function createScene(canvasEl, stageEl, dotNetRef, initialDto, options = {}) {
  if (!canvasEl || !stageEl) return null;

  const showcaseMode = Boolean(options?.showcaseMode);
  const sc = options?.showcaseCamera || {};
  const showcaseElevDeg = sc.elevationDeg ?? 18;
  const showcaseAzDeg = sc.azimuthDeg ?? -48;
  const showcaseDistScale = sc.distanceScale ?? 0.68;
  const showcaseLookXRatio = sc.lookXRatio ?? -0.08;
  const showcaseLookY = sc.lookY ?? 18;
  const showcaseLookZ = sc.lookZ ?? 18;
  let showcaseVisible = true;

  let dto = initialDto;
  let layout = null;
  let animElapsedMs = 0;
  let lastFrameTime = performance.now();
  let rafId = 0;
  let resizeTimer = 0;
  let isVisible = !document.hidden;
  let contextLost = false;
  let disposed = false;

  const motionQuery = window.matchMedia('(prefers-reduced-motion: reduce)');
  let reducedMotion = motionQuery.matches;

  let renderer = null;
  let scene = null;
  let camera = null;
  let raycaster = null;
  let boardRoot = null;
  let mats = null;
  let modules = null;
  let transfers = null;
  let lastConfigKey = '';
  let lastState = { cpu: '', tlb: '', pt: '', ram: '', disk: '', hide: -1 };

  try {
    renderer = new THREE.WebGLRenderer({ canvas: canvasEl, antialias: true, alpha: showcaseMode, powerPreference: 'high-performance' });
    renderer.setPixelRatio(Math.min(window.devicePixelRatio || 1, 2));
    renderer.outputColorSpace = THREE.SRGBColorSpace;
    renderer.toneMapping = THREE.ACESFilmicToneMapping;
    renderer.toneMappingExposure = showcaseMode ? 1.12 : 1.05;
    renderer.setClearColor(showcaseMode ? 0x000000 : HEX.void, showcaseMode ? 0 : 1);

    scene = new THREE.Scene();
    camera = new THREE.PerspectiveCamera(32, 1, 10, 5000);
    camera.up.set(0, 0, 1);
    raycaster = new THREE.Raycaster();
    mats = createHardwareMaterials();

    const hemi = new THREE.HemisphereLight(showcaseMode ? 0xe0eef5 : 0xd8dfe8, 0x0a0c0f, showcaseMode ? 1.7 : 1.55);
    const keyLight = new THREE.DirectionalLight(0xffffff, showcaseMode ? 1.55 : 1.45);
    keyLight.position.set(-180, 260, 460);
    const rimLight = new THREE.DirectionalLight(showcaseMode ? 0x7ee0ec : 0x9fb4d8, showcaseMode ? 0.85 : 0.55);
    rimLight.position.set(240, -180, 220);
    scene.add(hemi, keyLight, rimLight);

    boardRoot = new THREE.Group();
    scene.add(boardRoot);
  } catch {
    disposeObjectTree(boardRoot);
    if (mats) {
      for (const m of Object.values(mats)) m.dispose();
      mats = null;
    }
    renderer?.dispose();
    renderer = null;
  }

  function kickLoop(onlyIfIdle = false) {
    if (disposed || !layout) return;
    if (onlyIfIdle && rafId) return;
    if (rafId) cancelAnimationFrame(rafId);
    lastFrameTime = performance.now();
    if (reducedMotion || !isVisible) {
      rafId = 0;
      renderFrame(performance.now());
      return;
    }
    rafId = requestAnimationFrame(renderFrame);
  }

  function hitTestDiskKey(clientX, clientY) {
    if (!layout) return -1;
    if (renderer && raycaster && modules?.disk) {
      const rect = canvasEl.getBoundingClientRect();
      if (rect.width <= 0 || rect.height <= 0) return -1;
      const ndc = new THREE.Vector2(
        ((clientX - rect.left) / rect.width) * 2 - 1,
        -((clientY - rect.top) / rect.height) * 2 + 1
      );
      raycaster.setFromCamera(ndc, camera);
      const hits = raycaster.intersectObjects(modules.disk.pageKeyMeshes, false);
      return hits.length > 0 ? hits[0].object.userData.pageNumber : -1;
    }
    return hitTestFallback2D(layout, canvasEl, clientX, clientY);
  }

  const camCtrl = showcaseMode
    ? null
    : createCameraController({
        canvasEl,
        camera,
        dotNetRef,
        initialFollow: initialDto?.followCamera,
        getLayout: () => layout,
        getReducedMotion: () => reducedMotion,
        hasRenderer: () => Boolean(renderer),
        hitTestDiskKey,
        onDiskPointerState: (hov, prs) => {
          modules?.disk.update(dto, lastState.disk || 'neutral', hov, prs);
          if (!rafId) renderFrame(performance.now());
        },
        kickLoop
      });

  function rebuildBoard() {
    const parentW = stageEl.clientWidth;
    if (parentW <= 0) return;
    const parentH = stageEl.clientHeight;

    const layoutW = showcaseMode ? Math.max(1140, parentW) : parentW;
    layout = computeLayout(layoutW);
    const viewW = parentW;
    const viewH = showcaseMode && parentH > 0 ? parentH : layout.height;
    canvasEl.style.width = `${viewW}px`;
    canvasEl.style.height = `${viewH}px`;

    if (!renderer) {
      const dpr = Math.min(window.devicePixelRatio || 1, 2);
      canvasEl.width = Math.round(viewW * dpr);
      canvasEl.height = Math.round(viewH * dpr);
      renderFrame(performance.now());
      return;
    }

    const dpr = Math.min(window.devicePixelRatio || 1, 2);
    renderer.setPixelRatio(dpr);
    renderer.setSize(viewW, viewH, false);
    camera.aspect = viewW / viewH;
    const fovRad = THREE.MathUtils.degToRad(camera.fov / 2);
    const baseDist = Math.max(layout.height * 1.15, (layout.height / 2) / Math.tan(fovRad) * 1.16);
    if (camCtrl) {
      camCtrl.setCamDist(baseDist);
    } else {
      const dist = baseDist * showcaseDistScale;
      const elev = THREE.MathUtils.degToRad(showcaseElevDeg);
      const az = THREE.MathUtils.degToRad(showcaseAzDeg);
      const lookX = layout.width * showcaseLookXRatio;
      camera.position.set(
        lookX + dist * Math.cos(elev) * Math.sin(az),
        showcaseLookY - dist * Math.cos(elev) * Math.cos(az),
        showcaseLookZ + dist * Math.sin(elev)
      );
      camera.up.set(0, 0, 1);
      camera.lookAt(lookX, showcaseLookY, showcaseLookZ);
    }
    camera.updateProjectionMatrix();

    while (boardRoot.children.length > 0) {
      const child = boardRoot.children[0];
      boardRoot.remove(child);
      disposeObjectTree(child);
    }

    const maxAniso = renderer.capabilities.getMaxAnisotropy();
    const { cpu, tlb, pt, ram, disk } = layout.nodes;

    boardRoot.add(buildPcbBase(layout, mats, maxAniso));
    const cpuMod = buildCpuModule(cpu, layout, mats, maxAniso);
    const tlbMod = buildTlbModule(tlb, layout, dto?.tlbSize ?? 2, mats, maxAniso);
    const ptMod = buildPageTableModule(pt, layout, mats, maxAniso);
    const ramMod = buildRamModule(ram, layout, dto?.frameCount ?? 3, dto?.algorithm ?? 'LRU', mats, maxAniso);
    const diskMod = buildDiskModule(disk, layout, layout.platter, layout.diskButtons, mats, maxAniso);

    boardRoot.add(cpuMod.group, tlbMod.group, ptMod.group, ramMod.group, diskMod.group);
    transfers = buildTransferSystem(layout, mats, maxAniso);
    boardRoot.add(transfers.group);

    modules = { cpu: cpuMod, tlb: tlbMod, pt: ptMod, ram: ramMod, disk: diskMod };
    lastConfigKey = showcaseMode
      ? `${dto?.tlbSize ?? 2}:${dto?.frameCount ?? 3}:${parentW}:${parentH}`
      : `${dto?.tlbSize ?? 2}:${dto?.frameCount ?? 3}:${layout.width}:${layout.height}`;
    lastState = { cpu: '', tlb: '', pt: '', ram: '', disk: '', hide: -1 };
    renderFrame(performance.now());
  }

  function renderFrame(now) {
    if (disposed || !layout || contextLost) return;
    const dt = Math.min(100, Math.max(0, now - lastFrameTime));
    lastFrameTime = now;
    const paused = Boolean(dto?.isPaused);
    const speed = paused ? 0 : Math.max(0, dto?.speedMultiplier ?? 1);
    if (!reducedMotion && speed > 0) animElapsedMs += dt * speed;

    const tl = computeCausalTimeline(dto, animElapsedMs, reducedMotion);
    const { hoveredPage, pressedPage } = camCtrl ? camCtrl.getPointerState() : { hoveredPage: -1, pressedPage: -1 };

    if (!renderer) {
      renderFallback2D(canvasEl, layout, hoveredPage);
      if (!tl.done && isVisible && !reducedMotion) rafId = requestAnimationFrame(renderFrame);
      else rafId = 0;
      return;
    }

    let needsMore = !tl.done;
    if (camCtrl) {
      let camRate = 0.16;
      if (camCtrl.isFollowEnabled() && !reducedMotion && !paused) {
        camCtrl.applyTarget(computeFollowShot(dto, animElapsedMs, layout, modules, transfers) || getOverviewShot());
        camRate = Math.min(0.26, 0.10 + speed * 0.04);
      }
      if (camCtrl.step(camRate)) needsMore = true;
    }

    if (lastState.cpu !== tl.cpuLed) { lastState.cpu = tl.cpuLed; modules.cpu.setState(dto, tl.cpuLed); }
    if (lastState.tlb !== tl.tlbTone) { lastState.tlb = tl.tlbTone; modules.tlb.update(dto, tl.tlbTone); }
    if (lastState.pt !== tl.ptTone) { lastState.pt = tl.ptTone; modules.pt.update(dto, tl.ptTone); }
    if (lastState.ram !== tl.ramTone || lastState.hide !== tl.hideRamFrame) {
      lastState.ram = tl.ramTone;
      lastState.hide = tl.hideRamFrame;
      modules.ram.update(dto, tl.ramTone, tl.hideRamFrame);
    }
    if (lastState.disk !== tl.diskTone) { lastState.disk = tl.diskTone; modules.disk.update(dto, tl.diskTone, hoveredPage, pressedPage); }

    if (!paused) {
      for (const s of [...modules.tlb.slots, ...modules.pt.slats]) {
        if (Math.abs(s.targetZ - s.sg.position.z) > 0.05) {
          s.sg.position.z += (s.targetZ - s.sg.position.z) * 0.22;
          needsMore = true;
        }
      }
      if (tl.platterSpin > 0) { modules.disk.platterGrp.rotation.z -= tl.platterSpin; needsMore = true; }
      modules.disk.armPivot.rotation.z += (tl.armAngle - modules.disk.armPivot.rotation.z) * 0.2;
    }

    transfers.update(tl, reducedMotion);
    renderer.render(scene, camera);

    if (needsMore && isVisible && showcaseVisible && !reducedMotion) rafId = requestAnimationFrame(renderFrame);
    else rafId = 0;
  }

  const onVisibility = () => { isVisible = !document.hidden; if (isVisible) kickLoop(); };
  const onMotionChange = (e) => { reducedMotion = e.matches; kickLoop(); };
  const onContextLost = (e) => { e.preventDefault(); contextLost = true; if (rafId) { cancelAnimationFrame(rafId); rafId = 0; } };
  const onContextRestored = () => { contextLost = false; rebuildBoard(); kickLoop(); };

  canvasEl.addEventListener('webglcontextlost', onContextLost);
  canvasEl.addEventListener('webglcontextrestored', onContextRestored);
  document.addEventListener('visibilitychange', onVisibility);
  motionQuery.addEventListener('change', onMotionChange);

  const ro = new ResizeObserver(() => {
    if (resizeTimer) clearTimeout(resizeTimer);
    resizeTimer = window.setTimeout(() => { resizeTimer = 0; if (disposed) return; rebuildBoard(); kickLoop(); }, 120);
  });
  ro.observe(stageEl);

  let heroIo = null;
  if (showcaseMode && 'IntersectionObserver' in window) {
    heroIo = new IntersectionObserver(
      (entries) => {
        showcaseVisible = entries.some((e) => e.isIntersecting);
        if (showcaseVisible) kickLoop(true);
        else if (rafId) { cancelAnimationFrame(rafId); rafId = 0; }
      },
      { threshold: 0.02 }
    );
    heroIo.observe(stageEl);
  }

  whenFontsReady(() => {
    if (!disposed) {
      lastState = { cpu: '', tlb: '', pt: '', ram: '', disk: '', hide: -1 };
      if (!rafId) renderFrame(performance.now());
    }
  });

  rebuildBoard();
  kickLoop();

  return {
    updateStep(nextDto) {
      const stepSig = (d) => `${d?.stepIndex ?? -1}|${d?.outcome ?? ''}|${d?.virtualAddress ?? 0}|${d?.pageNumber ?? 0}|${d?.frameNumber ?? 0}|${d?.evictedPageNumber ?? ''}`;
      const cfgKey = showcaseMode
        ? `${nextDto?.tlbSize ?? 2}:${nextDto?.frameCount ?? 3}:${stageEl.clientWidth}:${stageEl.clientHeight}`
        : `${nextDto?.tlbSize ?? 2}:${nextDto?.frameCount ?? 3}:${layout?.width ?? 0}:${layout?.height ?? 0}`;
      const stepChanged = stepSig(nextDto) !== stepSig(dto);
      camCtrl?.setFollow(nextDto?.followCamera);
      dto = nextDto;
      if (stepChanged || cfgKey !== lastConfigKey) animElapsedMs = 0;
      lastFrameTime = performance.now();
      if (cfgKey !== lastConfigKey) rebuildBoard();
      else if (stepChanged) lastState = { cpu: '', tlb: '', pt: '', ram: '', disk: '', hide: -1 };
      kickLoop();
    },
    dispose() {
      disposed = true;
      if (rafId) cancelAnimationFrame(rafId);
      if (resizeTimer) clearTimeout(resizeTimer);
      ro.disconnect();
      heroIo?.disconnect();
      camCtrl?.dispose();
      canvasEl.removeEventListener('webglcontextlost', onContextLost);
      canvasEl.removeEventListener('webglcontextrestored', onContextRestored);
      document.removeEventListener('visibilitychange', onVisibility);
      motionQuery.removeEventListener('change', onMotionChange);
      if (renderer) {
        disposeObjectTree(boardRoot);
        if (mats) {
          for (const m of Object.values(mats)) m.dispose();
        }
        renderer.dispose();
      }
    }
  };
}
