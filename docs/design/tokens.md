# Viralt Design System: tokens (feature 006, D1)

> Substitui a direção "Bilhete Premiado" (feature 003), arquivada em
> [`archive/bilhete-premiado/`](./archive/bilhete-premiado/). Fonte única dos valores:
> [`theme.css`](./theme.css), copiado literalmente para `frontend/src/styles/theme.css`.
> Componentes em [`components.md`](./components.md), construtor em
> [`builder-layout.md`](./builder-layout.md), logo em [`brand/`](./brand/README.md) e mockups em
> [`mockups/`](./mockups/).

> **Atualização — padrão CLARO (inversão do tema).** O design system foi invertido: o **padrão de
> todo o site é claro** (`@theme` + `:root` em `theme.css`), e o **escuro** fica só no **chrome de
> navegação** — a sidebar/top bar do admin e o menu do topo público — aplicado via
> `data-tone="dark"`, além do **hero** da página de campanha (texto sobre foto/scrim). As páginas de
> campanha sem cor do organizador herdam o claro padrão; com cor, o `campaignTheme` escolhe
> `data-tone` claro/escuro pela tinta de maior contraste (§8). O conjunto escuro completo (inclusive
> `--color-background` e sombras) vive em `[data-tone="dark"]`. Os **nomes** dos tokens não mudaram;
> mudaram os **valores padrão** (agora claros) e o papel de cada conjunto. Passo React em
> [`light-theme-implementation.md`](./light-theme-implementation.md). As seções abaixo foram
> ajustadas; onde um hex escuro aparece, leia-o como o valor do conjunto `data-tone="dark"`
> (chrome/hero), não mais como o padrão do site.

## 1. Direção visual: "Viralt — dia em ascensão, chrome de noite"

**Ideia central.** A logo é uma seta que sobe saindo de um "V" com botão de play: crescimento,
alcance, algo que pega. O site é um **palco claro** onde essa seta brilha, com a navegação em
**faixas de noite violeta** (menu do topo e sidebar do admin) emoldurando o conteúdo. O fundo é uma
lavanda clara, as superfícies sobem em branco, e a cor aparece onde há **ação ou conquista**: o CTA
magenta, os pontos em âmbar e o gradiente da marca só nos momentos de destaque.

| Eixo | Decisão | Por quê |
|---|---|---|
| Tema | **Claro em todo o site**, com o **chrome escuro** (menu do topo + sidebar do admin) via `data-tone="dark"` | O claro dá leveza e foco ao conteúdo; o chrome escuro ancora a navegação e deixa a escrita branca da logo brilhar. Sem alternância clara/escura no conteúdo |
| Personalidade | Enérgica e confiante, "festa com regras claras" | Sorteio precisa de confiança (legível, sóbrio no painel) e de vontade de participar (cor nos momentos certos) |
| Fundo | Lavanda clara `#F4F0FA` e superfícies `#FFFFFF` → `#F6F2FB` → `#EFE9F7`; chrome em noite violeta `#120B1F`/`#1C1330` (conjunto `data-tone="dark"`) | Degraus de luminância dão hierarquia; no claro a sombra sutil (tinta violeta) reforça. O violeta-escuro do miolo do "V" fica no chrome |
| Cor de ação | **Magenta** `#FF4F9A` (primary) com texto em **tinta** | É o magenta da logo clareado para passar AA como texto no escuro (6,25:1) e como preenchimento com tinta (6,25:1). Branco sobre ele daria 3,07:1 |
| Contraponto | **Violeta** `#7B2CF0` (secondary) com texto branco (6,07:1) | Fim do gradiente da logo. Botão secundário, página atual, número de etapa |
| Destaque | **Âmbar** `#FDB022` (accent) | Começo do gradiente e dos 3 brilhos. Pontos, item ativo, "conquista" |
| Assinatura | **Gradiente da marca** em borda fina (`brand-edge`), faixa, barra de progresso e título de hero (`text-gradient-brand`) | Repete o gradiente da logo sem pintar áreas grandes. Nada de glow neon nem vidro |
| Forma | Raios generosos (12/18/28 px) e tipografia display arredondada | Conversa com a escrita da logo, que é geométrica, pesada e de cantos redondos |
| Movimento | Só "subir" (`rise-in`, 8 px) em conquistas; o resto é fade | A seta sobe. Sempre `motion-safe:` |

**O que esta direção evita**: glassmorphism (blur em tudo), glow neon pulsando, gradiente roxo
genérico de SaaS em áreas grandes, preto puro `#000`, texto cinza com contraste baixo, cor como
único portador de informação e emojis como ícones.

**Lado público × painel.** A página da campanha e a home usam a assinatura (borda em gradiente,
`shadow-pop`, título em gradiente) sobre o fundo claro. O painel e o construtor usam o mesmo sistema
num registro sóbrio e claro: superfícies brancas, bordas `border`, sombras discretas e o gradiente só
no logo e na barra ativa. Em ambos, a navegação (menu do topo / sidebar) é escura (`data-tone="dark"`).

## 2. Paleta

### 2.1 Cores da logo (amostradas)

Amostradas do PNG por faixa de matiz (pixels opacos, saturação ≥ 0,85), média de cada faixa:

| Primitivo | Hex | Onde está na logo | Token |
|---|---|---|---|
| Âmbar | `#FDAA0D` | brilhos, topo do "V", topo do "t" | `brand-amber` |
| Laranja | `#FD6C1F` | meio do "V", meio do "t" | `brand-orange` |
| Magenta | `#EC1680` | seta, transição | `brand-magenta` |
| Violeta | `#7502E8` | base do "V", base do "t" | `brand-violet` |

Os `brand-*` existem como utilitários (`bg-brand-amber`…), mas são **só decorativos** (ilustração,
ícone grande sem texto, faixas). Texto e controles usam os tokens semânticos abaixo, que são
versões ajustadas para contraste.

### 2.2 Gradientes

| Variável | Valor | Uso | Texto em cima |
|---|---|---|---|
| `--gradient-brand` | `linear-gradient(120deg, #FDAA0D 0%, #FD6C1F 30%, #EC1680 62%, #7502E8 100%)` | `brand-edge`, `bg-brand-gradient`: faixas, barra de progresso, borda do destaque | **Nunca** (o violeta tem 2,68:1 com a tinta e o âmbar 1,92:1 com o branco) |
| `--gradient-brand-warm` | `linear-gradient(120deg, #FDAA0D 0%, #FD6C1F 45%, #EC1680 100%)` | `bg-brand-gradient-warm`: selo grande, faixa de CTA | Sim, em `on-gradient` `#120B1F` (pior ponto 4,57:1) |
| `--gradient-brand-text` | `linear-gradient(100deg, #FDAA0D, #FD6C1F 30%, #FF4F9A 62%, #A66BFF)` | `text-gradient-brand`: 1 palavra-chave do título do hero, número grande de pontos | É o próprio texto: pior ponto 4,68:1 sobre `surface-2` |

O gradiente não anima. Em `forced-colors`, `text-gradient-brand` cai para `CanvasText` e
`brand-edge` para uma borda sólida.

