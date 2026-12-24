import * as THREE from '../vendor/three/three.module.min.js';

export const COLORS = {
  void: '#08090a',
  pcb: '#0a0b0c',
  carbon: '#0f1011',
  obsidian: '#161718',
  graphite: '#23252a',
  smoke: '#383b3f',
  ash: '#62666d',
  fog: '#8a8f98',
  mist: '#d0d6e0',
  paper: '#ffffff',
  teal: '#02b8cc',
  green: '#27a644',
  red: '#eb5757',
  amber: '#f59e0b',
  goldMuted: '#9a8438'
};

export const HEX = {
  void: 0x08090a,
  pcb: 0x0a0b0c,
  carbon: 0x0f1011,
  obsidian: 0x161718,
  chassis: 0x141619,
  ihs: 0x22252b,
  graphite: 0x23252a,
  smoke: 0x383b3f,
  platter: 0x2b3038,
  hub: 0x565c68,
  goldMuted: 0x8d7934,
  teal: 0x02b8cc,
  green: 0x27a644,
  red: 0xeb5757,
  amber: 0xf59e0b
};

export function createRoundedRectShape(w, h, r) {
  const hw = w / 2;
  const hh = h / 2;
  const rad = Math.min(r, hw, hh);
  const s = new THREE.Shape();
  s.moveTo(-hw + rad, -hh);
  s.lineTo(hw - rad, -hh);
  s.quadraticCurveTo(hw, -hh, hw, -hh + rad);
  s.lineTo(hw, hh - rad);
  s.quadraticCurveTo(hw, hh, hw - rad, hh);
  s.lineTo(-hw + rad, hh);
  s.quadraticCurveTo(-hw, hh, -hw, hh - rad);
  s.lineTo(-hw, -hh + rad);
  s.quadraticCurveTo(-hw, -hh, -hw + rad, -hh);
  return s;
}

export function createEdgeOutline(geometry, color = HEX.smoke, opacity = 0.85, thresholdAngle = 18) {
  const edgesGeo = new THREE.EdgesGeometry(geometry, thresholdAngle);
  const mat = new THREE.LineBasicMaterial({ color, transparent: opacity < 1, opacity });
  return new THREE.LineSegments(edgesGeo, mat);
}

export function createHardwareMaterials() {
  const std = (color, roughness, metalness) =>
    new THREE.MeshStandardMaterial({ color, roughness, metalness });

  const mats = {
    pcb: std(HEX.pcb, 0.88, 0.10),
    chassis: std(HEX.chassis, 0.72, 0.22),
    socket: std(HEX.obsidian, 0.80, 0.18),
    ihs: std(HEX.ihs, 0.36, 0.68),
    goldPin: std(HEX.goldMuted, 0.34, 0.78),
    bayFloor: std(HEX.void, 0.86, 0.12),
    platter: std(HEX.platter, 0.26, 0.86),
    hub: std(HEX.hub, 0.22, 0.90),
    port: std(HEX.smoke, 0.45, 0.55),
    keyIdle: std(HEX.obsidian, 0.64, 0.24),
    keyHover: std(0x212429, 0.52, 0.28),
    keyPressed: std(0x2c3038, 0.48, 0.32),
    pageBlock: std(0x1b1e23, 0.48, 0.35),
    ledIdle: std(HEX.graphite, 0.5, 0.1),
    ledLookup: new THREE.MeshBasicMaterial({ color: HEX.teal }),
    ledHit: new THREE.MeshBasicMaterial({ color: HEX.green }),
    ledFault: new THREE.MeshBasicMaterial({ color: HEX.red }),
    guide: new THREE.MeshBasicMaterial({ color: HEX.graphite, transparent: true, opacity: 0.45 }),
    wireLookup: std(HEX.teal, 0.35, 0.2),
    wireHit: std(HEX.green, 0.35, 0.2),
    wireFault: std(HEX.red, 0.35, 0.2),
    wireEvict: new THREE.LineDashedMaterial({ color: HEX.amber, dashSize: 7, gapSize: 5 })
  };

  for (const m of Object.values(mats)) {
    m.userData.sharedMat = true;
  }
  return mats;
}

export function disposeObjectTree(root) {
  if (!root) return;
  root.traverse((obj) => {
    if (obj.geometry) obj.geometry.dispose();
    const mats = Array.isArray(obj.material) ? obj.material : (obj.material ? [obj.material] : []);
    for (const m of mats) {
      if (m.map) m.map.dispose();
      if (!m.userData?.sharedMat) m.dispose();
    }
  });
}

export function whenFontsReady(cb) {
  if (document.fonts?.ready) {
    document.fonts.ready.then(cb);
  }
}
