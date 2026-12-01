# Construtor de campanha: layout com preview sem estouro (feature 006, D5)

> Corrige o estouro do construtor relatado na feature 006 (US2, FR-006, FR-007, SC-004, SC-005).
> Mockup: [`mockups/builder.html`](./mockups/builder.html) (quadros 1366 `medium`, 1600 `wide` e
> 375 `narrow`). Tokens: [`theme.css`](./theme.css) (`--container-builder-*`). Stepper e moldura:
> [`components.md` §14 e §21](./components.md).
>
> Substitui `entry-methods.md` §4.2 (grid por viewport `xl:`/`2xl:`) e o §21 da versão anterior de
> `components.md`.

## 1. O problema medido

A 1366 px de viewport a sidebar do app (`lg:pl-64`, 256 px) e o `PageContainer` (`lg:px-8`)
deixam **1046 px** de conteúdo. O grid atual, decidido pela **viewport** (`xl:` ≥ 1280), reparte:

| Coluna | Largura |
|---|---|
| passos verticais | 11rem = 176 px |
| formulário | ≈ 470 px |
| preview (19rem) | 304 px |

Resultado: "Métodos / de / pontuar" em 3 linhas, cartões de tipo de campanha espremidos (o título
quebra) e campos lado a lado com menos de 220 px. O erro de fundo é usar a largura da viewport para
decidir um layout que vive dentro de um contêiner 320 px menor.

## 2. Solução: três faixas pela largura do contêiner do construtor

A raiz do construtor recebe `@container/builder`. A faixa é decidida **só** pela largura desse
contêiner, nunca pela viewport:

| Faixa | Largura do `@container/builder` | Passos | Formulário | Preview |
|---|---|---|---|---|
| `narrow` | < **896 px** (56rem) | stepper horizontal no topo | largura total | botão "Ver preview" → modal tela cheia (já existe) |
| `medium` | **896–1279 px** | stepper horizontal no topo (ocupa a largura toda, acima do formulário e do preview) | ≥ 571 px | lateral, 375 px lógicos com `zoom: 0.75` = 281 px (+ moldura 10 px × 2 = **301 px**) |
| `wide` | ≥ **1280 px** (80rem) | verticais, coluna de **13rem** (208 px), `sticky top-24` | ≥ 625 px | lateral, 375 px com `zoom: 1` (+ moldura 12 px × 2 = **399 px**) |

Os limites viram tokens em `theme.css`, que geram as variantes do Tailwind:

```css
--container-builder-medium: 56rem;  /* @builder-medium/builder: */
--container-builder-wide: 80rem;    /* @builder-wide/builder:   */
```

### 2.1 Ajustes em relação ao data-model §4

| Item | data-model | Decidido | Por quê |
|---|---|---|---|
| Limite `wide` | ≥ 1400 px | **≥ 1280 px** | O contêiner nunca chega a 1400 px em telas comuns: a 1600 px de viewport ele mede 1280 px, e a 1920 px, 1472 px (limite `max-w-[96rem]`). Com 1400, 1600 px ficaria em `medium`. Com 1280, a coluna vertical já cabe com folga (formulário ≥ 625 px) |
| Limite `medium` | 880 px | **896 px** (56rem) | A 880 px o formulário teria 880 − 24 − 301 = **555 px**, abaixo do mínimo de 560. A 896 px ele tem 571 px |
| Largura mínima do formulário | 560 px | **560 px, confirmada** | É o menor valor em que os pares de campos (Início/Término) ficam lado a lado com ≥ 250 px cada e os cartões de tipo cabem em 2 colunas sem quebrar o título. Abaixo disso o formulário vai para 1 coluna, mas a faixa já é `narrow` |

### 2.2 Invariante

> **Com o preview ao lado, o formulário tem sempre ≥ 560 px.** Ela é garantida pelos limites:
> `medium` = 896 − 24 (gap) − 301 = 571 px no pior caso; `wide` = 1280 − 208 − 24 − 24 − 399 =
> 625 px no pior caso. Se a largura não comporta, a faixa cai para `narrow` e o preview vira botão.

### 2.3 Medição por viewport (sidebar do app aberta a partir de 1024 px)

Largura do contêiner = viewport − 256 (sidebar, ≥ 1024) − padding do `PageContainer`
(32 px < 640; 48 px de 640 a 1023; 64 px ≥ 1024), limitada por `max-w-[96rem]`.