### 2.3 Tokens semânticos

Mesmos nomes da direção anterior (research R1). **Novos**: `surface-2`, `link`, `link-hover`,
`on-gradient` e `brand-*`.

Valores **padrão (tema claro)** abaixo. O equivalente do conjunto escuro (`data-tone="dark"`),
usado no chrome e no hero, está lado a lado em §8.2 e em `theme.css`.

| Token | Hex (padrão claro) | Utilitários | Uso |
|---|---|---|---|
| `background` | `#F4F0FA` | `bg-background` | Fundo da página (lavanda clara) |
| `foreground` | `#1A1030` | `text-foreground` | Texto principal (tinta violeta) |
| `surface` | `#FFFFFF` | `bg-surface` | Cards, inputs, modais, tabelas |
| `surface-foreground` | `#1A1030` | `text-surface-foreground` | Texto sobre surface |
| `surface-2` **(novo)** | `#F6F2FB` | `bg-surface-2` | Card dentro de card, item ativo, moldura do preview, hover de linha |
| `muted` | `#EFE9F7` | `bg-muted` | Cabeçalho de tabela, badge neutro, skeleton, hover de item de menu |
| `muted-foreground` | `#554A6B` | `text-muted-foreground` | Texto secundário, placeholder, ajuda |
| `border` | `#DCD2EA` | `border-border` | Divisores e contorno de cards (decorativo) |
| `input` | `#85779E` | `border-input` | Contorno de **controles**: ≥ 3:1 em todos os fundos |
| `overlay` | `#1A1030` | `bg-overlay/70`, `bg-overlay/80` | Scrim de modal e de hero (tinta escura sobre página clara) |
| `primary` | `#C70F5E` | `bg-primary`, `text-primary`, `border-primary` | CTA, aba ativa, seleção, texto de ação |
| `primary-hover` | `#A60C4E` | `hover:bg-primary-hover` | Hover do CTA (escurece, para manter o branco ≥ 4,5) |
| `primary-foreground` | `#FFFFFF` | `text-primary-foreground` | Texto sobre primary (branco) |
| `primary-subtle` | `#FCE4EF` | `bg-primary-subtle` | Item selecionado, realce suave |
| `secondary` | `#7B2CF0` | `bg-secondary` | Botão secundário, página atual, número da etapa, avatar |
| `secondary-hover` | `#6A1BDB` | `hover:bg-secondary-hover` | Hover (escurece, para manter o branco ≥ 4,5) |
| `secondary-foreground` | `#FFFFFF` | `text-secondary-foreground` | Texto sobre secondary |
| `secondary-muted-foreground` | `#EDE4FF` | `text-secondary-muted-foreground` | Texto secundário **sobre secondary** (só lá) |
| `accent` | `#FDB022` | `bg-accent` (e `text-accent` **só** em ilha escura) | Selo de pontos, barra do item ativo, destaque. No claro é **só preenchimento** (ink text); como texto só no conjunto escuro |
| `accent-hover` | `#FFC34D` | `hover:bg-accent-hover` | — |
| `accent-foreground` | `#120B1F` | `text-accent-foreground` | Texto (tinta) sobre accent |
| `accent-subtle` | `#FFF1C7` | `bg-accent-subtle` | Linha "você" no ranking, aviso festivo |
| `link` **(novo)** | `#B30D5E` | `text-link` | Links de texto corrido (sempre sublinhados) |
| `link-hover` **(novo)** | `#8C0A49` | `hover:text-link-hover` | — |
| `on-gradient` **(novo)** | `#120B1F` | `text-on-gradient` | Texto sobre `--gradient-brand-warm` |
| `success` | `#13703A` | `text-success`, `bg-success` | Ícone e texto de sucesso, botão "Concluído" |
| `success-hover` | `#0F5E30` | `hover:bg-success-hover` | — |
| `success-foreground` | `#FFFFFF` | — | Texto sobre success (branco) |
| `success-subtle` | `#E3F3E8` | `bg-success-subtle` | Fundo de Alert e Badge de sucesso, tarefa concluída |
| `warning` | `#8F5200` | `text-warning`, `bg-warning` | Atenção |
| `warning-foreground` | `#FFFFFF` | — | — |
| `warning-subtle` | `#FFF0D1` | `bg-warning-subtle` | — |
| `danger` | `#B42318` | `text-danger`, `bg-danger`, `border-danger` | Erro de campo, ação destrutiva |
| `danger-hover` | `#8F1C10` | `hover:bg-danger-hover` | — |
| `danger-foreground` | `#FFFFFF` | — | Texto sobre danger (branco) |
| `danger-subtle` | `#FDE7E4` | `bg-danger-subtle` | — |
| `info` | `#1F57C3` | `text-info`, `bg-info` | Informativo |
| `info-foreground` | `#FFFFFF` | — | — |
| `info-subtle` | `#E3ECFC` | `bg-info-subtle` | — |
| `ring` | `#5B12C8` | `outline-ring` | Anel de foco em **todos** os fundos claros |
| `ring-inverse` | `#C4A1FF` | `outline-ring-inverse` | Anel de foco sobre fundo escuro: dentro de uma ilha escura (chrome, hero) |

> **Regra do preenchimento no claro.** No padrão claro, os preenchimentos vivos de estado e ação
> (primary, secondary, success, warning, danger, info) são **escurecidos** e levam **branco**
> (`*-foreground` = `#FFFFFF`) por cima. A exceção é o `accent` âmbar, que continua claro e leva
> **tinta** `#120B1F`. Isso mantém todos os botões ≥ 4,5:1. **No conjunto escuro** (`data-tone="dark"`,
> chrome e hero) vale o inverso: preenchimentos claros com tinta por cima, exceto `secondary` (branco).

### 2.4 Magenta × danger

`primary` (claro `#C70F5E` magenta; escuro `#FF4F9A` rosa) e `danger` (claro `#B42318`; escuro
`#FF6B6B` coral) são próximos em matiz. Erro **nunca** é comunicado só pela cor: sempre ícone
`fa-circle-exclamation`, texto explícito e `aria-invalid`. O botão destrutivo (`danger`) só aparece
dentro do ConfirmModal, com o verbo ("Excluir").

### 2.5 Cores de marca de plataforma (`--color-platform-*`) — exceção sancionada à regra de hex

O seletor de ações de pontuar (`EntryActionPicker`, [`entry-picker-redesign.md`](./entry-picker-redesign.md))
pinta o bloco do ícone de cada rede/loja com a **cor oficial da marca** (Instagram, YouTube, TikTok…).
Essas cores entram no design system como custom properties `--color-platform-<k>` + a tinta do ícone
`--color-platform-<k>-ink`, definidas em [`theme.css`](./theme.css) (bloco próprio em `:root`).

São uma **exceção sancionada** à regra da feature 006 de que só `campaignTheme.ts` e `ColorInput.tsx`
podem conter hex — no mesmo nível daqueles dois arquivos, pelos mesmos motivos: são cores de
**terceiros**, não tokens semânticos da Viralt, e não há como derivá-las da paleta da marca. Diferenças
em relação aos tokens semânticos (§2.3):

