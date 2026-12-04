(() => {
  'use strict';
  const canvas = document.querySelector('#game');
  const ctx = canvas.getContext('2d', { alpha: false });
  const frame = document.querySelector('.game-frame');
  const overlay = document.querySelector('#overlay');
  const title = document.querySelector('#overlayTitle');
  const copy = document.querySelector('#overlayText');
  const startButton = document.querySelector('#startButton');
  const scoreEl = document.querySelector('#score');
  const bestEl = document.querySelector('#bestScore');

  let W = 360, H = 640, scale = 1, last = 0, state = 'ready', score = 0;
  let bird, pipes, spawnTimer, groundOffset, previousGap, best = Number(localStorage.getItem('flappy-feather-best') || 0);
  const cfg = { gravity: 1500, flap: -470, speed: 155, pipeWidth: 64, gap: 166, spawnEvery: 1.32, ground: 88 };
  bestEl.textContent = best;

  function resize() {
    const box = frame.getBoundingClientRect();
    const ratio = Math.min(window.devicePixelRatio || 1, 2);
    W = Math.max(280, box.width); H = Math.max(360, box.height);
    canvas.width = Math.round(W * ratio); canvas.height = Math.round(H * ratio);
    ctx.setTransform(ratio, 0, 0, ratio, 0, 0); scale = Math.min(W / 360, H / 560, 1.25);
  }
  function reset() {
    bird = { x: W * .28, y: H * .45, r: 15 * scale, vy: 0, tilt: 0 };
    pipes = []; previousGap = null; spawnTimer = 0; groundOffset = 0; score = 0; scoreEl.value = score; scoreEl.textContent = score;
  }
  function start() {
    reset(); state = 'playing'; overlay.classList.add('hidden'); flap();
  }
  function flap() { if (state === 'ready' || state === 'over') return start(); if (state === 'playing') bird.vy = cfg.flap * scale; }
  function end() {
    if (state !== 'playing') return;
    state = 'over';
    if (score > best) { best = score; localStorage.setItem('flappy-feather-best', best); bestEl.textContent = best; }
    title.textContent = score ? `Score: ${score}` : 'Probeer opnieuw';
    copy.textContent = score >= best && score > 0 ? 'Nieuw persoonlijk record! Klaar voor nog een vlucht?' : 'Een tik, klik of spatie en je bent weer onderweg.';
    startButton.textContent = 'Opnieuw spelen'; overlay.classList.remove('hidden');
  }
  function addPipe() {
    const min = 65 * scale, max = H - cfg.ground * scale - cfg.gap * scale - min;
    let gapY;
    if (previousGap === null) {
      gapY = min + Math.random() * (max - min);
    } else {
      // Vary visibly, while keeping consecutive openings reachable.
      const step = (50 + Math.random() * 65) * scale;
      const direction = Math.random() < .5 ? -1 : 1;
      gapY = previousGap + direction * step;
      if (gapY < min || gapY > max) gapY = previousGap - direction * step;
      gapY = Math.max(min, Math.min(max, gapY));
    }
    previousGap = gapY;
    pipes.push({ x: W + 38, gapY, passed: false });
  }
  function update(dt) {
    if (state === 'ready') { bird.y = H * .45 + Math.sin(performance.now() / 280) * 7; bird.tilt = Math.sin(performance.now() / 280) * .08; return; }
    if (state !== 'playing') return;
    const s = scale; spawnTimer += dt; groundOffset = (groundOffset + cfg.speed * s * dt) % (24 * s);
    if (spawnTimer >= cfg.spawnEvery) { spawnTimer = 0; addPipe(); }
    bird.vy += cfg.gravity * s * dt; bird.y += bird.vy * dt; bird.tilt = Math.max(-.45, Math.min(1.1, bird.vy / (700 * s)));
    for (let i = pipes.length - 1; i >= 0; i--) {
      const p = pipes[i]; p.x -= cfg.speed * s * dt;
      if (!p.passed && p.x + cfg.pipeWidth * s < bird.x) { p.passed = true; score++; scoreEl.value = score; scoreEl.textContent = score; }
      if (p.x + cfg.pipeWidth * s < -10) pipes.splice(i, 1);
      const insideX = bird.x + bird.r > p.x && bird.x - bird.r < p.x + cfg.pipeWidth * s;
      const insideGap = bird.y - bird.r > p.gapY && bird.y + bird.r < p.gapY + cfg.gap * s;
      if (insideX && !insideGap) end();
    }
    if (bird.y - bird.r < 0 || bird.y + bird.r > H - cfg.ground * s) end();
  }
  function roundedRect(x, y, w, h, r) { ctx.beginPath(); ctx.roundRect(x, y, w, h, r); }
  function drawPipe(x, y, h, flip) {
    const w = cfg.pipeWidth * scale, cap = 12 * scale, dir = flip ? -1 : 1;
    ctx.fillStyle = '#36b85a'; roundedRect(x, y, w, h, 7 * scale); ctx.fill();
    ctx.fillStyle = '#1e8844'; ctx.fillRect(x + w - 9 * scale, y, 9 * scale, h);
    ctx.fillStyle = '#66dc70'; ctx.fillRect(x + 7 * scale, y + 3 * scale, 8 * scale, Math.max(0, h - 6 * scale));
    const capY = flip ? y + h - cap : y;
    ctx.fillStyle = '#45c45d'; roundedRect(x - 5 * scale, capY, w + 10 * scale, cap, 4 * scale); ctx.fill();
    ctx.strokeStyle = 'rgba(11,87,42,.65)'; ctx.lineWidth = 2 * scale; ctx.stroke();
  }
  function drawBird() {
    ctx.save(); ctx.translate(bird.x, bird.y); ctx.rotate(bird.tilt);
    ctx.fillStyle = '#ffdf4e'; ctx.beginPath(); ctx.ellipse(0, 0, bird.r * 1.1, bird.r * .86, 0, 0, Math.PI * 2); ctx.fill();
    ctx.fillStyle = '#f5ab32'; ctx.beginPath(); ctx.ellipse(-bird.r * .5, bird.r * .38, bird.r * .63, bird.r * .34, -.35, 0, Math.PI * 2); ctx.fill();
    ctx.fillStyle = '#fff'; ctx.beginPath(); ctx.arc(bird.r * .42, -bird.r * .3, bird.r * .42, 0, Math.PI * 2); ctx.fill();
    ctx.fillStyle = '#172e50'; ctx.beginPath(); ctx.arc(bird.r * .53, -bird.r * .29, bird.r * .15, 0, Math.PI * 2); ctx.fill();
    ctx.fillStyle = '#f08332'; ctx.beginPath(); ctx.moveTo(bird.r * .82, bird.r * .12); ctx.lineTo(bird.r * 1.46, bird.r * .32); ctx.lineTo(bird.r * .82, bird.r * .53); ctx.closePath(); ctx.fill();
    ctx.restore();
  }
  function draw() {
    const sky = ctx.createLinearGradient(0, 0, 0, H); sky.addColorStop(0, '#73ccf0'); sky.addColorStop(1, '#d4f1ec'); ctx.fillStyle = sky; ctx.fillRect(0, 0, W, H);
    ctx.fillStyle = 'rgba(255,255,255,.56)'; [[W*.14,H*.18,30],[W*.76,H*.29,23],[W*.5,H*.1,18]].forEach(([x,y,r])=>{ctx.beginPath();ctx.arc(x,y,r*scale,0,Math.PI*2);ctx.arc(x+r*scale,y+3*scale,r*.7*scale,0,Math.PI*2);ctx.fill();});
    for (const p of pipes) { drawPipe(p.x, 0, p.gapY, true); drawPipe(p.x, p.gapY + cfg.gap * scale, H - cfg.ground * scale - (p.gapY + cfg.gap * scale), false); }
    const gy = H - cfg.ground * scale; ctx.fillStyle = '#e8cd65'; ctx.fillRect(0, gy, W, H - gy); ctx.fillStyle = '#61c55b'; ctx.fillRect(0, gy, W, 12 * scale);
    ctx.fillStyle = '#469e48'; for (let x = -groundOffset; x < W; x += 24 * scale) ctx.fillRect(x, gy + 12 * scale, 12 * scale, 7 * scale);
    drawBird();
  }
  function tick(now) { const dt = Math.min(.035, (now - last) / 1000 || 0); last = now; update(dt); draw(); requestAnimationFrame(tick); }
  function input(event) { if (event?.type === 'keydown' && ![' ', 'ArrowUp'].includes(event.key)) return; if (event?.type === 'keydown') event.preventDefault(); flap(); }
  startButton.addEventListener('click', (e) => { e.stopPropagation(); start(); });
  frame.addEventListener('pointerdown', (e) => { if (e.target !== startButton) input(); });
  window.addEventListener('keydown', input, { passive: false });
  new ResizeObserver(resize).observe(frame); resize(); reset(); requestAnimationFrame(tick);
})();
