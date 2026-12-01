#!/usr/bin/env node
/*
 * Viralt: gera as variantes da logomarca a partir de docs/viralt-logo.png (feature 006, T004 / D3).
 *
 * Não redesenha a marca: só limpa o ruído, recorta, recolore a escrita (variante para fundo claro)
 * e redimensiona. Usa o <canvas> do Chrome via puppeteer-core (não há ImageMagick nem sharp).
 *
 * Uso (na raiz do repositório):
 *   NODE_PATH=<pasta com node_modules/puppeteer-core> node docs/design/brand/generate-brand-assets.cjs
 *
 * Variáveis opcionais:
 *   CHROME_PATH   executável do Chrome (padrão: C:/Program Files/Google/Chrome/Application/chrome.exe)
 *   LOGO_SRC      PNG de origem (padrão: docs/viralt-logo.png)
 *   OUT_DIR       pasta de saída (padrão: a pasta deste script)
 *
 * Saídas (OUT_DIR):
 *   viralt-logo.png / @2x          logo completa, fundo escuro (original), 160 / 320 px de largura
 *   viralt-logo-light.png / @2x    escrita "Viral" recolorida para a tinta #1A1030, fundo claro
 *   viralt-mark.png / @2x          só o símbolo "V" com os brilhos, 48 / 96 px de altura
 *   favicon.png                    48×48, símbolo sobre transparente
 *   apple-touch-icon.png           180×180, símbolo sobre #120B1F (background do tema)
 *   logo192.png / logo512.png      ícones do manifest, símbolo na zona segura (maskable) sobre #120B1F
 */
'use strict';

const fs = require('fs');
const path = require('path');
const puppeteer = require('puppeteer-core');

const ROOT = path.resolve(__dirname, '..', '..', '..');
const SRC = process.env.LOGO_SRC || path.join(ROOT, 'docs', 'viralt-logo.png');
const OUT = process.env.OUT_DIR || __dirname;
const CHROME = process.env.CHROME_PATH || 'C:/Program Files/Google/Chrome/Application/chrome.exe';

/** Parâmetros da marca (ver docs/design/tokens.md e brand/README.md). */
const CONFIG = {
  // Fundo do tema (tokens.md: --color-background) e tinta da variante clara (conjunto claro: foreground).
  themeBg: '#120B1F',
  inkLight: '#1A1030',
  // Limpeza: pixels a mais de HALO_RADIUS px de qualquer pixel "sólido" (alfa > SOLID_ALPHA) saem.
  solidAlpha: 200,
  haloRadius: 2,
  // Componentes sólidos menores que isto (px) são sujeira, não parte da marca.
  minComponent: 400,
  // Coluna que separa o símbolo (à esquerda) da escrita (à direita), medida na origem 2170×725:
  // o símbolo ocupa x 226–814 e a escrita x 822–1944. O valor fica no meio do vão.
  splitX: 818,
  // A escrita branca é tudo na área da escrita com saturação baixa (branco e o contorno cinza).
  // O "t" em gradiente é saturado e fica intacto.
  neutralSaturation: 0.18,
  logoWidths: [160, 320],
  markHeights: [48, 96],
};

const jobs = [
  { file: 'viralt-logo.png', kind: 'full', tone: 'dark', width: CONFIG.logoWidths[0] },
  { file: 'viralt-logo@2x.png', kind: 'full', tone: 'dark', width: CONFIG.logoWidths[1] },
  { file: 'viralt-logo-light.png', kind: 'full', tone: 'light', width: CONFIG.logoWidths[0] },
  { file: 'viralt-logo-light@2x.png', kind: 'full', tone: 'light', width: CONFIG.logoWidths[1] },
  { file: 'viralt-mark.png', kind: 'mark', height: CONFIG.markHeights[0] },
  { file: 'viralt-mark@2x.png', kind: 'mark', height: CONFIG.markHeights[1] },
  // Ícones quadrados: `inset` é a fração do lado ocupada pelo símbolo.
  { file: 'favicon.png', kind: 'icon', size: 48, inset: 0.94, bg: null },
  { file: 'apple-touch-icon.png', kind: 'icon', size: 180, inset: 0.7, bg: CONFIG.themeBg },
  { file: 'logo192.png', kind: 'icon', size: 192, inset: 0.6, bg: CONFIG.themeBg },
  { file: 'logo512.png', kind: 'icon', size: 512, inset: 0.6, bg: CONFIG.themeBg },
];