- **Fora do `@theme`**: não geram utilitário de cor do Tailwind (`bg-platform-*` não existe). O React
  lê a var pelo nome, via `style`/mapa key→token, sem hex em `.tsx`.
- **Tone-independente**: **não** mudam com `data-tone` (o vermelho do YouTube é vermelho em qualquer
  tom). Uso exclusivo: bloco do ícone do picker, sobre o fundo **claro** do modal.
- **Contraste**: o `-ink` de cada plataforma dá **≥ 3:1** com a cor (SC 1.4.11; o ícone é decorativo,
  `aria-hidden`, e o nome vem sempre em texto sobre `surface`, ≥ 16:1). Tabela completa de razões em
  [`entry-picker-redesign.md`](./entry-picker-redesign.md) §4.

Ações **sem marca** (engajamento/outros/compra genérica) **não** ganham hex novo: reutilizam os tokens
semânticos por categoria (`accent` para engajamento, `secondary` para outros, `success` para compra
genérica). O mapa key→token está no doc do picker.

## 3. Tipografia

| Papel | Família | Pacote npm (self-host) | Pesos | Token |
|---|---|---|---|---|
| Display (h1–h3, números, contagem, preço, pontos) | **Fredoka** (variável, eixos `wght` 300–700 e `wdth` 75–125) | **`@fontsource-variable/fredoka`** (v5.3.0, família registrada `"Fredoka Variable"`) | 600–700 | `font-display` |
| Texto e UI | Figtree (variável) | `@fontsource-variable/figtree` (mantido) | 400–700 | `font-sans` |
| Código (embed, slug, CSS) | JetBrains Mono | `@fontsource-variable/jetbrains-mono` (mantido) | 400–600 | `font-mono` |

**Por que Fredoka.** A escrita "Viralt" é geométrica, pesada, de terminais arredondados e com "a" de
um andar só. A Fredoka tem exatamente esse desenho (é a fonte arredondada geométrica mais próxima no
catálogo do Google Fonts/fontsource), cobre `latin` e `latin-ext` (todos os acentos de pt e es,
`ñ`, `¿`, `¡`, `ç`, `ã`, `õ`) e é OFL. A Bricolage Grotesque é editorial e "quadrada", e briga com a
logo. Alternativas avaliadas: Nunito (arredondada, mas humanista, "a" de dois andares), Baloo 2
(infantil demais), Outfit (geométrica, sem cantos redondos).

**Troca no frontend**: `npm i @fontsource-variable/fredoka`, `npm rm
@fontsource-variable/bricolage-grotesque`, e em `src/index.tsx` trocar o import
`'@fontsource-variable/bricolage-grotesque'` por `'@fontsource-variable/fredoka'`.

| Token | Tamanho / altura | Fonte e peso | Uso |
|---|---|---|---|
| `text-xs` | 12 / 16 px | sans 600 | Badge, cabeçalho de tabela, legenda. Nunca texto corrido |
| `text-sm` | 14 / 20 px | sans 400–600 | Tabela, ajuda, erro de campo, rótulo de etapa |
| `text-base` | 16 / 24 px | sans 400 | Corpo e inputs |
| `text-lg` | 18 / 28 px | sans 500 / display 600 | Lead, título de card |
| `text-xl` | 20 / 28 px | display 600 | Título de seção, título do modal |
| `text-2xl` | 24 / 32 px | display 700 | Título de página no painel |
| `text-3xl` | 30 / 36 px | display 700 | h1 público no mobile, contagem regressiva |
| `text-4xl` | 36 / 40 px | display 700 | h2 público no desktop, pontos |
| `text-5xl` | 48 px / 1,05 | display 700 | Só o h1 do hero (desktop) |

Regras: `tabular-nums` em números; 60–75 caracteres por linha; Fredoka só de 600 para cima (abaixo
disso fica fraca no escuro); maiúsculas só em `text-xs tracking-wide`. No escuro, texto claro parece
mais pesado: corpo em 400, nunca 300.

## 4. Espaçamento, raios, sombras e utilitários

**Espaçamento**: escala padrão do Tailwind 4 (4 px). Alvo mínimo `min-h-11`/`size-11` (44 px),
`gap-2` entre alvos. Sem mudança em relação à direção anterior.

| Raio | Valor | Uso |
|---|---|---|
| `rounded-sm` | 6 px | Checkbox, badge retangular |
| `rounded-md` | 12 px | Botão, input, select, alert |
| `rounded-lg` | 18 px | Card, tabela, modal |
| `rounded-xl` | 28 px | Hero, widget, moldura do preview |
| `rounded-full` | pílula | Badge, avatar, selo de pontos, número da etapa |

Valores **padrão (claro)**: sombra sutil em tinta violeta `#1A1030`. O conjunto `data-tone="dark"`
redefine todas para **preto forte** (o degrau de superfície escuro faz o resto).

| Sombra | Valor (claro) | Valor (`data-tone="dark"`) | Uso |
|---|---|---|---|
| `shadow-sm` | tinta 8% | preta 40% | Card em repouso |
| `shadow-md` | tinta 14% + 8% | preta 55% | Dropdown, toast, card em hover |
| `shadow-lg` | tinta 22% + 12% | preta 70% | Modal, drawer, moldura do preview |
| `shadow-pop` | brilho magenta `#C70F5E` 45% (escuro: `#FF4F9A` 60%) | — | CTA público e card de destaque. **Uma por tela** |
| `shadow-pop-sm` | brilho âmbar curto 50% | 55% | Selo de pontos e ícone de conquista |

**Utilitários** (em `theme.css`):

| Utilitário | Situação | O que faz |
|---|---|---|
| `brand-edge` | **novo** | Borda de 2 px com o `--gradient-brand`; preenchimento em `--edge-fill` (padrão `surface`). Não combine com `border-*` |
| `text-gradient-brand` | **novo** | Texto em `--gradient-brand-text`. Só display ≥ `text-2xl`, peso ≥ 600, 1–3 palavras |
| `bg-brand-gradient`, `bg-brand-gradient-warm` | **novos** | Preenchimento com o gradiente |
| `perforation` | mantido | Linha tracejada de 2 px em `border` (divisor do cartão de prêmio) |
| `focus-ring` | mantido (valor novo) | Anel `ring` de 2 px com offset 2 |
| `ticket` | **removido** | O recorte de bilhete saiu com a metáfora. Substituir por `brand-edge` (ver §7) |

## 5. Tabela de contraste (WCAG 2.1)

Calculada com a fórmula de luminância relativa da WCAG 2.1 (script Node, **0 falhas**).
**Mínimos**: texto normal ≥ 4,5:1; texto grande, ícones e bordas de controle ≥ 3:1 (SC 1.4.11).
"AAA" indica ≥ 7:1.

> **Leitura após a inversão.** A **§5.7 valida o conjunto PADRÃO (claro)** do site inteiro. As
> **§5.1–§5.6 validam o conjunto `data-tone="dark"`** (hoje restrito ao chrome de navegação e ao
> hero da campanha); seus hexes escuros continuam corretos **nesse escopo**. Nenhum par falha em
> nenhum dos dois conjuntos.

