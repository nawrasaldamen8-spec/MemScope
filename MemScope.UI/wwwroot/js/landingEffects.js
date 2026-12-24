import { createScene } from './hwThreeScene.js';

// ============================================================================
//  HERO 3D POSITION & ANGLE SETTINGS  (Edit these values freely!)
// ============================================================================
export const HERO_SHOWCASE_CONFIG = {
  // Camera angle in degrees
  elevationDeg: 18,      // Vertical tilt (lower = more cinematic, higher = top-down)
  azimuthDeg: -48,       // Horizontal angle (negative = from left/CPU, positive = from right/RAM)

  // Distance / zoom (smaller number = closer camera)
  distanceScale: 0.68,

  // Where the camera looks (shift the 3D board left/right/up/down on screen)
  lookXRatio: -0.08,     // Fraction of board width (- moves board right, + moves board left)
  lookY: 18,             // Front/back offset
  lookZ: 18,             // Vertical height offset

  // Playback speed & step cycle time
  speedMultiplier: 0.2,  // Animation speed (0.1 = very slow, 1.0 = normal)
  cycleIntervalMs: 14500 // Time between switching demo steps (in milliseconds)
};

function createShowcaseSteps() {
  const basePt = [
    { pageNumber: 0, frameNumber: 0, isValid: true, isHit: false },
    { pageNumber: 1, frameNumber: 1, isValid: true, isHit: false },
    { pageNumber: 2, frameNumber: 2, isValid: true, isHit: false },
    { pageNumber: 3, frameNumber: null, isValid: false, isHit: false },
    { pageNumber: 4, frameNumber: null, isValid: false, isHit: false },
    { pageNumber: 5, frameNumber: null, isValid: false, isHit: false }
  ];

  const clonePt = (overridePage, overrideFrame, isHit) =>
    basePt.map((p) =>
      p.pageNumber === overridePage
        ? { pageNumber: overridePage, frameNumber: overrideFrame, isValid: true, isHit }
        : { ...p }
    );

  return [
    {
      stepIndex: 0,
      virtualAddress: 0x0100,
      pageNumber: 1,
      offset: 0,
      frameNumber: 1,
      evictedPageNumber: null,
      outcome: 'TlbHit',
      tlbSize: 2,
      frameCount: 3,
      algorithm: 'LRU',
      speedMultiplier: HERO_SHOWCASE_CONFIG.speedMultiplier,
      followCamera: false,
      isPaused: false,
      segmentDurationMs: 650,
      tlbEntries: [
        { pageNumber: 0, frameNumber: 0, isHit: false },
        { pageNumber: 1, frameNumber: 1, isHit: true }
      ],
      pageTableEntries: clonePt(1, 1, true),
      ramFrames: [
        { frameNumber: 0, pageNumber: 0, isActive: false },
        { frameNumber: 1, pageNumber: 1, isActive: true },
        { frameNumber: 2, pageNumber: 2, isActive: false }
      ]
    },
    {
      stepIndex: 1,
      virtualAddress: 0x0200,
      pageNumber: 2,
      offset: 0,
      frameNumber: 2,
      evictedPageNumber: null,
      outcome: 'PageHit',
      tlbSize: 2,
      frameCount: 3,
      algorithm: 'LRU',
      speedMultiplier: HERO_SHOWCASE_CONFIG.speedMultiplier,
      followCamera: false,
      isPaused: false,
      segmentDurationMs: 650,
      tlbEntries: [
        { pageNumber: 1, frameNumber: 1, isHit: false },
        { pageNumber: 2, frameNumber: 2, isHit: true }
      ],
      pageTableEntries: clonePt(2, 2, true),
      ramFrames: [
        { frameNumber: 0, pageNumber: 0, isActive: false },
        { frameNumber: 1, pageNumber: 1, isActive: false },
        { frameNumber: 2, pageNumber: 2, isActive: true }
      ]
    },
    {
      stepIndex: 2,
      virtualAddress: 0x0300,
      pageNumber: 3,
      offset: 0,
      frameNumber: 0,
      evictedPageNumber: 0,
      outcome: 'PageFault',
      tlbSize: 2,
      frameCount: 3,
      algorithm: 'LRU',
      speedMultiplier: HERO_SHOWCASE_CONFIG.speedMultiplier,
      followCamera: false,
      isPaused: false,
      segmentDurationMs: 760,
      tlbEntries: [
        { pageNumber: 2, frameNumber: 2, isHit: false },
        { pageNumber: 3, frameNumber: 0, isHit: false }
      ],
      pageTableEntries: [
        { pageNumber: 0, frameNumber: null, isValid: false, isHit: false },
        { pageNumber: 1, frameNumber: 1, isValid: true, isHit: false },
        { pageNumber: 2, frameNumber: 2, isValid: true, isHit: false },
        { pageNumber: 3, frameNumber: 0, isValid: true, isHit: true },
        { pageNumber: 4, frameNumber: null, isValid: false, isHit: false },
        { pageNumber: 5, frameNumber: null, isValid: false, isHit: false }
      ],
      ramFrames: [
        { frameNumber: 0, pageNumber: 3, isActive: true },
        { frameNumber: 1, pageNumber: 1, isActive: false },
        { frameNumber: 2, pageNumber: 2, isActive: false }
      ]
    }
  ];
}