/* Código executado dentro da página (canvas). Recebe a imagem e devolve data URLs. */
async function renderInPage(dataUrl, config, jobList) {
  const img = new Image();
  img.src = dataUrl;
  await img.decode();
  const W = img.naturalWidth;
  const H = img.naturalHeight;

  const base = document.createElement('canvas');
  base.width = W;
  base.height = H;
  const bctx = base.getContext('2d', { willReadFrequently: true });
  bctx.drawImage(img, 0, 0);
  const src = bctx.getImageData(0, 0, W, H);
  const d = src.data;

  // 1. Máscara sólida e remoção de componentes sólidos pequenos (sujeira opaca).
  const solid = new Uint8Array(W * H);
  for (let i = 0; i < W * H; i++) solid[i] = d[i * 4 + 3] > config.solidAlpha ? 1 : 0;
  const label = new Int32Array(W * H);
  const stack = [];
  let next = 0;
  for (let i = 0; i < W * H; i++) {
    if (!solid[i] || label[i]) continue;
    next++;
    const members = [];
    stack.push(i);
    label[i] = next;
    while (stack.length) {
      const p = stack.pop();
      members.push(p);
      const x = p % W;
      const y = (p - x) / W;
      for (const [dx, dy] of [[1, 0], [-1, 0], [0, 1], [0, -1]]) {
        const nx = x + dx;
        const ny = y + dy;
        if (nx < 0 || ny < 0 || nx >= W || ny >= H) continue;
        const q = ny * W + nx;
        if (solid[q] && !label[q]) { label[q] = next; stack.push(q); }
      }
    }
    if (members.length < config.minComponent) for (const p of members) solid[p] = 0;
  }

  // 2. Dilata a máscara sólida pelo raio do halo: o que ficar fora é ruído e perde o alfa.
  const r = config.haloRadius;
  const keepRow = new Uint8Array(W * H);
  for (let y = 0; y < H; y++) {
    for (let x = 0; x < W; x++) {
      let hit = 0;
      for (let dx = -r; dx <= r && !hit; dx++) {
        const nx = x + dx;
        if (nx >= 0 && nx < W && solid[y * W + nx]) hit = 1;
      }
      keepRow[y * W + x] = hit;
    }
  }
  let removed = 0;
  let minX = W, minY = H, maxX = 0, maxY = 0;
  for (let y = 0; y < H; y++) {
    for (let x = 0; x < W; x++) {
      let keep = 0;
      for (let dy = -r; dy <= r && !keep; dy++) {
        const ny = y + dy;
        if (ny >= 0 && ny < H && keepRow[ny * W + x]) keep = 1;
      }
      const k = (y * W + x) * 4;
      if (!keep && d[k + 3] > 0) { d[k + 3] = 0; removed++; }
      if (d[k + 3] > 0) {
        if (x < minX) minX = x;
        if (x > maxX) maxX = x;
        if (y < minY) minY = y;
        if (y > maxY) maxY = y;
      }
    }
  }
  bctx.putImageData(src, 0, 0);

  // 3. Variante clara: a escrita neutra (branco + contorno) vira a tinta, mantendo o alfa.
  const light = document.createElement('canvas');
  light.width = W;
  light.height = H;
  const lctx = light.getContext('2d', { willReadFrequently: true });
  const ld = new ImageData(new Uint8ClampedArray(d), W, H);
  const ink = config.inkLight.match(/[0-9a-f]{2}/gi).map((h) => parseInt(h, 16));
  let recolored = 0;
  for (let y = 0; y < H; y++) {
    for (let x = config.splitX; x < W; x++) {
      const k = (y * W + x) * 4;
      if (ld.data[k + 3] === 0) continue;
      const mx = Math.max(ld.data[k], ld.data[k + 1], ld.data[k + 2]);
      const mn = Math.min(ld.data[k], ld.data[k + 1], ld.data[k + 2]);
      const sat = mx === 0 ? 0 : (mx - mn) / mx;
      if (sat <= config.neutralSaturation) {
        ld.data[k] = ink[0];
        ld.data[k + 1] = ink[1];
        ld.data[k + 2] = ink[2];
        recolored++;
      }
    }
  }
  lctx.putImageData(ld, 0, 0);

  // Caixas de recorte.
  const pad = 2;
  const full = { x: minX - pad, y: minY - pad, w: maxX - minX + 1 + pad * 2, h: maxY - minY + 1 + pad * 2 };
  let mMinX = W, mMinY = H, mMaxX = 0, mMaxY = 0;
  for (let y = 0; y < H; y++) {
    for (let x = 0; x < config.splitX; x++) {
      if (d[(y * W + x) * 4 + 3] > 0) {
        if (x < mMinX) mMinX = x;
        if (x > mMaxX) mMaxX = x;
        if (y < mMinY) mMinY = y;
        if (y > mMaxY) mMaxY = y;
      }
    }
  }
  const mark = { x: mMinX - pad, y: mMinY - pad, w: mMaxX - mMinX + 1 + pad * 2, h: mMaxY - mMinY + 1 + pad * 2 };

  // Redução em etapas de no máximo 2× (evita serrilhado em reduções grandes).
  const scaleTo = (source, box, tw, th) => {
    let cur = document.createElement('canvas');
    cur.width = box.w;
    cur.height = box.h;
    cur.getContext('2d').drawImage(source, box.x, box.y, box.w, box.h, 0, 0, box.w, box.h);
    while (cur.width / 2 > tw) {
      const n = document.createElement('canvas');
      n.width = Math.round(cur.width / 2);
      n.height = Math.round(cur.height / 2);
      const c = n.getContext('2d');
      c.imageSmoothingQuality = 'high';
      c.drawImage(cur, 0, 0, n.width, n.height);
      cur = n;
    }
    const out = document.createElement('canvas');
    out.width = tw;
    out.height = th;
    const c = out.getContext('2d');
    c.imageSmoothingQuality = 'high';
    c.drawImage(cur, 0, 0, tw, th);
    return out;
  };

  const results = [];
  for (const job of jobList) {
    let canvas;
    if (job.kind === 'full') {
      const w = job.width;
      const h = Math.round((full.h / full.w) * w);
      canvas = scaleTo(job.tone === 'light' ? light : base, full, w, h);
    } else if (job.kind === 'mark') {
      const h = job.height;
      const w = Math.round((mark.w / mark.h) * h);
      canvas = scaleTo(base, mark, w, h);
    } else {
      const side = job.size;
      const inner = Math.round(side * job.inset);
      const ratio = mark.w / mark.h;
      const mw = ratio >= 1 ? inner : Math.round(inner * ratio);
      const mh = ratio >= 1 ? Math.round(inner / ratio) : inner;
      const scaled = scaleTo(base, mark, mw, mh);
      canvas = document.createElement('canvas');
      canvas.width = side;
      canvas.height = side;
      const c = canvas.getContext('2d');
      if (job.bg) { c.fillStyle = job.bg; c.fillRect(0, 0, side, side); }
      c.drawImage(scaled, Math.round((side - mw) / 2), Math.round((side - mh) / 2));
    }
    results.push({ file: job.file, width: canvas.width, height: canvas.height, data: canvas.toDataURL('image/png') });
  }
  return { results, stats: { source: [W, H], removed, recolored, full, mark } };
}

