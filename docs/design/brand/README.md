# Logomarca Viralt: variantes e regras de uso

> Feature `006-logo-brand-redesign`, T004 (contrato D3). A origem é
> [`docs/viralt-logo.png`](../../viralt-logo.png) (2170×725, fundo transparente), que **não é
> alterada nem redesenhada**. Tudo nesta pasta é gerado por
> [`generate-brand-assets.cjs`](./generate-brand-assets.cjs).

## 1. Arquivos

| Arquivo | Tamanho | Peso | Uso | Destino no frontend |
|---|---|---|---|---|
| `viralt-logo.png` / `viralt-logo@2x.png` | 160×48 / 320×95 | 12,3 / 36,8 KB | Logo completa no tema escuro (escrita branca original): sidebar, header, home, autenticação, rodapé | `public/assets/brand/` |
| `viralt-logo-light.png` / `viralt-logo-light@2x.png` | 160×48 / 320×95 | 10,3 / 28,0 KB | Logo completa em fundo **claro** de exceção: "feito com" numa campanha com fundo claro do organizador, impressão | `public/assets/brand/` |
| `viralt-mark.png` / `viralt-mark@2x.png` | 56×48 / 111×96 | 4,5 / 13,2 KB | Só o símbolo "V" com os brilhos: sidebar recolhida, celular estreito, avatar de marca | `public/assets/brand/` |
| `favicon.png` | 48×48 | 3,5 KB | Aba do navegador (símbolo sobre transparente) | `public/assets/img/favicon.png` |
| `apple-touch-icon.png` | 180×180 | 15,9 KB | Atalho no iOS (símbolo sobre `#120B1F`) | `public/assets/img/apple-touch-icon.png` |
| `logo192.png` / `logo512.png` | 192 / 512 px | 14,2 / 74,5 KB | Ícones do `manifest.json` (símbolo em 60% do lado, dentro da zona segura *maskable*, sobre `#120B1F`) | `public/logo192.png`, `public/logo512.png` |

Metas do contrato: todos os `@2x` abaixo de 60 KB e o favicon abaixo de 10 KB. Atendidas.

O símbolo funciona sobre fundo claro e escuro (tem contorno próprio e o miolo violeta escuro). Só a
**escrita** "Viral" muda entre as variantes: branca no escuro, tinta `#1A1030` no claro. O "t" em
gradiente é igual nas duas.

`manifest.json` sugerido: `"short_name": "Viralt"`, `"name": "Viralt"`, `"theme_color": "#120B1F"`,
`"background_color": "#120B1F"`, ícones 192 e 512 com `"purpose": "any maskable"`. No `index.html`,
`<meta name="theme-color" content="#120B1F">`. O `favicon.ico` do CRA sai do manifest.

## 2. O que o script faz

1. Carrega o PNG por data URL num `<canvas>` do Chrome (puppeteer-core).
2. **Limpa o halo**: o PNG original tem cerca de 75 mil pixels semitransparentes espalhados em volta
   das formas (ruído branco serrilhado). O script marca como "sólido" todo pixel com alfa > 200,
   descarta componentes sólidos com menos de 400 px e zera o alfa de qualquer pixel a mais de 2 px
   de um pixel sólido. A borda antisserrilhada real (até 2 px) é mantida.
3. Recorta pela caixa útil (2 px de folga) e separa o símbolo da escrita pela coluna 818 da origem.
4. **Variante clara**: na área da escrita, todo pixel de saturação ≤ 0,18 (o branco e o contorno
   cinza) vira a tinta `#1A1030`, mantendo o alfa. O "t" é saturado e não muda.
5. Reduz em etapas de no máximo 2× (sem serrilhado) e grava os PNGs.

Para regenerar (na raiz do repositório):

```bash
NODE_PATH=<pasta>/node_modules node docs/design/brand/generate-brand-assets.cjs
# CHROME_PATH, LOGO_SRC e OUT_DIR são opcionais
```

Requer `puppeteer-core` (resolvido pelo `NODE_PATH`) e o Chrome instalado. Se a logo de origem
mudar, revise `CONFIG.splitX` no script (coluna entre o símbolo e a escrita).

## 3. Regras de uso

### 3.1 Área de respiro

Em volta da logo, deixe livre **0,5× a altura do "V"** (só a letra, sem os brilhos). A letra "V"
ocupa cerca de 71% da altura total da logo, então o respiro é ≈ **0,35× a altura exibida**:

| Altura exibida da logo | Respiro mínimo |
|---|---|
| 32 px (sidebar, header) | 12 px (`p-3`) |
| 40 px (autenticação) | 14 px (`p-3.5`) |
| 48 px (hero) | 17 px (`p-4`) |

Nada (texto, borda, ícone, outro logo) entra nessa área. O fundo pode continuar.

### 3.2 Tamanhos mínimos

| Variante | Mínimo | Abaixo disso |
|---|---|---|
| Logo completa (`full`) | **112 px de largura** (≈ 33 px de altura) | Use o símbolo |
| Símbolo (`mark`) | **24 px de altura** | Use o favicon (já otimizado para 16–48 px) |

### 3.3 Fundo

- Logo `full` com escrita branca (`viralt-logo`): só em fundos com luminância relativa < 0,18, ou
  seja, todo o tema escuro (`background`, `surface`, `surface-2`, `overlay`). A escrita branca tem
  17,2:1 sobre `#120B1F`.
- Logo `full` com escrita escura (`viralt-logo-light`): fundos claros (luminância ≥ 0,2). É a mesma
  regra de escolha do conjunto neutro da campanha (tokens.md §8).
- Nunca sobre foto sem scrim, nem sobre o `--gradient-brand` (o "V" e o "t" somem no gradiente).

### 3.4 Não fazer

- Não esticar nem achatar (sempre `height` **ou** `width`, com `width`/`height` intrínsecos no
  `<img>` para não haver layout shift).
- Não rotacionar, inclinar nem espelhar.
- Não recolorir o gradiente, não trocar a cor da escrita fora das duas variantes e não aplicar
  filtro (`grayscale`, `hue-rotate`, opacidade parcial).
- Não aplicar sombra, brilho (`drop-shadow`, `glow`), contorno ou fundo de pílula em volta.
- Não animar o símbolo (a "seta que sobe" é estática). Efeitos de entrada respeitam
  `prefers-reduced-motion`.
- Não recriar a logo em texto ("Viralt." em fonte) onde a imagem cabe. O texto "Viralt" só existe
  como nome acessível (`alt`) e no `<title>`.

### 3.5 Acessibilidade

- `<img alt="Viralt">` (ou `VITE_PROJECT_NAME`). Dentro de um link para a home, o `alt` continua
  sendo o nome; o link não precisa de `aria-label` extra se a imagem já nomeia o link.
- Quando a logo aparece ao lado do nome em texto (raro), use `alt=""`.
- O componente `BrandLogo` está especificado em [`../components.md` §20](../components.md#20-brandlogo).
