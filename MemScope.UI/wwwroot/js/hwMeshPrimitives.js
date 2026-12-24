import * as THREE from '../vendor/three/three.module.min.js';
import { HEX, createEdgeOutline, createRoundedRectShape } from './hwMaterials.js';
import { createCanvasTexture, drawPcbGrid } from './hwNodeTextures.js';

export function extrudedSlab(w, h, depth, r, mat, edgeColor = HEX.smoke) {
  const shape = createRoundedRectShape(w - 3, h - 3, r);
  const geo = new THREE.ExtrudeGeometry(shape, {
    depth: Math.max(2, depth - 3),
    bevelEnabled: true,
    bevelThickness: 1.5,
    bevelSize: 1.5,
    bevelSegments: 2
  });
  const mesh = new THREE.Mesh(geo, mat);
  mesh.position.z = 1.5;
  const edges = createEdgeOutline(geo, edgeColor, 0.7);
  edges.position.z = 1.5;
  const grp = new THREE.Group();
  grp.add(mesh, edges);
  return { grp, edges };
}

export function addTopCap(parent, w, h, z, maxAniso) {
  const texEntry = createCanvasTexture(w, h, maxAniso);
  const mat = new THREE.MeshBasicMaterial({ map: texEntry.tex, transparent: true, side: THREE.FrontSide });
  const mesh = new THREE.Mesh(new THREE.PlaneGeometry(w, h), mat);
  mesh.position.z = z;
  parent.add(mesh);
  return { texEntry, mesh };
}

export function slotOffset(cols, w, gap) {
  return ((cols - 1) * (w + gap)) / 2;
}

export function buildPcbBase(layout, mats, maxAniso) {
  const grp = new THREE.Group();
  const { grp: slab } = extrudedSlab(layout.width, layout.height, 10, 10, mats.pcb, HEX.graphite);
  slab.position.z = -10;
  grp.add(slab);

  const { texEntry: gridTex } = addTopCap(grp, layout.width, layout.height, 0.25, maxAniso);
  drawPcbGrid(gridTex, layout.width, layout.height);

  const socketGeo = new THREE.BoxGeometry(7, 7, 5);
  for (const p of Object.values(layout.ports)) {
    const s = new THREE.Mesh(socketGeo, mats.port);
    s.position.set(p.x, p.y, p.z - 2);
    grp.add(s);
  }
  return grp;
}
