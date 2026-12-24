import * as THREE from '../vendor/three/three.module.min.js';
import { getOverviewShot } from './hwCameraDirector.js';

const MIN_ELEVATION = 14 * (Math.PI / 180);
const MAX_ELEVATION = 84 * (Math.PI / 180);
const MIN_ZOOM = 0.42;
const MAX_ZOOM = 1.85;
const ORBIT_SENSITIVITY = 0.007;
const ZOOM_SENSITIVITY = 0.0012;
const DAMPING = 0.16;

export function createCameraController({
  canvasEl,
  camera,
  dotNetRef,
  initialFollow,
  getLayout,
  getReducedMotion,
  hasRenderer,
  hitTestDiskKey,
  onDiskPointerState,
  kickLoop
}) {
  const home = getOverviewShot();
  let azimuth = home.azimuth;
  let elevation = home.elevation;
  let targetAzimuth = home.azimuth;
  let targetElevation = home.elevation;
  let zoomFactor = home.zoom;
  let targetZoom = home.zoom;
  let panX = home.panX;
  let panY = home.panY;
  let panZ = home.targetZ;
  let targetPanX = home.panX;
  let targetPanY = home.panY;
  let targetPanZ = home.targetZ;
  let followEnabled = Boolean(initialFollow);
  let camDist = 720;

  let dragging = false;
  let dragMode = 'orbit';
  let dragStartX = 0;
  let dragStartY = 0;
  let pointerTravel = 0;
  let hoveredPage = -1;
  let pressedPage = -1;
  let lastPinchDist = 0;
  const activePointers = new Map();

  function interruptFollowCamera() {
    if (!followEnabled) return;
    followEnabled = false;
    dotNetRef?.invokeMethodAsync('HandleFollowCameraInterrupted');
  }

  function applyPanDelta(dx, dy) {
    const layout = getLayout();
    if (!layout) return;
    const scale = (camDist * zoomFactor) / Math.max(layout.height, 260) * 0.55;
    const sinA = Math.sin(azimuth);
    const cosA = Math.cos(azimuth);
    targetPanX = THREE.MathUtils.clamp(targetPanX + (-dx * cosA - dy * sinA) * scale, -layout.width * 0.45, layout.width * 0.45);
    targetPanY = THREE.MathUtils.clamp(targetPanY + (-dx * sinA + dy * cosA) * scale, -layout.height * 0.45, layout.height * 0.45);
  }

  function dampCamera(rate = DAMPING) {
    if (getReducedMotion()) {
      azimuth = targetAzimuth; elevation = targetElevation; zoomFactor = targetZoom;
      panX = targetPanX; panY = targetPanY; panZ = targetPanZ;
      return false;
    }
    const moving = Math.abs(targetAzimuth - azimuth) > 0.001
      || Math.abs(targetElevation - elevation) > 0.001
      || Math.abs(targetZoom - zoomFactor) > 0.001
      || Math.abs(targetPanX - panX) > 0.25
      || Math.abs(targetPanY - panY) > 0.25
      || Math.abs(targetPanZ - panZ) > 0.2;
    if (moving) {
      azimuth += (targetAzimuth - azimuth) * rate;
      elevation += (targetElevation - elevation) * rate;
      zoomFactor += (targetZoom - zoomFactor) * rate;
      panX += (targetPanX - panX) * rate;
      panY += (targetPanY - panY) * rate;
      panZ += (targetPanZ - panZ) * rate;
    } else {
      azimuth = targetAzimuth; elevation = targetElevation; zoomFactor = targetZoom;
      panX = targetPanX; panY = targetPanY; panZ = targetPanZ;
    }
    return moving;
  }

  function updateCameraPosition() {
    if (!camera) return;
    const dist = camDist * zoomFactor;
    const horiz = dist * Math.cos(elevation);
    camera.position.set(panX + horiz * Math.sin(azimuth), panY - horiz * Math.cos(azimuth), panZ + dist * Math.sin(elevation));
    camera.up.set(0, 0, 1);
    camera.lookAt(panX, panY, panZ);
  }

  function getPinchDistance() {
    if (activePointers.size < 2) return 0;
    const pts = Array.from(activePointers.values());
    return Math.hypot(pts[0].x - pts[1].x, pts[0].y - pts[1].y);
  }

  const onPointerDown = (e) => {
    activePointers.set(e.pointerId, { x: e.clientX, y: e.clientY });
    if (activePointers.size === 2) {
      dragging = false; pressedPage = -1; lastPinchDist = getPinchDistance(); return;
    }
    dragging = true;
    dragMode = (e.button === 1 || e.button === 2 || e.shiftKey) ? 'pan' : 'orbit';
    dragStartX = e.clientX; dragStartY = e.clientY; pointerTravel = 0;
    if (dragMode === 'orbit') {
      const page = hitTestDiskKey(e.clientX, e.clientY);
      if (page >= 0) { pressedPage = page; onDiskPointerState(hoveredPage, pressedPage); }
    }
  };

  const onPointerMove = (e) => {
    if (activePointers.has(e.pointerId)) activePointers.set(e.pointerId, { x: e.clientX, y: e.clientY });
    if (activePointers.size === 2) {
      const dist = getPinchDistance();
      if (lastPinchDist > 0 && dist > 0) {
        interruptFollowCamera();
        targetZoom = THREE.MathUtils.clamp(targetZoom * (lastPinchDist / dist), MIN_ZOOM, MAX_ZOOM);
        kickLoop(true);
      }
      lastPinchDist = dist;
      return;
    }
    if (dragging) {
      const dx = e.clientX - dragStartX; const dy = e.clientY - dragStartY;
      pointerTravel += Math.hypot(dx, dy);
      dragStartX = e.clientX; dragStartY = e.clientY;
      if (pointerTravel > 5) {
        interruptFollowCamera();
        canvasEl.style.cursor = 'grabbing';
        if (dragMode === 'pan') applyPanDelta(dx, dy);
        else {
          targetAzimuth -= dx * ORBIT_SENSITIVITY;
          targetElevation = THREE.MathUtils.clamp(targetElevation + dy * ORBIT_SENSITIVITY, MIN_ELEVATION, MAX_ELEVATION);
        }
        kickLoop(true);
      }
      return;
    }
    const page = e.target === canvasEl ? hitTestDiskKey(e.clientX, e.clientY) : -1;
    if (page !== hoveredPage) {
      hoveredPage = page;
      canvasEl.style.cursor = page >= 0 ? 'pointer' : 'grab';
      onDiskPointerState(hoveredPage, pressedPage);
    }
  };

  const onPointerUp = (e) => {
    activePointers.delete(e.pointerId);
    if (activePointers.size < 2) lastPinchDist = 0;
    const wasTap = dragging && dragMode === 'orbit' && e.button === 0 && pointerTravel <= 5;
    dragging = false;
    canvasEl.style.cursor = hoveredPage >= 0 ? 'pointer' : 'grab';
    if (pressedPage !== -1) { pressedPage = -1; onDiskPointerState(hoveredPage, pressedPage); }
    if (wasTap) {
      const page = hitTestDiskKey(e.clientX, e.clientY);
      if (page >= 0) dotNetRef?.invokeMethodAsync('HandleDiskPageClick', page);
    }
  };

  const onWheel = (e) => {
    if (!hasRenderer()) return;
    e.preventDefault();
    interruptFollowCamera();
    const dy = e.deltaMode === 1 ? e.deltaY * 18 : e.deltaMode === 2 ? e.deltaY * 240 : e.deltaY;
    targetZoom = THREE.MathUtils.clamp(targetZoom * Math.exp(dy * ZOOM_SENSITIVITY), MIN_ZOOM, MAX_ZOOM);
    kickLoop(true);
  };

  const onContextMenu = (e) => { if (hasRenderer()) e.preventDefault(); };
  const onDoubleClick = () => {
    interruptFollowCamera();
    const reset = getOverviewShot();
    targetAzimuth = reset.azimuth; targetElevation = reset.elevation; targetZoom = reset.zoom;
    targetPanX = reset.panX; targetPanY = reset.panY; targetPanZ = reset.targetZ;
    kickLoop();
  };

  canvasEl.style.cursor = 'grab';
  canvasEl.addEventListener('pointerdown', onPointerDown);
  canvasEl.addEventListener('wheel', onWheel, { passive: false });
  canvasEl.addEventListener('contextmenu', onContextMenu);
  canvasEl.addEventListener('dblclick', onDoubleClick);
  window.addEventListener('pointermove', onPointerMove, { passive: true });
  window.addEventListener('pointerup', onPointerUp, { passive: true });
  window.addEventListener('pointercancel', onPointerUp, { passive: true });

  return {
    setCamDist(d) { camDist = d; },
    setFollow(v) { followEnabled = Boolean(v); },
    isFollowEnabled() { return followEnabled; },
    getPointerState() { return { hoveredPage, pressedPage }; },
    applyTarget(shot) {
      targetPanX = shot.panX; targetPanY = shot.panY; targetPanZ = shot.targetZ;
      targetZoom = shot.zoom; targetElevation = shot.elevation; targetAzimuth = shot.azimuth;
    },
    step(rate) {
      const moved = dampCamera(rate);
      updateCameraPosition();
      return moved;
    },
    dispose() {
      canvasEl.removeEventListener('pointerdown', onPointerDown);
      canvasEl.removeEventListener('wheel', onWheel);
      canvasEl.removeEventListener('contextmenu', onContextMenu);
      canvasEl.removeEventListener('dblclick', onDoubleClick);
      window.removeEventListener('pointermove', onPointerMove);
      window.removeEventListener('pointerup', onPointerUp);
      window.removeEventListener('pointercancel', onPointerUp);
    }
  };
}