function initGhostFibers(canvas, hostEl) {
  if (!canvas || !hostEl) return () => {};
  const ctx = canvas.getContext('2d');
  if (!ctx) return () => {};

  const motionQuery = window.matchMedia('(prefers-reduced-motion: reduce)');
  let reduced = motionQuery.matches;
  let visible = true;
  let docVisible = !document.hidden;
  let rafId = 0;
  let width = 0;
  let height = 0;
  let time = 0;
  let lastNow = performance.now();

  const fibers = Array.from({ length: 16 }, (_, i) => {
    const ratio = i / 15;
    const isTeal = i % 5 === 1 || i % 7 === 3;
    const isMist = i % 4 === 0;
    return {
      baseY: 0.14 + ratio * 0.72,
      amp: 22 + (i % 5) * 11,
      freq: 0.0022 + (i % 4) * 0.00055,
      phase: i * 0.65,
      speed: 0.22 + (i % 6) * 0.055,
      width: isTeal ? 1.4 : isMist ? 1.1 : 0.9,
      color: isTeal
        ? `rgba(2, 184, 204, ${(0.18 + (i % 3) * 0.07).toFixed(2)})`
        : isMist
          ? `rgba(208, 214, 224, ${(0.11 + (i % 3) * 0.04).toFixed(2)})`
          : `rgba(56, 59, 63, ${(0.45 + (i % 3) * 0.12).toFixed(2)})`
    };
  });

  function resize() {
    const rect = hostEl.getBoundingClientRect();
    const dpr = Math.min(window.devicePixelRatio || 1, 2);
    width = Math.max(1, Math.round(rect.width));
    height = Math.max(1, Math.round(rect.height));
    canvas.width = Math.round(width * dpr);
    canvas.height = Math.round(height * dpr);
    canvas.style.width = `${width}px`;
    canvas.style.height = `${height}px`;
    ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
  }

  function draw() {
    ctx.clearRect(0, 0, width, height);

    // Subtle atmospheric radial lift centered toward the 3D workbench.
    const glow = ctx.createRadialGradient(width * 0.68, height * 0.46, 20, width * 0.68, height * 0.46, width * 0.52);
    glow.addColorStop(0, 'rgba(2, 184, 204, 0.10)');
    glow.addColorStop(0.55, 'rgba(22, 23, 24, 0.04)');
    glow.addColorStop(1, 'rgba(8, 9, 10, 0)');
    ctx.fillStyle = glow;
    ctx.fillRect(0, 0, width, height);

    ctx.lineCap = 'round';
    const step = 20;

    for (const f of fibers) {
      ctx.beginPath();
      ctx.strokeStyle = f.color;
      ctx.lineWidth = f.width;
      const yCenter = f.baseY * height;

      for (let x = -step; x <= width + step; x += step) {
        const fold = Math.sin(x * f.freq + time * f.speed + f.phase);
        const drift = Math.cos(x * f.freq * 0.52 - time * (f.speed * 0.62) + f.phase * 1.3);
        const y = yCenter + fold * f.amp + drift * (f.amp * 0.45);
        if (x === -step) ctx.moveTo(x, y);
        else ctx.lineTo(x, y);
      }

      ctx.stroke();
    }

    // Soft vignette to melt edges smoothly into #08090a.
    const edge = ctx.createLinearGradient(0, height * 0.72, 0, height);
    edge.addColorStop(0, 'rgba(8, 9, 10, 0)');
    edge.addColorStop(1, 'rgba(8, 9, 10, 0.92)');
    ctx.fillStyle = edge;
    ctx.fillRect(0, height * 0.72, width, height * 0.28);
  }

  function frame(now) {
    if (!visible || !docVisible || reduced) {
      rafId = 0;
      return;
    }
    const dt = Math.min(0.05, Math.max(0, (now - lastNow) / 1000));
    lastNow = now;
    time += dt;
    draw();
    rafId = requestAnimationFrame(frame);
  }

  function syncLoop() {
    if (reduced || !visible || !docVisible) {
      if (rafId) {
        cancelAnimationFrame(rafId);
        rafId = 0;
      }
      draw();
      return;
    }
    if (!rafId) {
      lastNow = performance.now();
      rafId = requestAnimationFrame(frame);
    }
  }

  const ro = new ResizeObserver(() => {
    resize();
    draw();
  });
  ro.observe(hostEl);

  const io = new IntersectionObserver(
    (entries) => {
      visible = entries.some((e) => e.isIntersecting);
      syncLoop();
    },
    { threshold: 0.02 }
  );
  io.observe(hostEl);

  const onVis = () => {
    docVisible = !document.hidden;
    syncLoop();
  };
  const onMotion = (e) => {
    reduced = e.matches;
    syncLoop();
  };

  document.addEventListener('visibilitychange', onVis);
  motionQuery.addEventListener('change', onMotion);

  resize();
  draw();
  syncLoop();

  return () => {
    if (rafId) cancelAnimationFrame(rafId);
    ro.disconnect();
    io.disconnect();
    document.removeEventListener('visibilitychange', onVis);
    motionQuery.removeEventListener('change', onMotion);
  };
}

