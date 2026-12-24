export function hitTestFallback2D(layout, canvasEl, clientX, clientY) {
  const rect = canvasEl.getBoundingClientRect();
  if (rect.width <= 0 || rect.height <= 0) return -1;
  const lx = clientX - rect.left;
  const ly = clientY - rect.top;
  const hit = layout.diskButtons.find(b => lx >= b.x && lx <= b.x + b.w && ly >= b.y && ly <= b.y + b.h);
  return hit ? hit.page : -1;
}

export function renderFallback2D(canvasEl, layout, hoveredPage) {
  const ctx = canvasEl.getContext('2d');
  if (!ctx || !layout) return;
  const dpr = Math.min(window.devicePixelRatio || 1, 2);
  ctx.save();
  ctx.scale(dpr, dpr);
  ctx.fillStyle = '#08090a';
  ctx.fillRect(0, 0, layout.width, layout.height);

  for (const [id, r] of Object.entries(layout.nodes)) {
    ctx.fillStyle = '#0f1011';
    ctx.strokeStyle = '#23252a';
    ctx.lineWidth = 1;
    ctx.beginPath();
    ctx.roundRect(r.x, r.y, r.w, r.h, 8);
    ctx.fill();
    ctx.stroke();
    ctx.fillStyle = '#d0d6e0';
    ctx.font = '500 12px Inter, sans-serif';
    ctx.fillText(id.toUpperCase(), r.x + 12, r.y + 22);
  }

  for (const b of layout.diskButtons) {
    ctx.fillStyle = hoveredPage === b.page ? '#23252a' : '#161718';
    ctx.fillRect(b.x, b.y, b.w, b.h);
    ctx.fillStyle = '#ffffff';
    ctx.font = '500 11px monospace';
    ctx.fillText(`P${b.page}`, b.x + 8, b.y + 16);
  }
  ctx.restore();
}