(async () => {
  if (!fs.existsSync(SRC)) throw new Error(`Logo de origem não encontrada: ${SRC}`);
  const dataUrl = `data:image/png;base64,${fs.readFileSync(SRC).toString('base64')}`;
  const browser = await puppeteer.launch({ executablePath: CHROME, headless: 'new' });
  try {
    const page = await browser.newPage();
    const { results, stats } = await page.evaluate(renderInPage, dataUrl, CONFIG, jobs);
    fs.mkdirSync(OUT, { recursive: true });
    console.log(`origem ${stats.source.join('×')}; ruído removido: ${stats.removed} px; escrita recolorida: ${stats.recolored} px`);
    console.log(`recorte da logo: ${JSON.stringify(stats.full)}; recorte do símbolo: ${JSON.stringify(stats.mark)}`);
    for (const r of results) {
      const buf = Buffer.from(r.data.split(',')[1], 'base64');
      fs.writeFileSync(path.join(OUT, r.file), buf);
      console.log(`${r.file.padEnd(28)} ${String(r.width).padStart(4)}×${String(r.height).padEnd(4)} ${(buf.length / 1024).toFixed(1)} KB`);
    }
  } finally {
    await browser.close();
  }
})().catch((err) => {
  console.error(err);
  process.exit(1);
});
