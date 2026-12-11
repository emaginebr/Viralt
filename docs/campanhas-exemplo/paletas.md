# Campanhas de exemplo — paletas

Materiais de duas campanhas de **teste** (dados fictícios) do Viralt: **AvaBot** (agentes de
chatbot com IA e base de conhecimento) e **Pontua** (ponto eletrônico mobile-first para PMEs).
As cores vêm dos design systems oficiais de cada produto (AvaBot: `frontend/src/index.css`, escala
`ava-*`; Pontua: `docs/design/tokens.css`, direção "Expediente").

Uma campanha do Viralt aceita duas cores:

- **Cor primária**: só preenchimento (botão, barra de progresso, selo). O texto sobre ela é branco ou
  tinta `#120b1f`, o que contrastar mais; abaixo de 4,5:1 a cor é ignorada (`campaignTheme.ts`).
- **Cor de fundo**: define o tom da página (`light` = texto escuro `#1a1030`, `dark` = texto claro
  `#f5f0ff`). `#ffffff` é tratado como "padrão da marca Viralt", por isso não aparece aqui.

O **overlay** (0 nenhum, 1 leve 35%, 2 médio 55%, 3 forte 75%) é uma camada na cor de fundo sobre a
imagem. Modo de fundo: 1 Cobrir, 2 Repetir (Tile), 3 Fixa ao rolar. As imagens deste pacote são
1920×1080 e não foram desenhadas para repetir: **não use o modo 2 (Tile)** com elas.

Contrastes calculados pela fórmula WCAG 2.1 (a mesma do `campaignTheme.ts`). AA para texto normal = 4,5:1.