### 5.1 Texto sobre fundos neutros (conjunto `data-tone="dark"`: chrome e hero)

| Texto / elemento | Fundo | Razão | Mín. | Resultado |
|---|---|---|---|---|
| `foreground` #F5F0FF | `background` #120B1F | 17,19:1 | 4,5 | AAA |
| `foreground` #F5F0FF | `surface` #1C1330 | 15,85:1 | 4,5 | AAA |
| `foreground` #F5F0FF | `surface-2` #271B40 | 14,27:1 | 4,5 | AAA |
| `foreground` #F5F0FF | `muted` #2E2249 | 13,04:1 | 4,5 | AAA |
| `muted-foreground` #B8AACF | `background` #120B1F | 8,86:1 | 4,5 | AAA |
| `muted-foreground` #B8AACF | `surface` #1C1330 | 8,17:1 | 4,5 | AAA |
| `muted-foreground` #B8AACF | `surface-2` #271B40 | 7,36:1 | 4,5 | AAA |
| `muted-foreground` #B8AACF | `muted` #2E2249 | 6,72:1 | 4,5 | AA |
| `foreground` #F5F0FF | `overlay` #07040D | 18,20:1 | 4,5 | AAA |

### 5.2 Cores de marca e de estado usadas como texto (links, ícones com texto, badges, erro de campo)

| Texto / elemento | Fundo | Razão | Mín. | Resultado |
|---|---|---|---|---|
| `primary` #FF4F9A | `background` #120B1F | 6,25:1 | 4,5 | AA |
| `primary` #FF4F9A | `surface` #1C1330 | 5,77:1 | 4,5 | AA |
| `primary` #FF4F9A | `surface-2` #271B40 | 5,19:1 | 4,5 | AA |
| `primary` #FF4F9A | `muted` #2E2249 | 4,74:1 | 4,5 | AA |
| `link` #FF85BD | `background` #120B1F | 8,54:1 | 4,5 | AAA |
| `link` #FF85BD | `surface` #1C1330 | 7,88:1 | 4,5 | AAA |
| `link` #FF85BD | `surface-2` #271B40 | 7,09:1 | 4,5 | AAA |
| `link` #FF85BD | `muted` #2E2249 | 6,48:1 | 4,5 | AA |
| `link-hover` #FFB0D5 | `background` #120B1F | 11,36:1 | 4,5 | AAA |
| `link-hover` #FFB0D5 | `surface` #1C1330 | 10,48:1 | 4,5 | AAA |
| `link-hover` #FFB0D5 | `surface-2` #271B40 | 9,43:1 | 4,5 | AAA |
| `link-hover` #FFB0D5 | `muted` #2E2249 | 8,62:1 | 4,5 | AAA |
| `accent` #FDB022 | `background` #120B1F | 10,44:1 | 4,5 | AAA |
| `accent` #FDB022 | `surface` #1C1330 | 9,63:1 | 4,5 | AAA |
| `accent` #FDB022 | `surface-2` #271B40 | 8,66:1 | 4,5 | AAA |
| `accent` #FDB022 | `muted` #2E2249 | 7,92:1 | 4,5 | AAA |
| `success` #3DDC97 | `background` #120B1F | 10,87:1 | 4,5 | AAA |
| `success` #3DDC97 | `surface` #1C1330 | 10,03:1 | 4,5 | AAA |
| `success` #3DDC97 | `surface-2` #271B40 | 9,02:1 | 4,5 | AAA |
| `success` #3DDC97 | `muted` #2E2249 | 8,24:1 | 4,5 | AAA |
| `warning` #F9C74F | `background` #120B1F | 12,17:1 | 4,5 | AAA |
| `warning` #F9C74F | `surface` #1C1330 | 11,23:1 | 4,5 | AAA |
| `warning` #F9C74F | `surface-2` #271B40 | 10,11:1 | 4,5 | AAA |
| `warning` #F9C74F | `muted` #2E2249 | 9,24:1 | 4,5 | AAA |
| `danger` #FF6B6B | `background` #120B1F | 6,92:1 | 4,5 | AA |
| `danger` #FF6B6B | `surface` #1C1330 | 6,38:1 | 4,5 | AA |
| `danger` #FF6B6B | `surface-2` #271B40 | 5,75:1 | 4,5 | AA |
| `danger` #FF6B6B | `muted` #2E2249 | 5,25:1 | 4,5 | AA |
| `info` #5CB8FF | `background` #120B1F | 8,92:1 | 4,5 | AAA |
| `info` #5CB8FF | `surface` #1C1330 | 8,23:1 | 4,5 | AAA |
| `info` #5CB8FF | `surface-2` #271B40 | 7,41:1 | 4,5 | AAA |
| `info` #5CB8FF | `muted` #2E2249 | 6,77:1 | 4,5 | AA |

### 5.3 Fundos suaves (`*-subtle`: Alert, Badge, item selecionado)

| Texto / elemento | Fundo | Razão | Mín. | Resultado |
|---|---|---|---|---|
| `foreground` #F5F0FF | `primary-subtle` #3A1231 | 14,34:1 | 4,5 | AAA |
| `primary` #FF4F9A | `primary-subtle` #3A1231 | 5,22:1 | 4,5 | AA |
| `muted-foreground` #B8AACF | `primary-subtle` #3A1231 | 7,39:1 | 4,5 | AAA |
| `foreground` #F5F0FF | `accent-subtle` #33240A | 13,45:1 | 4,5 | AAA |
| `accent` #FDB022 | `accent-subtle` #33240A | 8,16:1 | 4,5 | AAA |
| `muted-foreground` #B8AACF | `accent-subtle` #33240A | 6,93:1 | 4,5 | AA |
| `foreground` #F5F0FF | `success-subtle` #0E2B21 | 13,56:1 | 4,5 | AAA |
| `success` #3DDC97 | `success-subtle` #0E2B21 | 8,57:1 | 4,5 | AAA |
| `muted-foreground` #B8AACF | `success-subtle` #0E2B21 | 6,99:1 | 4,5 | AA |
| `foreground` #F5F0FF | `warning-subtle` #2F2410 | 13,61:1 | 4,5 | AAA |
| `warning` #F9C74F | `warning-subtle` #2F2410 | 9,64:1 | 4,5 | AAA |
| `muted-foreground` #B8AACF | `warning-subtle` #2F2410 | 7,02:1 | 4,5 | AAA |
| `foreground` #F5F0FF | `danger-subtle` #3A1218 | 14,68:1 | 4,5 | AAA |
| `danger` #FF6B6B | `danger-subtle` #3A1218 | 5,91:1 | 4,5 | AA |
| `muted-foreground` #B8AACF | `danger-subtle` #3A1218 | 7,57:1 | 4,5 | AAA |
| `foreground` #F5F0FF | `info-subtle` #0F2236 | 14,43:1 | 4,5 | AAA |
| `info` #5CB8FF | `info-subtle` #0F2236 | 7,49:1 | 4,5 | AAA |
| `muted-foreground` #B8AACF | `info-subtle` #0F2236 | 7,44:1 | 4,5 | AAA |

