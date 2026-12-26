const calm = matchMedia('(prefers-reduced-motion: reduce)').matches;

// Header: the squares of the old site. They breathe, and light up near the pointer.
const canvas = document.querySelector('.top canvas');
if (canvas) {
  const pen = canvas.getContext('2d'), cell = 26;
  let squares = [], width = 0, height = 0, pointer = null, seen = true;
  const chance = seed => { const x = Math.sin(seed * 127.1) * 43758.5453; return x - Math.floor(x); };
  const measure = () => {
    const box = canvas.getBoundingClientRect(), scale = Math.min(devicePixelRatio || 1, 2);
    width = box.width; height = box.height; canvas.width = width * scale; canvas.height = height * scale; pen.setTransform(scale, 0, 0, scale, 0, 0);
    squares = [];
    for (let y = 0, row = 0; y < height; y += cell, row++)
      for (let x = 0, column = 0; x < width; x += cell, column++) {
        const seed = row * 131 + column, amount = Math.max(0, (x / width - .3) / .7) * .7;
        if (chance(seed + 1) < amount) squares.push({ x, y, depth: .18 + chance(seed + 2) * .3, phase: chance(seed + 3) * 6.28, speed: .4 + chance(seed + 4) });
      }
  };
  const draw = time => {
    pen.clearRect(0, 0, width, height);
    for (const s of squares) {
      const wave = calm ? 0 : Math.sin(time / 1000 * s.speed + s.phase) * .1;
      const near = pointer ? Math.max(0, 1 - Math.hypot(s.x + 13 - pointer.x, s.y + 13 - pointer.y) / 150) : 0;
      pen.fillStyle = near > 0 ? `rgba(${120 + 135 * near}, ${20 * near}, 0, ${s.depth + near * .5})` : `rgba(0, 0, 0, ${s.depth + wave})`;
      pen.fillRect(s.x, s.y, cell, cell);
    }
    if (!calm && seen) requestAnimationFrame(draw);
  };
  measure(); draw(0);
  addEventListener('resize', () => { measure(); if (calm) draw(0); });
  canvas.parentElement.addEventListener('pointermove', e => { const box = canvas.getBoundingClientRect(); pointer = { x: e.clientX - box.x, y: e.clientY - box.y }; if (calm) draw(0); });
  canvas.parentElement.addEventListener('pointerleave', () => pointer = null);
  new IntersectionObserver(([entry]) => { const was = seen; seen = entry.isIntersecting; if (seen && !was && !calm) requestAnimationFrame(draw); }).observe(canvas);
}

// The head follows the pointer. It can also be shot.
const head = document.querySelector('.head');
if (head) {
  const cube = head.firstElementChild;
  let hits = 0;
  if (!calm) addEventListener('pointermove', e => {
    const box = head.getBoundingClientRect(), x = (e.clientX - box.x - box.width / 2) / innerWidth, y = (e.clientY - box.y - box.height / 2) / innerHeight;
    cube.style.transform = `rotateX(${-y * 46 - 8}deg) rotateY(${x * 74 + 8}deg)`;
  }, { passive: true });
  head.addEventListener('click', e => {
    if (head.classList.contains('dead')) return;
    const dead = ++hits % 5 === 0, box = head.getBoundingClientRect(), cx = e.clientX || box.x + box.width / 2, cy = e.clientY || box.y + box.height / 2;
    head.classList.remove('hit'); void head.offsetWidth; head.classList.add(dead ? 'dead' : 'hit');
    if (dead) setTimeout(() => head.classList.remove('dead'), 1100);
    if (calm) return;
    for (let i = 0; i < (dead ? 46 : 12); i++) {
      const bit = document.body.appendChild(Object.assign(document.createElement('span'), { className: 'bit' })), turn = Math.random() * 6.28, far = 50 + Math.random() * (dead ? 260 : 110), size = 6 + Math.random() * 14;
      Object.assign(bit.style, { left: cx + 'px', top: cy + 'px', width: size + 'px', height: size + 'px', background: dead && i % 3 === 0 ? '#858b4b' : i % 2 ? '#c40000' : '#8b0000' });
      bit.animate([{ transform: 'none', opacity: 1 }, { transform: `translate(${Math.cos(turn) * far}px, ${Math.sin(turn) * far - 60}px)`, opacity: 1, offset: .45 }, { transform: `translate(${Math.cos(turn) * far * 1.3}px, ${Math.sin(turn) * far + 340}px)`, opacity: 0 }], { duration: 800 + Math.random() * 500, easing: 'cubic-bezier(.2,.6,.6,1)' }).onfinish = () => bit.remove();
    }
  });
}

// Videos without sound play only while they are on the screen.
const loops = document.querySelectorAll('video[data-loop]');
if (loops.length) {
  const watcher = new IntersectionObserver(entries => entries.forEach(({ target, isIntersecting }) => {
    if (isIntersecting && !calm) { if (!target.src) target.src = target.dataset.loop; target.play().catch(() => {}); } else target.pause();
  }), { rootMargin: '120px' });
  loops.forEach(video => { watcher.observe(video); if (calm) { video.controls = true; video.src = video.dataset.loop; } });
}

document.querySelectorAll('.copy').forEach(button => button.addEventListener('click', async () => {
  await navigator.clipboard.writeText(button.nextElementSibling.innerText); const text = button.textContent; button.textContent = button.dataset.done; setTimeout(() => button.textContent = text, 1400);
}));

// Guide: marks the part being read, and finds words in every part.
const toc = document.querySelector('.toc');
if (toc) {
  const links = [...toc.querySelectorAll('nav a')], heads = links.map(link => document.getElementById(decodeURIComponent(link.hash.slice(1)))).filter(Boolean);
  const mark = () => { let at = heads[0]; for (const h of heads) if (h.getBoundingClientRect().top < 120) at = h; links.forEach(link => link.classList.toggle('on', decodeURIComponent(link.hash.slice(1)) === at.id)); };
  addEventListener('scroll', mark, { passive: true }); mark();
  const parts = heads.map(h => { let text = '', node = h.nextElementSibling; while (node && !/^H[123]$/.test(node.tagName)) { text += ' ' + node.textContent; node = node.nextElementSibling; } return { h, title: h.textContent, text: text.replace(/\s+/g, ' ') }; });
  const plain = s => s.normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLowerCase(), box = toc.querySelector('.find'), list = toc.querySelector('.got'), nav = toc.querySelector('nav');
  box.addEventListener('input', () => {
    const word = plain(box.value.trim()); list.textContent = ''; nav.hidden = word.length > 1; if (word.length < 2) return;
    const found = parts.filter(p => plain(p.title + p.text).includes(word));
    if (!found.length) { list.textContent = box.dataset.none; return; }
    for (const p of found) {
      const at = plain(p.text).indexOf(word), link = document.createElement('a'), title = document.createElement('b'), line = document.createElement('small');
      link.href = '#' + p.h.id; title.textContent = p.title; line.textContent = at < 0 ? '' : '…' + p.text.slice(Math.max(0, at - 30), at + 60) + '…'; link.append(title, line); list.append(link);
    }
  });
}