function initSpecularButtons(rootEl) {
  const buttons = Array.from(rootEl.querySelectorAll('.ms-specular'));
  const cleanups = [];

  for (const btn of buttons) {
    const onMove = (e) => {
      const r = btn.getBoundingClientRect();
      btn.style.setProperty('--mx', `${e.clientX - r.left}px`);
      btn.style.setProperty('--my', `${e.clientY - r.top}px`);
    };
    btn.addEventListener('pointermove', onMove, { passive: true });
    cleanups.push(() => btn.removeEventListener('pointermove', onMove));
  }

  return () => {
    for (const fn of cleanups) fn();
  };
}

function initScrollReveals(rootEl) {
  const targets = Array.from(rootEl.querySelectorAll('[data-reveal]'));
  if (targets.length === 0) return () => {};

  const reduced = window.matchMedia('(prefers-reduced-motion: reduce)').matches;
  if (reduced || !('IntersectionObserver' in window)) {
    for (const el of targets) el.classList.add('is-revealed');
    return () => {};
  }

  const io = new IntersectionObserver(
    (entries) => {
      for (const entry of entries) {
        if (entry.isIntersecting) {
          entry.target.classList.add('is-revealed');
          io.unobserve(entry.target);
        }
      }
    },
    { threshold: 0.12, rootMargin: '0px 0px -24px 0px' }
  );

  for (const el of targets) io.observe(el);
  return () => io.disconnect();
}