### 5.4 Texto sobre preenchimentos (botões, badges sólidos, selo de pontos)

| Texto / elemento | Fundo | Razão | Mín. | Resultado |
|---|---|---|---|---|
| `primary-foreground` #120B1F | `primary` #FF4F9A | 6,25:1 | 4,5 | AA |
| `primary-foreground` #120B1F | `primary-hover` #FF6EAC | 7,39:1 | 4,5 | AAA |
| `secondary-foreground` #FFFFFF | `secondary` #7B2CF0 | 6,07:1 | 4,5 | AA |
| `secondary-foreground` #FFFFFF | `secondary-hover` #6A1BDB | 7,52:1 | 4,5 | AAA |
| `secondary-muted-foreground` #EDE4FF | `secondary` #7B2CF0 | 4,95:1 | 4,5 | AA |
| `secondary-muted-foreground` #EDE4FF | `secondary-hover` #6A1BDB | 6,14:1 | 4,5 | AA |
| `accent-foreground` #120B1F | `accent` #FDB022 | 10,44:1 | 4,5 | AAA |
| `accent-foreground` #120B1F | `accent-hover` #FFC34D | 12,04:1 | 4,5 | AAA |
| `success-foreground` #120B1F | `success` #3DDC97 | 10,87:1 | 4,5 | AAA |
| `success-foreground` #120B1F | `success-hover` #6BE6B0 | 12,41:1 | 4,5 | AAA |
| `warning-foreground` #120B1F | `warning` #F9C74F | 12,17:1 | 4,5 | AAA |
| `danger-foreground` #120B1F | `danger` #FF6B6B | 6,92:1 | 4,5 | AA |
| `danger-foreground` #120B1F | `danger-hover` #FF8C8C | 8,58:1 | 4,5 | AAA |
| `info-foreground` #120B1F | `info` #5CB8FF | 8,92:1 | 4,5 | AAA |

### 5.5 Gradiente

| Texto / elemento | Fundo | Razão | Mín. | Resultado |
|---|---|---|---|---|
| `on-gradient` #120B1F | `brand-amber` #FDAA0D | 10,00:1 | 4,5 | AAA · `--gradient-brand-warm` |
| `on-gradient` #120B1F | `brand-orange` #FD6C1F | 6,71:1 | 4,5 | AA · `--gradient-brand-warm` |
| `on-gradient` #120B1F | `brand-magenta` #EC1680 | 4,57:1 | 4,5 | AA · `--gradient-brand-warm` |
| `#FDAA0D` #FDAA0D | `background` #120B1F | 10,00:1 | 4,5 | AAA · parada do `--gradient-brand-text` |
| `#FDAA0D` #FDAA0D | `surface` #1C1330 | 9,22:1 | 4,5 | AAA · parada do `--gradient-brand-text` |
| `#FDAA0D` #FDAA0D | `surface-2` #271B40 | 8,30:1 | 4,5 | AAA · parada do `--gradient-brand-text` |
| `#FD6C1F` #FD6C1F | `background` #120B1F | 6,71:1 | 4,5 | AA · parada do `--gradient-brand-text` |
| `#FD6C1F` #FD6C1F | `surface` #1C1330 | 6,19:1 | 4,5 | AA · parada do `--gradient-brand-text` |
| `#FD6C1F` #FD6C1F | `surface-2` #271B40 | 5,57:1 | 4,5 | AA · parada do `--gradient-brand-text` |
| `#FF4F9A` #FF4F9A | `background` #120B1F | 6,25:1 | 4,5 | AA · parada do `--gradient-brand-text` |
| `#FF4F9A` #FF4F9A | `surface` #1C1330 | 5,77:1 | 4,5 | AA · parada do `--gradient-brand-text` |
| `#FF4F9A` #FF4F9A | `surface-2` #271B40 | 5,19:1 | 4,5 | AA · parada do `--gradient-brand-text` |
| `#A66BFF` #A66BFF | `background` #120B1F | 5,64:1 | 4,5 | AA · parada do `--gradient-brand-text` |
| `#A66BFF` #A66BFF | `surface` #1C1330 | 5,20:1 | 4,5 | AA · parada do `--gradient-brand-text` |
| `#A66BFF` #A66BFF | `surface-2` #271B40 | 4,68:1 | 4,5 | AA · parada do `--gradient-brand-text` |

### 5.6 Componentes não textuais (SC 1.4.11, mínimo 3:1)

| Texto / elemento | Fundo | Razão | Mín. | Resultado |
|---|---|---|---|---|
| `input` #9581B8 | `background` #120B1F | 5,59:1 | 3 | OK |
| `input` #9581B8 | `surface` #1C1330 | 5,16:1 | 3 | OK |
| `input` #9581B8 | `surface-2` #271B40 | 4,64:1 | 3 | OK |
| `input` #9581B8 | `muted` #2E2249 | 4,24:1 | 3 | OK |
| `ring` #C4A1FF | `background` #120B1F | 9,04:1 | 3 | OK |
| `ring` #C4A1FF | `surface` #1C1330 | 8,34:1 | 3 | OK |
| `ring` #C4A1FF | `surface-2` #271B40 | 7,51:1 | 3 | OK |
| `ring` #C4A1FF | `muted` #2E2249 | 6,86:1 | 3 | OK |
| `ring` #C4A1FF | `primary-subtle` #3A1231 | 7,54:1 | 3 | OK |
| `ring-inverse` #5B12C8 | `secondary-muted-foreground` #EDE4FF | 7,25:1 | 3 | OK · foco sobre preenchimento claro |
| `ring-inverse` #5B12C8 | `accent` #FDB022 | 4,82:1 | 3 | OK |
| `ring-inverse` #5B12C8 | `#FFFFFF` #FFFFFF | 8,88:1 | 3 | OK · conjunto claro |
| `primary` #FF4F9A | `background` #120B1F | 6,25:1 | 3 | OK · borda ativa / seleção |
| `primary` #FF4F9A | `surface` #1C1330 | 5,77:1 | 3 | OK |
| `primary` #FF4F9A | `surface-2` #271B40 | 5,19:1 | 3 | OK |
| `accent` #FDB022 | `surface` #1C1330 | 9,63:1 | 3 | OK · barra do item ativo |
| `secondary` #7B2CF0 | `background` #120B1F | 3,17:1 | 3 | OK · número da etapa |

### 5.7 Conjunto neutro CLARO — **padrão do site** (e campanha de fundo claro)

Este é o conjunto do `:root`/`@theme` e do `[data-tone="light"]`. As linhas de `background`
`#F4F0FA` (fundo padrão da página, novo) foram acrescentadas; as demais já valiam para o conjunto
claro da campanha sobre as superfícies fixas.