| Viewport | Contêiner | Faixa | Formulário | Preview | Stepper (conteúdo / visível) |
|---|---|---|---|---|---|
| 320 | 288 | narrow | 288 | botão | 1203 / 286 (rola) |
| 375 | 343 | narrow | 343 | botão | 1203 / 341 (rola) |
| 768 | 720 | narrow | 720 | botão | rola |
| 1024 | 704 | narrow | 704 | botão | rola |
| 1280 | 960 | medium | 635 | 301 | rola |
| **1366** | **1046** | **medium** | **721** | **301** | **1203 / 1044 (rola 159 px)** |
| 1440 | 1120 | medium | 795 | 301 | 1203 / 1118 (rola) |
| 1536 | 1216 | medium | 891 | 301 | cabe quase todo |
| **1600** | **1280** | **wide** | **625** | **399** | vertical, 7 rótulos em 1 linha |
| 1920 | 1472 | wide | 817 | 399 | vertical |
| 1366 com zoom 200% (683 px CSS, sem sidebar) | 635 | narrow | 635 | botão | rola |

Os valores em negrito foram **medidos** no mockup com puppeteer (formulário 721 / 625 / 343 px;
preview 301 / 399 / 0 px; nenhum elemento fora do quadro; todos os rótulos de passo em 1 linha).

### 2.4 Estrutura (um grid só, Tabs com `display: contents`)

Para o stepper ocupar a largura toda em `medium` e ser uma coluna em `wide`, a lista de passos, o
formulário e o preview precisam ser **itens do mesmo grid**. O `Tabs.Root` do Radix não tem `role`,
então ele recebe `className="contents"` e a `TabsList` e o `TabsContent` ativo viram itens do grid
do construtor, ao lado do `<aside>` do preview.

```html
<div class="@container/builder">
  <div class="grid items-start gap-6
              @builder-medium/builder:grid-cols-[minmax(0,1fr)_301px]
              @builder-wide/builder:grid-cols-[13rem_minmax(0,1fr)_399px]">
    <!-- Tabs.Root className="contents" -->
      <div class="relative min-w-0 @builder-medium/builder:col-span-2
                  @builder-wide/builder:col-span-1 @builder-wide/builder:sticky @builder-wide/builder:top-24">
        <div role="tablist" aria-orientation="horizontal|vertical">…</div>   <!-- §3 -->
      </div>
      <section class="@container/form min-w-0 …card…">…passo…</section>       <!-- TabsContent -->
    <!-- /Tabs.Root -->
    <aside class="hidden min-w-0 @builder-medium/builder:block">…moldura…</aside>
  </div>
</div>
```

- Em `wide` os três itens caem na mesma linha (passos | formulário | preview). Em `medium` o stepper
  ocupa as 2 colunas da primeira linha. Em `narrow` tudo empilha e o `<aside>` some.
- `minmax(0, 1fr)` (e não `minmax(560px, 1fr)`): a largura mínima é garantida pelos limites das
  faixas; um mínimo rígido no grid causaria rolagem horizontal com zoom e arredondamento.
- `PageContainer` do construtor: `className="max-w-[96rem]"` (1536 px). As outras páginas do painel
  continuam `max-w-7xl`. Sem isso o contêiner nunca passa de 1216 px e `wide` nunca acontece.

### 2.5 JavaScript: uma fonte de verdade para a faixa

As classes de grid são CSS puro (sem flash no carregamento). Mas duas coisas dependem da faixa no
React: o `aria-orientation` do stepper (muda as setas do teclado) e qual variante do
`CampaignPreview` renderizar (`panel` ou `button`). Hoje isso vem de `useMediaQuery(LG/XL)` da
viewport. Passa a vir de um hook de contêiner:

- `useContainerBand(ref)` com `ResizeObserver` na raiz `@container/builder`, retornando
  `'narrow' | 'medium' | 'wide'` com os **mesmos** limites (896 e 1280 px; leia de
  `getComputedStyle(document.documentElement).getPropertyValue('--container-builder-medium')` ou
  exporte constantes em px com comentário apontando para o `theme.css`).
- `narrow`/`medium` → `orientation="horizontal"`; `wide` → `"vertical"`.
- `narrow` → `CampaignPreview variant="button"` no rodapé do passo; `medium`/`wide` →
  `variant="panel"`. O `zoom` do preview é decidido por CSS (`[zoom:0.75]
  @builder-wide/builder:[zoom:1]`).
- Valor inicial (antes da primeira medição): `narrow`. Sem layout shift relevante porque o CSS já
  posiciona tudo; só o `aria-orientation` e o botão dependem do JS.
- `LG_QUERY`/`XL_QUERY` deixam de ser usados no construtor.

## 3. Stepper