function initPillNavScrollSpy() {
  const nav = document.querySelector('[data-pill-nav]');
  if (!nav) return () => {};

  const indicator = nav.querySelector('.ms-pill-indicator');
  const buttons = Array.from(nav.querySelectorAll('[data-scroll-target]'));
  if (buttons.length === 0) return () => {};

  const sections = buttons
    .map((btn) => document.getElementById(btn.dataset.scrollTarget))
    .filter(Boolean);

  let activeId = sections[0]?.id || 'hero';

  function moveIndicator(id) {
    const activeBtn = buttons.find((b) => b.dataset.scrollTarget === id);
    if (!activeBtn || !indicator) return;
    activeId = id;
    for (const b of buttons) {
      const isAct = b === activeBtn;
      b.classList.toggle('is-active', isAct);
      b.setAttribute('aria-current', isAct ? 'true' : 'false');
    }
    indicator.style.width = `${activeBtn.offsetWidth}px`;
    indicator.style.transform = `translateX(${activeBtn.offsetLeft}px)`;
    indicator.style.opacity = '1';
  }

  const cleanups = [];
  for (const btn of buttons) {
    const onClick = (e) => {
      const targetId = btn.dataset.scrollTarget;
      const el = document.getElementById(targetId);
      if (!el) return;
      e.preventDefault();
      moveIndicator(targetId);
      el.scrollIntoView({ behavior: 'smooth', block: 'start' });
    };
    btn.addEventListener('click', onClick);
    cleanups.push(() => btn.removeEventListener('click', onClick));
  }

  const io = new IntersectionObserver(
    (entries) => {
      const visible = entries
        .filter((e) => e.isIntersecting)
        .sort((a, b) => b.intersectionRatio - a.intersectionRatio);
      if (visible.length > 0) {
        moveIndicator(visible[0].target.id);
      }
    },
    { threshold: [0.15, 0.35, 0.6], rootMargin: '-15% 0px -45% 0px' }
  );

  for (const sec of sections) io.observe(sec);

  const onResize = () => moveIndicator(activeId);
  window.addEventListener('resize', onResize, { passive: true });
  const initRafId = requestAnimationFrame(() => moveIndicator(activeId));

  return () => {
    cancelAnimationFrame(initRafId);
    io.disconnect();
    window.removeEventListener('resize', onResize);
    for (const fn of cleanups) fn();
  };
}

export function initLanding(rootEl, fiberCanvasEl, heroEl, threeCanvasEl, threeStageEl) {
  if (!rootEl) return null;

  const stopFibers = initGhostFibers(fiberCanvasEl, heroEl);
  const stopSpecular = initSpecularButtons(rootEl);
  const stopReveals = initScrollReveals(rootEl);
  const stopPillNav = initPillNavScrollSpy();

  const steps = createShowcaseSteps();
  let stepIdx = 0;
  let cycleTimer = 0;
  let sceneHandle = null;
  let heroVisible = true;
  const reduced = window.matchMedia('(prefers-reduced-motion: reduce)').matches;

  if (threeCanvasEl && threeStageEl) {
    sceneHandle = createScene(threeCanvasEl, threeStageEl, null, steps[0], {
      showcaseMode: true,
      showcaseCamera: HERO_SHOWCASE_CONFIG
    });

    if (!reduced) {
      cycleTimer = window.setInterval(() => {
        if (!heroVisible || document.hidden || !sceneHandle) return;
        stepIdx = (stepIdx + 1) % steps.length;
        sceneHandle.updateStep(steps[stepIdx]);
      }, HERO_SHOWCASE_CONFIG.cycleIntervalMs);
    }
  }

  let heroIo = null;
  if (heroEl && 'IntersectionObserver' in window) {
    heroIo = new IntersectionObserver(
      (entries) => {
        heroVisible = entries.some((e) => e.isIntersecting);
      },
      { threshold: 0.02 }
    );
    heroIo.observe(heroEl);
  }

  return {
    dispose() {
      if (cycleTimer) clearInterval(cycleTimer);
      heroIo?.disconnect();
      sceneHandle?.dispose();
      stopFibers();
      stopSpecular();
      stopReveals();
      stopPillNav();
    }
  };
}