| Texto / elemento | Fundo | Razão | Mín. | Resultado |
|---|---|---|---|---|
| `foreground` #1A1030 | `background` #F4F0FA | 16,10:1 | 4,5 | AAA |
| `muted-foreground` #554A6B | `background` #F4F0FA | 7,25:1 | 4,5 | AAA |
| `primary` #C70F5E | `background` #F4F0FA | 5,11:1 | 4,5 | AA |
| `link` #B30D5E | `background` #F4F0FA | 5,96:1 | 4,5 | AA |
| `input` #85779E | `background` #F4F0FA | 3,64:1 | 3 | OK |
| `ring` #5B12C8 | `background` #F4F0FA | 7,90:1 | 3 | OK |
| `foreground` #1A1030 | `surface` #FFFFFF | 18,09:1 | 4,5 | AAA |
| `foreground` #1A1030 | `surface-2` #F6F2FB | 16,38:1 | 4,5 | AAA |
| `foreground` #1A1030 | `muted` #EFE9F7 | 15,22:1 | 4,5 | AAA |
| `muted-foreground` #554A6B | `surface` #FFFFFF | 8,15:1 | 4,5 | AAA |
| `muted-foreground` #554A6B | `surface-2` #F6F2FB | 7,37:1 | 4,5 | AAA |
| `muted-foreground` #554A6B | `muted` #EFE9F7 | 6,85:1 | 4,5 | AA |
| `link` #B30D5E | `surface` #FFFFFF | 6,70:1 | 4,5 | AA |
| `link` #B30D5E | `muted` #EFE9F7 | 5,63:1 | 4,5 | AA |
| `primary` #C70F5E | `surface` #FFFFFF | 5,74:1 | 4,5 | AA |
| `primary` #C70F5E | `primary-subtle` #FCE4EF | 4,78:1 | 4,5 | AA |
| `foreground` #1A1030 | `primary-subtle` #FCE4EF | 15,06:1 | 4,5 | AAA |
| `primary-foreground` #FFFFFF | `primary` #C70F5E | 5,74:1 | 4,5 | AA |
| `primary-foreground` #FFFFFF | `primary-hover` #A60C4E | 7,54:1 | 4,5 | AAA |
| `input` #85779E | `surface` #FFFFFF | 4,09:1 | 3 | OK |
| `input` #85779E | `muted` #EFE9F7 | 3,44:1 | 3 | OK |
| `ring` #5B12C8 | `surface` #FFFFFF | 8,88:1 | 3 | OK |
| `ring` #5B12C8 | `muted` #EFE9F7 | 7,47:1 | 3 | OK |
| `link-hover` #8C0A49 | `surface` #FFFFFF | 9,31:1 | 4,5 | AAA |
| `success` #13703A | `surface` #FFFFFF | 6,16:1 | 4,5 | AA |
| `success` #13703A | `success-subtle` #E3F3E8 | 5,36:1 | 4,5 | AA |
| `warning` #8F5200 | `surface` #FFFFFF | 6,22:1 | 4,5 | AA |
| `warning` #8F5200 | `warning-subtle` #FFF0D1 | 5,52:1 | 4,5 | AA |
| `danger` #B42318 | `surface` #FFFFFF | 6,57:1 | 4,5 | AA |
| `danger` #B42318 | `muted` #EFE9F7 | 5,53:1 | 4,5 | AA |
| `danger` #B42318 | `danger-subtle` #FDE7E4 | 5,55:1 | 4,5 | AA |
| `info` #1F57C3 | `surface` #FFFFFF | 6,54:1 | 4,5 | AA |
| `info` #1F57C3 | `info-subtle` #E3ECFC | 5,51:1 | 4,5 | AA |
| `white` #FFFFFF | `success` #13703A | 6,16:1 | 4,5 | AA |
| `white` #FFFFFF | `danger` #B42318 | 6,57:1 | 4,5 | AA |
| `foreground` #1A1030 | `accent-subtle` #FFF1C7 | 16,08:1 | 4,5 | AAA |
| `white` #FFFFFF | `success-hover` #0F5E30 | 7,88:1 | 4,5 | AAA |
| `white` #FFFFFF | `danger-hover` #8F1C10 | 8,97:1 | 4,5 | AAA |
| `white` #FFFFFF | `secondary` #7B2CF0 | 6,07:1 | 4,5 | AA |
| `white` #FFFFFF | `secondary-hover` #6A1BDB | 7,52:1 | 4,5 | AAA |
| `accent-foreground` #120B1F | `accent` #FDB022 | 10,44:1 | 4,5 | AAA |

> `--gradient-brand-text` claro (`#A85400 → #C2410C → #B30D5E → #5B12C8`) como texto: pior ponto
> 4,61:1 sobre `background` #F4F0FA e 4,69:1 sobre `surface-2` #F6F2FB; 5,34:1 sobre `surface`
> #FFFFFF. Todas ≥ 4,5. O preenchimento `secondary` #7B2CF0 contra `background` dá 5,40:1 e contra
> `surface` branco 3,20:1 (número de etapa / selo, ≥ 3). O `accent` âmbar contra o fundo claro tem
> baixo contraste de **borda** (1,64:1 sobre `background`): por isso no claro ele é só preenchimento
> com tinta e com rótulo/forma próprios — nunca texto nem o único limite de um controle (mesmo papel
> que o `border` decorativo).

**Notas**

- O anel de foco usa `outline-offset: 2px`, então ele encosta no fundo **em volta** do controle. No
  claro padrão, o `ring` `#5B12C8` contra `background`/`surface`/`surface-2`/`muted`/`primary-subtle`
  fica ≥ 7:1; no conjunto escuro o `ring` `#C4A1FF` fica ≥ 6:1 (§5.6).
- Dentro de uma **ilha escura** (chrome, hero) o foco usa `ring-inverse`; cada `[data-tone]` já troca
  `--color-ring`, então os componentes não precisam saber onde estão.
- `border` (`#DCD2EA` no claro; `#3B2D5A` no escuro) é **decorativo**: separa cards e linhas que
  também mudam de fundo. Nunca é o único limite de um controle; esse papel é do `input`
  (≥ 3,44:1 no claro, ≥ 3,16:1 no escuro).
- O preenchimento `secondary` contra `surface` branco dá 3,20:1 (≥ 3) e contra `background` 5,40:1. O
  botão com rótulo não exige limite (SC 1.4.11), mas o número de etapa já passa.
- Desabilitado: `opacity-50` e o atributo `disabled` (isento pela 1.4.3).
- Imagem de fundo da campanha (feature 007): nenhum texto fica direto sobre ela; ver §8.4 e a
  tabela de pior caso em components.md §24.5.
- Texto sobre imagem (hero da campanha): scrim `from-overlay/10 via-overlay/70 to-overlay/90`; o
  título fica no terço inferior, sobre ≥ 70% de `overlay`. Pior caso (foto branca): fundo efetivo
  `#514F56`, com `foreground` 7,22:1.

## 6. Foco

```
focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-ring
```

- 2 px sólido, offset 2 px. No claro padrão a cor é `ring` `#5B12C8` (violeta); no conjunto escuro
  (chrome, hero) o mesmo token vira `#C4A1FF` (lavanda clara). É diferente das cores de estado e de
  seleção: foco nunca é confundido com "selecionado" (magenta) nem com "ativo" (âmbar).
