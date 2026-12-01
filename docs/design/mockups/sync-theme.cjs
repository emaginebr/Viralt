#!/usr/bin/env node
/*
 * Copia docs/design/theme.css, literalmente, para dentro de cada mockup HTML desta pasta,
 * entre os marcadores THEME:BEGIN e THEME:END do <style type="text/tailwindcss">.
 * Rode depois de qualquer mudança no theme.css:  node docs/design/mockups/sync-theme.cjs
 */
'use strict';
const fs = require('fs');
const path = require('path');

const dir = __dirname;
const theme = fs.readFileSync(path.join(dir, '..', 'theme.css'), 'utf8').trim();
const BEGIN = '/* THEME:BEGIN (cópia literal de docs/design/theme.css; não editar aqui) */';
const END = '/* THEME:END */';
const re = /\/\* THEME:BEGIN[^*]*\*\/[\s\S]*?\/\* THEME:END \*\//;

for (const file of fs.readdirSync(dir).filter((f) => f.endsWith('.html'))) {
  const full = path.join(dir, file);
  const html = fs.readFileSync(full, 'utf8');
  if (!re.test(html)) {
    console.log(`${file}: sem marcadores, ignorado`);
    continue;
  }
  fs.writeFileSync(full, html.replace(re, () => `${BEGIN}\n${theme}\n${END}`));
  console.log(`${file}: tema sincronizado`);
}