**Logo**: desde a feature 014, o logo é da **marca** (`brand_create`/`brand_update`, campo
`logoImage`), não da campanha. O logo indicado em cada paleta vale para todas as campanhas da marca
(veja [`../MARCAS.pt-BR.md`](../MARCAS.pt-BR.md#logo)). Cores, capa e fundo continuam por campanha.

## AvaBot

Arquivos em `avabot/`: `logo.png` (texto escuro, para fundos claros), `logo-claro.png` (texto
branco, para fundos escuros), `mascote.png` (Ava), `fundo-1.png`, `fundo-2.png`, `topo.png`.

| Paleta | Primária | Fundo | Apoio | Texto na primária | Tom do fundo |
|---|---|---|---|---|---|
| **A. Rede noturna** (recomendada) | `#1f45f1` (ava-600) | `#0f1430` (ink) | `#90b8ff` (ava-300), `#5c91ff` (ava-400) | branco **6,60:1** AA | escuro, 16,16:1 |
| B. Conversa clara | `#1833de` (ava-700) | `#eef4ff` (ava-50) | `#3668fc` (ava-500), `#141b56` (ava-950) | branco **8,18:1** AA (AAA) | claro, 16,39:1 |
| C. Índigo elétrico | `#5c91ff` (ava-400) | `#141b56` (ava-950) | `#bdd4ff` (ava-200), `#1f45f1` (ava-600) | tinta **6,36:1** AA (branco só 3,02:1, reprovado) | escuro, 14,23:1 |

- **A. Rede noturna** — o azul de ação do AvaBot (`ava-600`, o quadrado do logo) sobre o ink da
  marca. Passa a ideia de "IA que conecta conhecimento". Imagem: **`fundo-1.png`** (grafo de nós e
  balões nas laterais, centro escuro), modo **3 Fixa ao rolar**, overlay **1 leve**. Logo:
  `logo-claro.png`. Ressalva: a primária tem só 2,73:1 contra o fundo; o botão fica legível (o texto
  branco passa AA) e se destaca porque os painéis do Viralt ficam por cima, mas evite usar a
  primária como único sinal de um estado.
- **B. Conversa clara** — versão clara, mais "SaaS amigável", com os balões do logo como textura.
  Imagem: **`fundo-2.png`** (balões e pontos azul-claro, centro limpo), modo **1 Cobrir**, overlay
  **1 leve**. Logo: `logo.png`. É a paleta com maior contraste da primária com o fundo (7,41:1).
- **C. Índigo elétrico** — botão azul-claro com texto escuro sobre índigo profundo; mais "tech" e
  vibrante. Imagem: **`fundo-1.png`**, modo **1 Cobrir**, overlay **2 médio** (o overlay índigo
  esconde um pouco a rede e unifica o tom). Logo: `logo-claro.png`.
- `topo.png` (1200×400, degradê `ava-600 → ava-950` com rede e balões) serve às três paletas.

## Pontua

Arquivos em `pontua/`: `logo.png` (logomarca horizontal, fundo transparente, para fundos claros),
`simbolo.png` (só o símbolo calendário + relógio, bom para o espaço quadrado de logo),
`fundo-1.png`, `fundo-2.png`, `topo.png`.

| Paleta | Primária | Fundo | Apoio | Texto na primária | Tom do fundo |
|---|---|---|---|---|---|
| **A. Expediente** (recomendada) | `#0a5394` (pt-primary) | `#f3f6f9` (pt-bg) | `#158212` (brand-green), `#022b4d` (brand-navy) | branco **7,84:1** AA (AAA) | claro, 16,68:1 |
| B. Painel do relógio | `#7ed957` (brand-leaf) | `#022b4d` (brand-navy) | `#0a4a80` (navy-2), `#c9d3de` (on-dark-muted) | tinta **10,93:1** AA (branco só 1,76:1, reprovado) | escuro, 12,91:1 |
| C. Folha | `#11701a` (pt-success) | `#f2f8ef` (verde muito claro) | `#4aac08` (logo-leaf, decorativo), `#022b4d` | branco **6,26:1** AA | claro, 16,76:1 |

- **A. Expediente** — exatamente a direção do app: fundo claro azulado, um único azul de ação, verde
  só como detalhe. Calma e institucional, combina com o público de PMEs. Imagem:
  **`fundo-1.png`** (grade de calendário, mostrador e traço verde da logo nas bordas, centro claro),
  modo **1 Cobrir**, overlay **1 leve**. Logo: `logo.png`.
- **B. Painel do relógio** — o painel navy do app em tela cheia, com o botão no verde-folha que o
  app usa sobre navy. Mais chamativo, bom para "sorteio relâmpago". Imagem: **`fundo-2.png`**
  (degradê navy 160°, grande mostrador com arco de progresso verde e folha), modo **3 Fixa ao
  rolar**, overlay **1 leve**. Logo: `simbolo.png` (a logomarca horizontal tem "Pont" navy, que some
  no fundo navy). Ressalva: a direção do Pontua reserva o verde para "deu certo" e evita verde como
  botão primário no app; numa campanha de marketing isso é aceitável, mas é um desvio consciente.
- **C. Folha** — verde de sucesso como ação, tom de "conquista / prêmio". Imagem: **`fundo-1.png`**,
  modo **1 Cobrir**, overlay **2 médio** (o overlay esverdeado puxa a grade azul para o tom da
  paleta). Logo: `logo.png`. Use `#11701a` e não `#158212` (este dá só 4,96:1 com branco, no limite,
  e 4,59:1 com o fundo).
- `topo.png` (1200×400, navy com grade de calendário, mostrador e traço verde) serve às três paletas.

## Recomendadas

| Produto | Paleta | Primária | Fundo | Imagem | Modo | Overlay | Logo |
|---|---|---|---|---|---|---|---|
| AvaBot | A. Rede noturna | `#1f45f1` | `#0f1430` | `avabot/fundo-1.png` | 3 Fixa ao rolar | 1 leve | `avabot/logo-claro.png` |
| Pontua | A. Expediente | `#0a5394` | `#f3f6f9` | `pontua/fundo-1.png` | 1 Cobrir | 1 leve | `pontua/logo.png` |

## Origem dos arquivos

- `avabot/logo.png` e `avabot/logo-claro.png`: rasterizados a partir do `BrandLogo.tsx` do AvaBot
  (quadrado `#1f45f1` com os dois balões + "AvaBot" em DM Sans Bold). O arquivo
  `AvaBot/assets/images/logo.png` **não** foi usado: ele contém a marca "WebooChat", não AvaBot.
- `avabot/mascote.png`: cópia de `AvaBot/agent_input/ava/fotos/ava-transparente.png` (apesar do
  nome, a foto tem fundo esfumado; serve como imagem de prêmio/apresentação, não como recorte).
- `pontua/logo.png` e `pontua/simbolo.png`: cópias de `pontua/docs/design/assets/logo.png` e
  `logo-symbol.png`.
- Fundos e topos: originais, gerados de HTML/CSS/SVG com puppeteer-core; sem texto.