- `outline-ring-inverse` só dentro de uma **ilha** de tom oposto (selo âmbar focável; componente num
  conjunto `data-tone` diferente do ambiente). Cada `[data-tone]` troca `--color-ring`, então os
  componentes não precisam saber onde estão.
- `outline`, não `box-shadow` (continua visível em `forced-colors`). `outline-none` sem substituto é
  proibido.

## 7. Migração de classes no frontend

> **Histórico.** Esta seção documenta a migração **original** da feature 006 (do "Bilhete Premiado"
> claro para o tema escuro) e já foi aplicada no código. A **inversão atual** (escuro → claro
> padrão) é feita só pela troca de valores em `theme.css` + os ajustes de `data-tone`/logo da
> [`light-theme-implementation.md`](./light-theme-implementation.md); os componentes não precisam de
> novas trocas de classe, pois leem só tokens. Mantida como referência das decisões de classe.

A troca de valores pinta o site inteiro. Estes padrões, porém, foram desenhados para o fundo claro e
precisam de ajuste de classe (lista completa por arquivo no fim de [`components.md`](./components.md#apêndice-a-migração-de-classes)):

| Padrão atual | Problema no escuro | Substituir por |
|---|---|---|
| `ticket` (utilitário removido) | Não existe mais | `brand-edge` (e remover `border-2 border-foreground`) |
| `border-2 border-foreground` + `shadow-pop` (cards públicos, hero, CTA `pop`) | Borda quase branca de 2 px vira neo-brutalismo duro | Card de destaque: `brand-edge shadow-pop`. Card comum: `border border-border shadow-md` |
| `border-2 border-foreground bg-accent … shadow-pop-sm` (selo/ícone de conquista) | Idem | `bg-accent text-accent-foreground shadow-pop-sm` (sem borda) |
| `bg-secondary` como **painel** (sidebar, footer, CTA final, CountdownTimer, moldura do preview, Card `inverted`, fallback do hero, Widget) | Violeta vivo em área grande | `bg-surface` (sidebar, footer), `bg-surface-2` (contagem, moldura), `bg-brand-gradient-warm` + `text-on-gradient` (CTA final da home) |
| `text-secondary-muted-foreground` fora de um preenchimento `secondary` | Era o texto secundário do painel uva | `text-muted-foreground` |
| `focus-visible:outline-ring-inverse` sobre os antigos painéis uva | Anel violeta-escuro some no escuro | `focus-visible:outline-ring` |
| `bg-overlay/60` | Scrim fraco sobre fundo já escuro | `bg-overlay/70` |
| `text-primary` em link de texto corrido | Passa (6,25:1), mas o papel é de link | `text-link hover:text-link-hover underline` |

## 8. Área da campanha: cor do organizador e conjuntos neutros

A campanha tem `themePrimaryColor`, `themeBgColor` e `themeFont`. O `campaignTheme` aplica as cores
no contêiner da campanha (página pública, widget e preview), igual nos três.

### 8.1 Fundo do organizador

1. **Normalização**: `null`, `''` e `#ffffff`/`#FFFFFF` (padrão legado) = "padrão da marca": nada é
   aplicado e valem os tokens do `:root` (**claro**). O construtor passa a ter padrão `''` e a opção
   "Padrão da marca".
2. Com uma cor real, calcula-se o contraste dela com as duas tintas: `#F5F0FF` (claro) e `#1A1030`
   (escuro). Vence a de **maior** contraste.
3. Se a vencedora tiver **< 4,5:1**, o fundo do organizador é ignorado (padrão da marca).
4. Senão, o contêiner recebe `style="--color-background: <cor>"` e
   `data-tone="light"` (venceu a tinta escura) ou `"dark"` (venceu a clara). O
   `theme.css` já define os dois conjuntos.

> **Correção ao data-model §3.** O limiar `L > 0,4 → claro` deixa errado o intervalo
> `0,18 < L ≤ 0,4`, em que o texto escuro tem mais contraste que o claro (ex.: `#94A3B8`, L = 0,36:
> tinta 7,06:1, branco 2,29:1). O ponto de virada real é L ≈ 0,18. A regra do passo 2 (maior
> contraste) resolve sem limiar fixo e equivale a "claro quando L ≥ 0,19". Cores na faixa
> L ≈ 0,16–0,21 não chegam a 4,5:1 com nenhuma das duas e caem no passo 3.

### 8.2 Conjuntos neutros

As superfícies **não** derivam da cor do organizador: são fixas por conjunto, então todo texto
sobre card continua validado. Só o `background` vem do organizador. O **padrão da marca** (sem cor
do organizador, sem `data-tone`) herda o `:root` **claro** — igual ao conjunto CLARO.

| Token | Conjunto CLARO (`:root` / `data-tone="light"`) | Conjunto ESCURO (`data-tone="dark"`) |
|---|---|---|
| `background` | cor do organizador (padrão `#F4F0FA`) | cor do organizador (padrão `#120B1F`) |
| `foreground` | `#1A1030` | `#F5F0FF` |
| `surface` / `surface-foreground` | `#FFFFFF` / `#1A1030` | `#1C1330` / `#F5F0FF` |
| `surface-2` | `#F6F2FB` | `#271B40` |
| `muted` | `#EFE9F7` | `#2E2249` |
| `muted-foreground` | `#554A6B` | `#B8AACF` |
| `border` | `#DCD2EA` | `#3B2D5A` |
| `input` | `#85779E` | `#9581B8` |
| `ring` / `ring-inverse` | `#5B12C8` / `#C4A1FF` | `#C4A1FF` / `#5B12C8` |
| `link` / `link-hover` | `#B30D5E` / `#8C0A49` | `#FF85BD` / `#FFB0D5` |
| `primary` / hover / foreground / subtle | `#C70F5E` / `#A60C4E` / `#FFFFFF` / `#FCE4EF` | `#FF4F9A` / `#FF6EAC` / `#120B1F` / `#3A1231` |
| estados (`success`, `warning`, `danger`, `info` e `*-subtle`) | escuros com texto branco (§5.7) | claros com texto tinta (§5.2–§5.4) |
| `--gradient-brand-text` | `#A85400 → #C2410C → #B30D5E → #5B12C8` (pior ponto 4,61:1 sobre `background`; 4,69:1 sobre `surface-2`) | `#FDAA0D → #FD6C1F → #FF4F9A → #A66BFF` |
| sombras | sutis, tinta violeta (`:root`) | preto forte (`data-tone="dark"`) |
| logo do "feito com" | `viralt-logo-light` (`tone="light-bg"`, escrita escura) | `viralt-logo` (`tone="dark-bg"`, escrita branca) |

**Padrão da marca → logo claro.** Com o padrão agora claro, a campanha sem cor do organizador usa o
logo `light-bg` (escrita escura). `brandLogoToneFor` devolve `dark-bg` **só** quando o conjunto é
`dark`; default e `light` → `light-bg` (ver light-theme-implementation.md §2).

**Escopo aninhado.** Cada `[data-tone]` redefine o conjunto inteiro (inclusive `--color-background` e
sombras), então funciona aninhado: o **chrome** (sidebar/header) usa `data-tone="dark"` sobre a
página clara, e o **hero** com foto e scrim usa `data-tone="dark"` para manter o texto claro sobre a
foto mesmo numa campanha de fundo claro. Da mesma forma, um `data-tone="light"` cria uma ilha clara
dentro de uma área escura.

**Texto direto sobre o fundo do organizador** (título da campanha no topo, "feito com"): usa
`foreground` (≥ 4,5 garantido pelo passo 3). O `muted-foreground` do conjunto só vale sobre o fundo
do organizador se der ≥ 4,5:1 com ele; caso contrário o `campaignTheme` sobrescreve
`--color-muted-foreground` com o próprio `foreground`. (O claro passa em fundos com L ≥ 0,53; o
escuro, com L ≤ 0,058.)

### 8.3 Cor principal do organizador

1. `primary-foreground` = `#FFFFFF` ou `#1A1030`, o de **maior** contraste com a cor.
2. Se esse contraste ficar **< 4,5:1**, a cor é ignorada e vale o `primary` do conjunto ativo.
3. `primary-hover` se afasta do texto: com `primary-foreground` branco, `color-mix(in oklab, <cor> 85%, black)`;
   com tinta, `color-mix(in oklab, <cor> 85%, white)`. Assim o contraste do hover nunca é menor que o da cor base.
4. A cor do organizador é **só preenchimento** (botão, barra de progresso, borda ativa, selo sólido).
   O `campaignTheme` sobrescreve apenas `--color-primary`, `--color-primary-hover` e
   `--color-primary-foreground`. Por isso, **dentro da área da campanha** (`CampaignPageView`, widget,
   preview) a regra de componente é: **não usar `text-primary` nem `bg-primary-subtle` + `text-primary`**.
   Links e textos de ação usam `text-link`; o selo "Obrigatória" usa o preenchimento sólido
   (`bg-primary text-primary-foreground`); a posição do prêmio usa `text-foreground` (o
   `accent` como texto só passa no escuro). Assim nenhuma cor de organizador vira texto sem validação.
   Exemplo: `#0A7B83` (petróleo) com branco dá 5,03:1 e é aceito; como texto sobre o próprio
   `primary-subtle` daria só 4,05:1, e é exatamente o caso que a regra evita.
5. `--color-primary-subtle` **não** é sobrescrito: vale o do conjunto ativo.

### 8.4 Imagem de fundo da campanha (feature 007)

Especificação completa (camadas do DOM, modos, superfícies, contraste) em
[`components.md` §24](./components.md#24-fundo-da-campanha-imagem-modo-e-camada-feature-007-d2). Aqui ficam só os
tokens.

**Tokens novos** (em `theme.css`, fora do `@theme`, sem utilitário de cor próprio):

| Token | `:root` / `data-tone="light"` | `data-tone="dark"` | Camada (`BgOverlay`) |
|---|---|---|---|
| `--overlay-none` | `0` | `0` (herdado) | 0 None, "Nenhuma" |
| `--overlay-light` | `0.35` | `0.45` | 1 Light, "Leve" |
| `--overlay-medium` | `0.55` | `0.65` | 2 Medium, "Média" (**padrão**) |
| `--overlay-strong` | `0.75` | `0.80` | 3 Strong, "Forte" |

- **Cor da camada** = `--color-background` do tom ativo (inclusive a cor do organizador, quando
  aplicada inline pelo `campaignTheme`). Classe: `bg-background opacity-(--overlay-medium)`.
- **Por que o escuro é mais forte**: com 0,35 uma foto clara deixaria o fundo efetivo em `#94919A`
  ou mais claro, e a página "de tom escuro" ficaria cinza-clara atrás de cartões escuros. Os
  valores escuros foram subidos ~0,1 para manter o caráter do tom.
- **Bônus de segurança (não é a garantia)**: na camada **Média** o texto `foreground` passaria AA
  até direto sobre a imagem em qualquer foto (pior caso 4,89:1 no claro, 5,45:1 no escuro, com o
  fundo padrão da marca); na **Forte**, AAA (8,85:1 e 9,51:1). Na **Leve**/**Nenhuma** não passa
  (2,41:1 / 2,77:1 / ~1,1:1). Por isso a regra continua: **todo texto e controle fica em superfície
  sólida** (components.md §24.3); a camada é só ajuste visual.

**Utilitários novos** (`theme.css`):

| Utilitário | Faz | Uso |
|---|---|---|
| `campaign-bg-fixed` | `background-attachment: fixed`; em `(hover: none), (pointer: coarse)` cai para `scroll` | camada da imagem no modo **Fixa ao rolar**, só na página pública |
| `bg-transparency-grid` | xadrez `surface`/`muted` de 16 px (some em `forced-colors`) | miniatura de logo/prêmio no `ImageUpload` (mostra transparência sem fundo branco artificial) |

O `react-developer` copia `docs/design/theme.css` para `frontend/src/styles/theme.css` (cópia
literal).

## 9. Movimento

| Token | Valor | Utilitário | Uso |
|---|---|---|---|
| `--duration-fast` | 150 ms | `duration-150` | Cor, hover, foco |
| `--duration-base` | 200 ms | `duration-200` | Modal, toast, troca de aba |
| `--duration-slow` | 300 ms | `duration-300` | Skeleton → conteúdo |
| `--animate-fade-in` | 200 ms | `motion-safe:animate-fade-in` | Overlay |
| `--animate-pop-in` | 200 ms | `motion-safe:animate-pop-in` | Modal, toast, menu |
| `--animate-rise-in` **(novo)** | 300 ms, sobe 8 px | `motion-safe:animate-rise-in` | Selo "+N pontos", sucesso da inscrição |
| `--animate-slide-in-left` | 200 ms | `motion-safe:animate-slide-in-left` | Drawer |
| `--animate-spin` / `--animate-pulse` | 0,8 s / 1,6 s | `motion-safe:` | Spinner / skeleton |

Sem gradiente animado, sem brilho pulsando, sem parallax. A rede de segurança de
`prefers-reduced-motion` continua no `theme.css`.

## 10. Decisões aprovadas

0. **Padrão CLARO em todo o site, com chrome escuro** (menu do topo + sidebar do admin) via
   `data-tone="dark"`. Inversão feita só pela troca de valores em `theme.css` + ajustes de
   `data-tone`/logo (light-theme-implementation.md). Os componentes leem só tokens e não mudam.
1. **Primary padrão (claro) `#C70F5E` com texto branco** (5,74:1); no chrome/hero escuro vira
   `#FF4F9A` com tinta. `text-primary` segue válido como texto nos dois conjuntos.
2. **Sidebar, header e footer em `surface`** (saem do `bg-secondary`); o chrome usa o `surface`
   escuro do conjunto `data-tone="dark"`. O violeta fica para ações.
3. **Fredoka** como display (`@fontsource-variable/fredoka`), Figtree mantida.
4. **`ticket` removido**; `perforation` mantido; `brand-edge` como nova assinatura.
5. **Regra do fundo do organizador por maior contraste** (corrige o limiar 0,4 do data-model).
6. **Estados com tinta por cima** (botão `danger` coral com texto escuro).
