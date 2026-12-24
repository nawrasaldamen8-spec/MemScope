import * as THREE from '../vendor/three/three.module.min.js';
import { COLORS } from './hwMaterials.js';

const FONT_SANS = "'Inter Variable', 'Inter', system-ui, -apple-system, sans-serif";
const FONT_MONO = "'JetBrains Mono', ui-monospace, SFMono-Regular, Menlo, Consolas, monospace";

function getTexScale() {
  return Math.max(2, Math.min(3, Math.ceil((window.devicePixelRatio || 1) * 1.5)));
}

export function createCanvasTexture(w, h, maxAniso = 4) {
  const canvas = document.createElement('canvas');
  const scale = getTexScale();
  canvas.width = Math.max(1, Math.round(w * scale));
  canvas.height = Math.max(1, Math.round(h * scale));

  const tex = new THREE.CanvasTexture(canvas);
  tex.colorSpace = THREE.SRGBColorSpace;
  tex.flipY = true;
  tex.anisotropy = maxAniso;
  tex.generateMipmaps = true;
  tex.minFilter = THREE.LinearMipmapLinearFilter;
  tex.magFilter = THREE.LinearFilter;
  return { canvas, tex, w, h };
}

function beginDraw(entry, w = entry.w, h = entry.h) {
  const scale = getTexScale();
  entry.w = w;
  entry.h = h;
  const pxW = Math.max(1, Math.round(w * scale));
  const pxH = Math.max(1, Math.round(h * scale));
  if (entry.canvas.width !== pxW || entry.canvas.height !== pxH) {
    entry.canvas.width = pxW;
    entry.canvas.height = pxH;
  }
  const ctx = entry.canvas.getContext('2d');
  ctx.save();
  ctx.scale(scale, scale);
  ctx.clearRect(0, 0, w, h);
  return ctx;
}

function endDraw(ctx, entry) {
  ctx.restore();
  entry.tex.needsUpdate = true;
}

export function drawPcbGrid(entry, w, h) {
  const ctx = beginDraw(entry, w, h);
  ctx.fillStyle = COLORS.pcb;
  ctx.fillRect(0, 0, w, h);

  ctx.strokeStyle = 'rgba(255, 255, 255, 0.025)';
  ctx.lineWidth = 1;
  const step = 24;
  ctx.beginPath();
  for (let x = step; x < w; x += step) {
    ctx.moveTo(x + 0.5, 0);
    ctx.lineTo(x + 0.5, h);
  }
  for (let y = step; y < h; y += step) {
    ctx.moveTo(0, y + 0.5);
    ctx.lineTo(w, y + 0.5);
  }
  ctx.stroke();
  endDraw(ctx, entry);
}

export function drawNameplate(entry, title, badgeText, tone = 'neutral') {
  const { w, h } = entry;
  const ctx = beginDraw(entry);
  ctx.fillStyle = COLORS.carbon;
  ctx.beginPath();
  ctx.roundRect(0.5, 0.5, w - 1, h - 1, 5);
  ctx.fill();
  ctx.strokeStyle = COLORS.graphite;
  ctx.lineWidth = 1;
  ctx.stroke();

  ctx.font = `500 12px ${FONT_SANS}`;
  ctx.fillStyle = COLORS.paper;
  ctx.textBaseline = 'middle';
  ctx.fillText(title, 8, h / 2 + 0.5);

  if (badgeText) {
    ctx.font = `500 10.5px ${FONT_MONO}`;
    const fg = tone === 'hit' ? COLORS.green
      : tone === 'lookup' ? COLORS.teal
      : tone === 'fault' ? COLORS.red
      : tone === 'amber' ? COLORS.amber
      : COLORS.fog;
    ctx.fillStyle = fg;
    const tw = ctx.measureText(badgeText).width;
    ctx.fillText(badgeText, w - 8 - tw, h / 2 + 0.5);
  }
  endDraw(ctx, entry);
}

export function drawCpuScreen(entry, vaText, metaText) {
  const { w, h } = entry;
  const ctx = beginDraw(entry);
  ctx.fillStyle = COLORS.void;
  ctx.beginPath();
  ctx.roundRect(0.5, 0.5, w - 1, h - 1, 6);
  ctx.fill();
  ctx.strokeStyle = COLORS.graphite;
  ctx.lineWidth = 1;
  ctx.stroke();

  ctx.font = `500 18px ${FONT_MONO}`;
  ctx.fillStyle = COLORS.paper;
  ctx.textAlign = 'center';
  ctx.textBaseline = 'middle';
  ctx.fillText(vaText, w / 2, h * 0.42);

  ctx.font = `400 11px ${FONT_MONO}`;
  ctx.fillStyle = COLORS.fog;
  ctx.fillText(metaText, w / 2, h * 0.74);
  endDraw(ctx, entry);
}

export function drawSlotCap(entry, label, tone = 'neutral', fill = COLORS.obsidian) {
  const { w, h } = entry;
  const ctx = beginDraw(entry);
  ctx.fillStyle = fill;
  ctx.beginPath();
  ctx.roundRect(0.5, 0.5, w - 1, h - 1, 4);
  ctx.fill();

  ctx.strokeStyle = tone === 'hit' ? COLORS.green
    : tone === 'lookup' ? COLORS.teal
    : tone === 'fault' ? COLORS.red
    : tone === 'amber' ? COLORS.amber
    : tone === 'active' ? COLORS.mist
    : tone === 'hover' ? COLORS.smoke
    : COLORS.graphite;
  ctx.lineWidth = tone === 'neutral' ? 1 : 1.5;
  ctx.stroke();

  ctx.font = `500 11px ${FONT_MONO}`;
  ctx.fillStyle = tone === 'fault' ? COLORS.red
    : tone === 'hit' ? COLORS.paper
    : tone === 'muted' ? COLORS.ash
    : COLORS.mist;
  ctx.textAlign = 'center';
  ctx.textBaseline = 'middle';
  ctx.fillText(label, w / 2, h / 2 + 0.5);
  endDraw(ctx, entry);
}

export function drawSpritePill(entry, text, accentHex) {
  const { w, h } = entry;
  const ctx = beginDraw(entry);
  ctx.font = `500 11.5px ${FONT_MONO}`;
  const tw = ctx.measureText(text).width;
  const pillW = Math.min(w - 4, tw + 18);
  const pillH = h - 4;
  const px = (w - pillW) / 2;
  const py = 2;

  ctx.fillStyle = 'rgba(15, 16, 17, 0.94)';
  ctx.beginPath();
  ctx.roundRect(px, py, pillW, pillH, 6);
  ctx.fill();

  ctx.strokeStyle = accentHex;
  ctx.lineWidth = 1.5;
  ctx.stroke();

  ctx.fillStyle = COLORS.paper;
  ctx.textAlign = 'center';
  ctx.textBaseline = 'middle';
  ctx.fillText(text, w / 2, h / 2 + 0.5);
  endDraw(ctx, entry);
}