Spec completa do componente em [`components.md` §14](./components.md#14-stepper-do-construtor). No
layout:

- **Horizontal** (`narrow` e `medium`): faixa `rounded-lg border border-border bg-surface p-1.5`,
  `overflow-x-auto overscroll-x-contain`. A rolagem é **interna**; a página nunca rola na
  horizontal.
- Rótulo de **1 linha** (`whitespace-nowrap`), número/check `size-7`, selo "Opcional" compacto
  (`px-1.5 py-px text-xs`), alvo `min-h-11`. O ícone FontAwesome de cada passo **sai** da aba (o
  número já identifica; o ícone tomava 24 px por aba).
- Ao trocar de passo, a aba ativa entra na área visível (`scrollIntoView({ block: 'nearest',
  inline: 'center' })`, com `behavior: 'auto'` se `prefers-reduced-motion`).
- Fade na borda que tem mais conteúdo: `<span aria-hidden>` absoluto de 48 px,
  `bg-gradient-to-l from-surface to-transparent`, visível só enquanto `scrollLeft + clientWidth <
  scrollWidth` (e o equivalente à esquerda). Indica que há mais passos sem depender só da cor.
- **Vertical** (`wide`): coluna de 13rem, abas `w-full`, rótulo pode ir a 2 linhas
  (`whitespace-normal`), selo "Opcional" na linha de baixo. Medido: os 7 rótulos cabem em 1 linha
  (o selo fica na 2ª). Limite FR-007 (≤ 2 linhas) atendido com folga.

## 4. Formulário: grids internos por container query

O card do passo é `@container/form`. Todos os grids internos usam as variantes de contêiner padrão
do Tailwind 4 sobre **a largura do card** (não da viewport):

| Variante | Largura do card | Largura útil (card − 48 px de padding) |
|---|---|---|
| (base) | < 448 | < 400 |
| `@md/form:` | ≥ 448 (28rem) | ≥ 400 |
| `@lg/form:` | ≥ 512 (32rem) | ≥ 464 |
| `@xl/form:` | ≥ 576 (36rem) | ≥ 528 |
| `@2xl/form:` | ≥ 672 (42rem) | ≥ 624 |
| `@3xl/form:` | ≥ 768 (48rem) | ≥ 720 |

Regras que valem para os 7 passos:

- Todo filho de grid tem `min-w-0`; todo controle tem `w-full min-w-0` (o `datetime-local` e o
  `<select>` têm largura mínima intrínseca que estoura grids sem isso).
- Nenhum `md:`, `lg:`, `xl:` ou `2xl:` de viewport dentro de `steps/*.tsx`. Os pares
  `xl:grid-cols-1 2xl:grid-cols-3` (remendo da feature 005) saem.
- Padding do card: `p-5`, e `@lg/form:p-6` nos filhos (cabeçalho, conteúdo e rodapé).
- Texto longo do usuário (URL, CSS, título enorme): `break-words` ou `[overflow-wrap:anywhere]`;
  URLs e IDs em `font-mono break-all`.
- Tabelas e listas largas ficam dentro de `role="region" tabindex="0" class="overflow-x-auto"`.
- Rodapé do passo: `flex flex-wrap`. O botão "Próximo" mostra o nome do passo seguinte só a partir
  de `@md/form:` (`<span class="@max-md/form:sr-only">: Métodos de pontuar</span>`); o nome
  acessível continua completo. Em `narrow`, "Ver preview" ocupa a 1ª linha (`w-full
  @md/form:w-auto`) e o rodapé é `sticky bottom-0 bg-surface/95` (em `medium`/`wide` é estático).

### 4.1 Informações básicas (`BasicStep`)

| Bloco | Hoje | Passa a |
|---|---|---|
| Título, Descrição | 1 coluna | igual |
| Tipo de campanha (4 cartões `Radio card`) | `sm:grid-cols-2 2xl:grid-cols-4` | `grid gap-3 @xl/form:grid-cols-2`. **Nunca 4 colunas**: 4 cartões só caberiam com ≥ 1000 px de card. Em 2 colunas cada cartão tem ≥ 258 px e o título não quebra |
| Início / Término | `md:grid-cols-2` | `grid gap-5 @lg/form:grid-cols-2` |
| Fuso, Vencedores, Senha | `md:grid-cols-2 2xl:grid-cols-3` | `grid gap-5 @xl/form:grid-cols-2 @3xl/form:grid-cols-[minmax(0,2fr)_minmax(0,1fr)_minmax(0,2fr)]`; Fuso com `@xl/form:col-span-2 @3xl/form:col-span-1` (o nome do fuso é longo) |

### 4.2 Métodos de pontuar (`EntriesStep`)

| Bloco | Passa a |
|---|---|
| Estado vazio (3 passos numerados) | `@container/form` substitui o `@container/step` atual: `grid gap-3 @2xl/form:grid-cols-3` (hoje `@md/step`, que ficava apertado com 3 colunas a 448 px) |
| Cabeçalho do item (ícone, título, selos, ações Subir/Descer/Remover) | `flex flex-wrap items-center gap-3`; o título com `min-w-0 flex-1 truncate`; as ações `ml-auto flex gap-1` (botões `size-11`). Abaixo de `@md/form:` as ações vão para a linha de baixo, alinhadas à direita |
| Título da tarefa + Pontos | `grid gap-5 @lg/form:grid-cols-[minmax(0,1fr)_9rem]` |
| URL de destino | 1 coluna, `font-mono` |
| Obrigatória / Diária / Liberar após N pontos | `grid gap-3 @xl/form:grid-cols-2`; "Liberar após" ocupa a linha inteira (`@xl/form:col-span-2`) |
| Modal "Escolher ação" | é um Modal; grade interna `grid gap-3 @md/dialog:grid-cols-2` com `@container/dialog` no conteúdo do modal |

### 4.3 Prêmios (`PrizesStep`)

| Bloco | Hoje | Passa a |
|---|---|---|
| Nome, Quantidade, Posição | `md:grid-cols-[2fr_1fr_1fr] xl:grid-cols-1 2xl:…` | `grid gap-4 @xl/form:grid-cols-[minmax(0,2fr)_minmax(0,1fr)_minmax(0,1fr)]` |
| Descrição, Imagem (URL), Valor | `md:grid-cols-3 xl:grid-cols-1 2xl:grid-cols-3` | `grid gap-4 @2xl/form:grid-cols-3`; abaixo disso 1 coluna (a URL da imagem precisa de largura) |
| Ação "Adicionar prêmio" no cabeçalho do card | — | `flex flex-wrap` no `CardHeader`; abaixo de `@md/form:` o botão desce para baixo do título |

### 4.4 Login (`LoginStep`)

| Bloco | Passa a |
|---|---|
| Campos exigidos (Nome, E-mail, Telefone) | `grid gap-1 @3xl/form:grid-cols-3 @3xl/form:gap-3`; a partir de `@3xl/form:` cada checkbox vira variante `card` (borda + `has-[:checked]:border-primary`). Abaixo, lista simples |
| Verificação de e-mail | 1 coluna, `border-t border-border pt-5` |

### 4.5 Aparência (`AppearanceStep`)

| Bloco | Hoje | Passa a |
|---|---|---|
| Cor principal, secundária, fundo (`ColorInput`) | `md:grid-cols-3 xl:grid-cols-1 2xl:grid-cols-3` | `grid gap-5 @xl/form:grid-cols-2 @3xl/form:grid-cols-3`; a cor de fundo com `@xl/form:col-span-2 @3xl/form:col-span-1`. O feedback de contraste quebra linha (`text-sm`, sem `nowrap`) |
| Cor de fundo vazia | input vazio inválido | placeholder "Padrão da marca" e amostra com `bg-brand-gradient` (tokens.md §8.1) |
| Fonte, Logo (URL) | `md:grid-cols-2` | `grid gap-5 @xl/form:grid-cols-2` |
| CSS personalizado | 1 coluna | igual, `font-mono text-sm`, `resize-y` |
| Editor rico (descrição/regulamento, se presente) | — | largura total, `max-w-full`, toolbar `flex-wrap` (components.md §19) |

### 4.6 Configurações (`SettingsStep`)

| Bloco | Hoje | Passa a |
|---|---|---|
| Pixels/IDs (GA, GTM, Facebook, TikTok) | `md:grid-cols-2` | `grid gap-5 @xl/form:grid-cols-2`; valores `font-mono` |
| URLs (regulamento, redirecionamento), países | `md:grid-cols-2` | `grid gap-5 @2xl/form:grid-cols-2` (URL precisa de ≥ 300 px) |
| E-mail de boas-vindas (assunto + corpo) | 1 coluna | igual |
| Bloquear VPN, enviar boas-vindas | checkboxes | 1 coluna |

### 4.7 Revisar (`ReviewStep`)

| Bloco | Hoje | Passa a |
|---|---|---|
| Linhas rótulo/valor (`ReviewRow`, 27 linhas) | `sm:grid-cols-[12rem_1fr] xl:grid-cols-1 2xl:grid-cols-[10rem_1fr]` | `grid gap-1 py-2 @lg/form:grid-cols-[10rem_minmax(0,1fr)] @lg/form:gap-4`; valor com `min-w-0 break-words` |
| Amostras de cor (`Swatch`) | — | `inline-flex items-center gap-2`, hex em `font-mono` |
| Lista de pendências | `flex flex-wrap` | igual; cada pendência é link-botão "Editar" que chama `onEdit` (`min-h-11`) |
| Seções (Básico, Métodos, Prêmios…) | — | títulos `font-display text-lg`, separadas por `border-t border-border pt-4` |

## 5. Preview lateral

| Faixa | Moldura | Tela | Altura |
|---|---|---|---|
| `medium` | `rounded-[2rem] border-[10px] border-surface-2 bg-surface-2 ring-1 ring-border shadow-lg` | `w-[281px]`, conteúdo `w-[375px] [zoom:0.75]` | `h-[min(44rem,calc(100dvh-11rem))]` |
| `wide` | `@builder-wide/builder:rounded-[2.5rem] @builder-wide/builder:border-[12px]` | `@builder-wide/builder:w-[375px]`, `[zoom:1]` | igual |

- `sticky top-24` dentro do `<aside>`; a moldura nunca é mais alta que a viewport.
- A tela tem `overflow-y-auto overflow-x-hidden overscroll-contain` e é `role="region"`
  `tabindex="0"` com `aria-label` (rola pelo teclado; foco com `outline-ring`).
- O alto-falante da moldura passa de `bg-secondary-hover` para `bg-border`.
- `CampaignPageView` dentro do preview continua só com container queries `@…/page` (a regra da
  feature 005 vale: nada de breakpoint de viewport dentro dele, senão o preview a 281 px mostraria o
  layout de desktop).
- O preview usa o mesmo `campaignTheme` da página pública (tokens.md §8): com fundo do organizador,
  a tela do preview recebe `data-tone` e `--color-background`; a moldura continua escura.

## 6. Outras telas com várias colunas (FR-008)

Nenhuma outra tela reusa a moldura do preview (`CampaignPreview` só aparece no construtor). As
telas do painel com grids por viewport e conteúdo dentro da sidebar foram conferidas no pior caso
(1024 px de viewport = 704 px de conteúdo):

| Tela | Grid | A 704 px | Ação |
|---|---|---|---|
| `CampaignDetailPage` (estatísticas) | `md:grid-cols-3` | 3 × 219 px | ok; trocar por `@container/page` + `@2xl/page:grid-cols-3` por consistência |
| `DashboardPage` (`dl`) | `md:grid-cols-3` | 3 × 219 px | idem |
| `UserPage` | `md:grid-cols-4` | 4 × 158 px (apertado com Avatar `size-24`) | `@container/page` + `@3xl/page:grid-cols-4`, `@xl/page:grid-cols-2` |
| `CampaignSearchPage` (filtros) | `sm:grid-cols-[1fr_12rem_auto]` | ok | nenhuma |
| `WinnerSelectionPage` (filtros) | `sm:grid-cols-[10rem_16rem_auto]` | 10+16rem+botão ≈ 560 px: ok, mas a 640–767 sem sidebar fica justo | `@container/page` + `@xl/page:` |
| `SubmissionModerationPage` | `sm:grid-cols-2 lg:grid-cols-3` | 3 × 219 px | ok |

Recomendação geral: `PageContainer` do painel ganha `@container/page`, e grids novos do painel usam
`@…/page:` em vez de `md:`/`lg:`. A página pública e o widget já usam `@…/page` (feature 005).

## 7. Checklist de aceite (para o script `layout6.cjs` da sessão principal)

- [ ] 0 casos de `document.scrollingElement.scrollWidth > clientWidth` nos 7 passos, criação e
      edição, a 320, 375, 1024, 1280, 1366, 1440, 1536, 1600 e 1920 px e com zoom de 200%.
- [ ] A 1366 px: faixa `medium`, formulário ≥ 560 px (esperado 721), nenhum rótulo de passo com mais
      de 1 linha (horizontal) e cartões de tipo em 2 colunas com título em 1 linha.
- [ ] A 1600 px: faixa `wide`, rótulos ≤ 2 linhas.
- [ ] O stepper rola por dentro; a aba ativa está sempre visível.
- [ ] `aria-orientation` coerente com a orientação visual em cada faixa.
- [ ] Fechar o preview em tela cheia (narrow) devolve o foco ao botão "Ver preview" e mantém a
      rolagem do formulário.
