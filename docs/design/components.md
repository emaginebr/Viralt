# Viralt Design System: componentes (padrão claro, chrome escuro) (feature 006, D4)

> **Atualização — padrão CLARO.** O design system foi invertido: o padrão do site é **claro** e o
> **escuro** fica só no chrome (menu do topo + sidebar do admin, via `data-tone="dark"`) e no hero
> da campanha. Ver [`tokens.md`](./tokens.md) (nota de topo) e
> [`light-theme-implementation.md`](./light-theme-implementation.md). As **classes** dos componentes
> abaixo **não mudam** (leem só tokens): `bg-surface`, `bg-background` (campo recuado),
> `bg-*-subtle`, `text-foreground`, `shadow-*` etc. passam a resolver para valores claros no padrão e
> para valores escuros dentro de `data-tone="dark"`. Onde o texto abaixo diz "no escuro", leia como a
> descrição do conjunto `data-tone="dark"` (chrome/hero); o comportamento no claro é o espelho
> validado em tokens.md §5.7.

> Tokens em [`tokens.md`](./tokens.md) e [`theme.css`](./theme.css). Layout do construtor em
> [`builder-layout.md`](./builder-layout.md). Logo em [`brand/`](./brand/README.md).
> Destino: `frontend/src/Components/ui/` e componentes compostos, no padrão shadcn/ui (Radix +
> Tailwind + `clsx`). Especificação de design, **não** código React (implementação:
> `react-developer`).
>
> **O que mudou.** Este documento revisa a versão "Bilhete Premiado" (arquivada em
> [`archive/bilhete-premiado/components.md`](./archive/bilhete-premiado/components.md)) para o
> tema escuro. **Anatomia, props, teclado, ARIA e estados** dos componentes continuam valendo como
> estavam lá, salvo quando esta página diz o contrário. Aqui ficam as **classes novas**, as decisões
> visuais do escuro e os componentes novos (`BrandLogo`, stepper do construtor). O apêndice A lista
> as trocas por arquivo.

## 0. Convenções comuns

| Regra | Valor |
|---|---|
| Foco (todo interativo) | `focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-ring` (`ring` `#C4A1FF`, ≥ 6:1 em todos os fundos escuros). `outline-ring-inverse` **só** dentro de preenchimento claro (selo âmbar focável) |
| Alvo | `min-h-11` / `size-11` (44 px), `gap-2` entre alvos |
| Profundidade | degraus de superfície: página `background` → card `surface` → card interno / hover `surface-2` → faixa / badge `muted`. A sombra só reforça |
| Campos | **recuados**: `bg-background` dentro de cards `surface` (mais escuros que o card), borda `border-input` |
| Preenchimentos vivos | texto em **tinta** (`*-foreground` = `#120B1F`), exceto `secondary` (branco) |
| Desabilitado | `disabled:opacity-50 disabled:pointer-events-none` (+ `aria-disabled` fora de `<button>`) |
| Ícones | FontAwesome Solid; decorativos com `aria-hidden`; botão só de ícone com `aria-label` traduzido |
| Movimento | sempre `motion-safe:`; só `opacity`/`transform` |
| Hex no `.tsx` | proibido (exceto `campaignTheme.ts`, `ColorInput` e testes) |

`cn.ts` exporta `focusRing`; o valor não muda (`outline-ring`), só a cor do token.

---

## 1. Button

**Base** (inalterada): `inline-flex items-center justify-center gap-2 whitespace-nowrap rounded-md
font-sans font-semibold cursor-pointer select-none transition-colors duration-150 ease-snappy` +
foco + desabilitado + `motion-safe:active:translate-y-px`.

| Variante | Classes (escuro) | Contraste do texto | Uso |
|---|---|---|---|
| `primary` | `bg-primary text-primary-foreground hover:bg-primary-hover` | 6,25 / 7,39:1 | A ação principal da tela (uma por tela) |
| `secondary` | `bg-secondary text-secondary-foreground hover:bg-secondary-hover` | 6,07 / 7,52:1 | Ação forte não principal ("Próximo: …", "Sortear") |
| `outline` | `border border-input bg-transparent text-foreground hover:bg-surface-2` | 17,19:1 | "Cancelar", "Anterior", "Ver preview" (era `bg-surface hover:bg-muted`) |
| `ghost` | `bg-transparent text-foreground hover:bg-surface-2` | — | Ações terciárias, ícones de tabela |
| `danger` | `bg-danger text-danger-foreground hover:bg-danger-hover` | 6,92 / 8,58:1 | Só no ConfirmModal destrutivo |
| `accent` | `bg-accent text-accent-foreground hover:bg-accent-hover` + foco `outline-ring` | 10,4:1 | Ação de tarefa na página pública ("Visitar +5") |

**`pop`** (público: "Participar agora", CTA do hero): passa a ser
`shadow-pop motion-safe:hover:-translate-y-0.5 motion-safe:active:translate-y-0` — **sem**
`border-2 border-foreground` (a borda quase branca de 2 px vira neo-brutalismo no escuro). O brilho
magenta curto do `shadow-pop` é a assinatura. Só em `primary`.

Tamanhos (inalterados): `sm` `min-h-11 px-3 text-sm`; `md` `min-h-11 px-4 text-base`; `lg`
`min-h-13 px-6 text-lg`; `icon` `size-11 p-0`.

---

## 2. Input, Textarea e Select

```
block w-full min-w-0 min-h-11 rounded-md border border-input bg-background px-3 py-2
text-base text-foreground placeholder:text-muted-foreground
transition-colors duration-150 hover:border-foreground/70
focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-ring focus-visible:border-ring
disabled:opacity-50 disabled:pointer-events-none
read-only:bg-surface-2 read-only:border-border
aria-[invalid=true]:border-danger aria-[invalid=true]:ring-1 aria-[invalid=true]:ring-danger
```

- Trocas: `bg-surface` → **`bg-background`** (campo recuado no card); `hover:border-foreground` →
  `hover:border-foreground/70`; `read-only:bg-muted` → `read-only:bg-surface-2`; **`min-w-0`** novo
  (o `datetime-local` e o `<select>` estouram grids sem ele).
- `color-scheme: dark` (no `:root`) deixa o calendário do `datetime-local`, o seletor de cor, o
  spinner do `number` e as barras de rolagem escuros. O autofill do Chrome usa o fundo `background`
  (regra no `theme.css`).
- Textarea: + `min-h-24 py-2.5 resize-y leading-6`. Select: + `appearance-none pr-10 cursor-pointer`
  com chevron `text-muted-foreground` (`text-danger` com erro). As `<option>` herdam o
  `color-scheme` escuro.
- `Label`: `text-sm font-semibold text-foreground`; obrigatório `*` em `text-danger` +
  "(obrigatório)" `sr-only`. Hint `text-sm text-muted-foreground`. Erro `flex items-start gap-1.5
  text-sm font-medium text-danger` com `fa-circle-exclamation`.
- `LanguageSelect`: `bg-surface` → `bg-background`, `hover:border-foreground` →
  `hover:border-foreground/70`.

**InputGroup (addons)**: prefixo `bg-surface-2 border-input text-muted-foreground`; botão anexado =
`outline` (`-ml-px rounded-l-none focus-visible:z-10`).

---

## 3. Checkbox e Radio

- Nativos com `accent-primary` (o check fica magenta com marca escura, automática pelo
  `accent-color` + `color-scheme: dark`), `size-5`, foco no próprio controle.
- **Variante `card`** (tipo de campanha, campos exigidos do login):

```
group relative flex min-h-11 cursor-pointer items-start gap-3 rounded-md border border-input bg-background p-4
transition-colors duration-150 hover:bg-surface-2
has-[:checked]:border-primary has-[:checked]:bg-primary-subtle
has-[:focus-visible]:outline-2 has-[:focus-visible]:outline-offset-2 has-[:focus-visible]:outline-ring
```

  - Ícone em quadro `size-10 rounded-md bg-surface-2 text-accent`; marcado:
    `group-has-[:checked]:bg-primary group-has-[:checked]:text-primary-foreground`.
  - Título `font-semibold`, descrição `text-sm text-muted-foreground` (7,39:1 sobre
    `primary-subtle`).
  - `fa-circle-check text-primary` visível só quando marcado. Seleção = borda + fundo + ícone (não só
    cor).
  - O título nunca quebra palavra por palavra: o grid do passo só vai a 2 colunas com ≥ 258 px por
    cartão (builder-layout.md §4.1).

---

## 4. Card

```
rounded-lg border border-border bg-surface text-surface-foreground shadow-sm
```

| Variante | Classes | Uso |
|---|---|---|
| `default` | as de cima | Painel, passos do construtor |
| `interactive` | `+ transition-colors duration-150 hover:bg-surface-2 hover:border-input` | Card clicável (link no título com `after:absolute after:inset-0`) |
| `highlight` (**substitui `ticket`**) | `brand-edge rounded-lg shadow-pop` (sem `border-*`) | Prêmio, plano recomendado, formulário de inscrição, card de sucesso, 404 |
| `inverted` | `bg-surface-2 text-foreground border-border` (era `bg-secondary`) | Resumo de vencedores, destaque no painel |

`CardHeader` `flex flex-wrap items-start justify-between gap-4 px-5 pt-5 md:px-6 md:pt-6` (no
construtor: `@lg/form:` em vez de `md:`). `CardTitle` `font-display text-lg font-semibold`.
`CardFooter` `border-t border-border`.

`brand-edge` usa `--edge-fill` para o miolo: dentro de um card `surface-2`, aplique
`[--edge-fill:var(--color-surface-2)]`.

---

## 5. Badge

```
inline-flex items-center gap-1.5 rounded-full px-2.5 py-1 text-xs font-semibold whitespace-nowrap
```

| Variante | Classes | Contraste |
|---|---|---|
| `neutral` | `bg-muted text-foreground` | 13,04:1 |
| `primary` | `bg-primary-subtle text-primary` | 5,22:1 |
| `success` | `bg-success-subtle text-success` | ≥ 4,5 (§5.3 de tokens) |
| `warning` | `bg-warning-subtle text-warning` | idem |
| `danger` | `bg-danger-subtle text-danger` | idem |
| `info` | `bg-info-subtle text-info` | idem |
| `points` | `bg-accent text-accent-foreground shadow-pop-sm font-display tabular-nums` (**sem** `border-2 border-foreground`) | 10,4:1 |

O mapeamento de status de campanha (Rascunho, Agendada, Ativa, Encerrada, Pausada, Arquivada) e de
moderação **não muda** (texto + ícone + cor). Selo "Opcional" do stepper: ver §14.

---

## 6. Alert

```
relative flex gap-3 rounded-md border border-l-4 p-4 pr-14 text-sm text-foreground
```

| Variante | Classes | Ícone |
|---|---|---|
| `success` | `border-success/30 border-l-success bg-success-subtle` | `fa-circle-check text-success` |
| `info` | `border-info/30 border-l-info bg-info-subtle` | `fa-circle-info text-info` |
| `warning` | `border-warning/30 border-l-warning bg-warning-subtle` | `fa-triangle-exclamation text-warning` |
| `danger` | `border-danger/30 border-l-danger bg-danger-subtle` | `fa-circle-exclamation text-danger` |

As classes são as mesmas: os `*-subtle` agora são escuros e o texto `foreground` claro passa ≥ 12:1.
Fechar: `ghost size="icon"`.

---

## 7. Toaster (sonner)

- `<SonnerToaster theme="dark" …>` (novo) — mantém os ícones e o `aria-live` do sonner coerentes.
- Classes (`unstyled`): `toast`: `flex w-full items-start gap-3 rounded-md border border-border
  bg-surface-2 p-4 pr-12 text-sm text-foreground shadow-md` (era `bg-surface`; o degrau extra
  separa o toast do card embaixo). `title` `font-semibold`; `description` `text-muted-foreground`;
  barras `border-l-4 border-l-{success|danger|warning|info}`.
- Posição e durações iguais.

---

## 8. Table

```html
<div role="region" tabindex="0" class="relative overflow-x-auto rounded-lg border border-border bg-surface shadow-sm focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-ring">
  <table class="w-full border-collapse text-left text-sm">
    <thead class="bg-muted"> … th: px-4 py-3 text-xs font-semibold uppercase tracking-wide text-muted-foreground
    <tbody class="divide-y divide-border"> … tr: transition-colors duration-150 hover:bg-surface-2
```

- A região tem **`relative`**: sem isso, os `sr-only` (posição absoluta) das células escapam do contêiner de rolagem e criam rolagem horizontal na página (medido no mockup a 375 px: +121 px).
- `hover:bg-muted/60` → `hover:bg-surface-2` (opaco; transparência sobre escuro fica lamacenta).
- Coluna fixa no mobile: `sticky left-0 bg-surface` (no hover da linha, `group-hover:bg-surface-2`).
- `LeaderboardTable`: 1º lugar `bg-accent text-accent-foreground` (sem `border-2
  border-foreground`) + ícone `fa-crown`; demais `bg-surface-2`; "você" `bg-accent-subtle` + texto
  "(você)".

---

## 9. Tabs (genéricas)

Horizontal (páginas de detalhe):

| Parte | Classes |
|---|---|
| `TabsList` | `relative flex gap-1 overflow-x-auto border-b border-border` |
| `Tab` | `relative inline-flex min-h-11 items-center gap-2 whitespace-nowrap border-b-2 border-transparent px-4 text-sm font-medium text-muted-foreground hover:text-foreground aria-selected:border-primary aria-selected:font-semibold aria-selected:text-foreground` |

Vertical (genérica): `rounded-md border-l-4 border-transparent … hover:bg-surface-2
aria-selected:border-primary aria-selected:bg-primary-subtle aria-selected:text-foreground`.

O construtor **não** usa mais estas classes: ele tem o stepper do §14.

---

## 10. Modal, ConfirmModal e scrim

| Parte | Classes |
|---|---|
| `Overlay` | `fixed inset-0 z-50 bg-overlay/70 motion-safe:data-[state=open]:animate-fade-in` (era `/60`) |
| `Content` | `… rounded-lg border border-border bg-surface p-6 text-surface-foreground shadow-lg motion-safe:data-[state=open]:animate-pop-in` (+ `border border-border`: o contorno separa o modal do scrim escuro) |
| `size="full"` (preview no celular) | `bg-background` tela cheia, cabeçalho `bg-surface border-b border-border` |
| `Title` | `font-display text-xl font-semibold pr-12` |

ConfirmModal: ícone `size-12 rounded-full`; `danger` = `bg-danger-subtle text-danger`; `default` =
`bg-primary-subtle text-primary`. Comportamento igual (foco em "Cancelar" no destrutivo,
`alertdialog`).

Drawer (menu móvel do painel e do header público): `bg-surface border-r border-border` (era
`bg-secondary`), overlay `bg-overlay/70`.

---

## 11. DropdownMenu

| Parte | Classes |
|---|---|
| `Content` | `z-50 min-w-56 rounded-md border border-border bg-surface-2 p-1.5 text-sm text-foreground shadow-md motion-safe:data-[state=open]:animate-pop-in` (era `bg-surface`) |
| `Item` | `flex min-h-11 cursor-pointer select-none items-center gap-3 rounded-sm px-3 outline-none data-[highlighted]:bg-muted` |
| `Item` destrutivo | `text-danger data-[highlighted]:bg-danger-subtle` |
| `Label` | `px-3 py-2 text-xs font-semibold uppercase tracking-wide text-muted-foreground` |
| `Separator` | `my-1 h-px bg-border` |

O menu fica um degrau acima de qualquer card (`surface-2`), então não se funde com o que está
embaixo. `muted` no item realçado passa 13:1 com o texto.

---

## 12. Skeleton e Spinner

- Skeleton: `rounded-md bg-muted motion-safe:animate-pulse`. Para `react-loading-skeleton`, passe
  `baseColor="var(--color-muted)"` e `highlightColor="var(--color-surface-2)"` (no
  `SkeletonTheme`), senão ele desenha o cinza claro padrão.
- Spinner: `border-current border-r-transparent`; herda a cor do texto. Igual.

---

## 13. Pagination

- Página atual: `bg-secondary text-secondary-foreground font-bold` + `aria-current="page"` (6,07:1).
- Demais: `ghost size="icon"`; Anterior/Próxima: `outline size="icon"`.
- Resumo "Mostrando 10–18 de 57": `text-muted-foreground`, números `text-foreground`.

---

## 14. Stepper do construtor

Substitui as Tabs "etapas" verticais/horizontais por viewport. Continua sendo **Radix Tabs**
(`role="tablist"`, roving tabindex, ativação automática). Layout e faixas em
[`builder-layout.md`](./builder-layout.md).

### 14.1 Lista

```
role="tablist" aria-label="Passos da campanha" aria-orientation="horizontal|vertical"

horizontal (narrow, medium):
  flex gap-1 overflow-x-auto overscroll-x-contain rounded-lg border border-border bg-surface p-1.5 [scrollbar-width:thin]
vertical (wide, via @builder-wide/builder:):
  flex-col overflow-visible border-0 bg-transparent p-0
```

- Wrapper `relative min-w-0` com o fade de borda (`<span aria-hidden>` absoluto `w-12
  bg-gradient-to-l from-surface to-transparent`, só quando há conteúdo escondido daquele lado).
- A página **nunca** rola na horizontal; quem rola é a lista.
- Ao trocar de passo (clique, teclado, "Próximo", link "Editar" da revisão): `tab.scrollIntoView({
  block: 'nearest', inline: 'center', behavior: reduced ? 'auto' : 'smooth' })`.

### 14.2 Aba

```
group inline-flex min-h-11 shrink-0 items-center gap-2 whitespace-nowrap rounded-md px-3 py-1.5 text-left
text-sm font-medium text-muted-foreground transition-colors duration-150
hover:bg-surface-2 hover:text-foreground
aria-selected:bg-primary-subtle aria-selected:font-semibold aria-selected:text-foreground
focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-ring
@builder-wide/builder:w-full @builder-wide/builder:whitespace-normal @builder-wide/builder:py-2
```

| Parte | Classes | Estado |
|---|---|---|
| Número | `grid size-7 shrink-0 place-items-center rounded-full border border-input text-xs font-semibold tabular-nums` | padrão (borda 5,16:1 sobre surface) |
| | `+ group-aria-selected:border-primary group-aria-selected:bg-primary group-aria-selected:text-primary-foreground` | ativo |
| | `bg-success text-success-foreground` com `fa-check` + `sr-only` "(concluído)" | concluído |
| | `fa-circle-exclamation text-danger` depois do rótulo + `sr-only` "(com erros)" | erro |
| Rótulo | `<span class="flex min-w-0 items-center gap-1.5 @builder-wide/builder:flex-col @builder-wide/builder:items-start @builder-wide/builder:gap-1">` | 1 linha no horizontal; no vertical o selo desce |
| Selo "Opcional" | `rounded-full bg-muted px-1.5 py-px text-xs font-semibold text-muted-foreground` (6,72:1) | texto visível = parte do nome acessível ("Login Opcional") |
| Contador (tarefas, prêmios) | Badge `neutral` `tabular-nums`, `aria-hidden` (o número já está na tela do passo) | — |

- O ícone FontAwesome de cada passo **sai** (o número identifica; economiza 24 px por aba).
- O passo ativo se distingue por fundo + peso + número preenchido, não só cor.
- Alvo ≥ 44 px (`min-h-11`), 1 linha (`whitespace-nowrap`) no horizontal, ≤ 2 linhas no vertical
  (medido: 1 linha + selo).
- Teclado: `←`/`→` no horizontal e `↑`/`↓` no vertical (o `orientation` do Radix vem do hook de
  faixa, builder-layout.md §2.5); `Home`/`End`; `Tab` vai para o painel.

---

## 15. ColorInput

- Amostra `size-11 rounded-l-md border border-r-0 border-input bg-background` com o quadrado
  `size-6 rounded-sm ring-1 ring-foreground/20` (era `border-foreground/20`; o `ring` desenha por fora
  e não come a cor).
- Campo hex `font-mono uppercase bg-background rounded-l-none`.
- **Cor de fundo vazia** = "Padrão da marca": placeholder com esse texto (`placeholder:font-sans
  placeholder:normal-case`) e amostra `bg-brand-gradient`. Vazio é válido.
- Feedback de contraste (tokens.md §8):
  - cor principal: "Contraste com o texto do botão: 6,25:1" em `text-success` com
    `fa-circle-check`; abaixo de 4,5 → `text-warning` "Contraste baixo (3,2:1). A página usa a cor
    padrão." O texto do botão considerado é o de maior contraste entre branco e tinta.
  - cor de fundo: mostra o tom que será usado ("Fundo claro: texto escuro" / "Fundo escuro: texto
    claro") ou o aviso de contraste insuficiente.

---

## 16. FileInput

```
flex min-h-32 cursor-pointer flex-col items-center justify-center gap-2 rounded-lg border-2 border-dashed border-input
bg-background p-6 text-center transition-colors duration-150 hover:border-primary hover:bg-primary-subtle
has-[:focus-visible]:outline-2 has-[:focus-visible]:outline-offset-2 has-[:focus-visible]:outline-ring
```

Barra de progresso: trilho `h-2 rounded-full bg-muted`, preenchimento `bg-brand-gradient` (o
gradiente aqui é decorativo; o valor está em texto e em `aria-valuenow`). Demais estados iguais.

---

## 17. ImageCropper (react-image-crop)

- Área `rounded-md bg-surface-2`.
- `.ReactCrop__crop-selection`: `border: 2px solid var(--color-foreground); box-shadow: 0 0 0
  9999em rgb(7 4 13 / .7)` (scrim `overlay/70`).
- Alças: `var(--color-foreground)` com borda `var(--color-background)`; foco
  `outline: 2px solid var(--color-ring)`.

---

## 18. Layout do app

### 18.1 Sidebar do painel (`Header.tsx`, `lg:` e acima)

```
fixed inset-y-0 left-0 z-30 hidden w-64 flex-col border-r border-border bg-surface text-foreground lg:flex
```

- Topo: `BrandLogo` (`full`, altura 36 px, largura ≥ 112) num link para `/campanhas` com `h-16 px-5`.
- Item: `flex min-h-11 items-center gap-3 rounded-md px-3 text-sm font-medium text-muted-foreground
  hover:bg-surface-2 hover:text-foreground` + foco `outline-ring`.
- **Item ativo**: `aria-current="page" relative bg-surface-2 font-semibold text-foreground
  before:absolute before:inset-y-2.5 before:left-0 before:w-1 before:rounded-full before:bg-accent`,
  ícone `text-accent`. Barra âmbar + fundo + peso (não só cor). Substitui o `bg-accent
  text-accent-foreground` de antes.
- Título de grupo: `px-3 text-xs font-semibold uppercase tracking-wide text-muted-foreground`.
- Rodapé do usuário: `border-t border-border`; Avatar `bg-secondary`.
- O modo `inverse` do `Header.tsx` (texto `secondary-*`, foco `ring-inverse`) deixa de existir:
  sidebar e drawer usam as classes comuns.

### 18.2 Top bar do painel

`sticky top-0 z-30 flex h-16 items-center gap-3 border-b border-border bg-background/95 px-4
backdrop-blur-sm` (era `bg-surface/95`). Abaixo de `lg`: botão de menu + `BrandLogo` `full` (112 px)
ou `mark` (< 360 px de viewport).

### 18.3 Header público e Footer

- Header público: `sticky top-0 z-40 h-16 border-b border-border bg-background/90 backdrop-blur-md`,
  `BrandLogo` `full` à esquerda (altura 32–36 px). Link ativo: `font-semibold text-foreground` +
  sublinhado 2 px `decoration-primary`. Resto igual ao §28 arquivado.
- Footer: `border-t border-border bg-surface text-foreground` (era `bg-secondary`). Links
  `text-muted-foreground hover:text-foreground hover:underline`; títulos de coluna
  `text-xs uppercase tracking-wide text-muted-foreground`; marca = `BrandLogo` `full` (substitui o
  texto "Viralt."). Uma faixa de 2 px `bg-brand-gradient` no topo do footer é opcional (decorativa).
- CTA final da home (`HomePage/index.tsx`): `rounded-xl bg-brand-gradient-warm text-on-gradient`,
  subtítulo também `text-on-gradient` (4,57:1 no pior ponto), botão `bg-background text-foreground
  hover:bg-surface` com foco `outline-ring-inverse` (o anel fica sobre o gradiente claro).

---

## 19. Editor rico (Quill) — sobrescrita escura

Bloco CSS do componente (Quill gera o próprio DOM, por isso variáveis e não classes):

| Alvo | Regra |
|---|---|
| Wrapper | `rounded-md border border-input bg-background focus-within:outline-2 focus-within:outline-offset-2 focus-within:outline-ring` |
| `.ql-toolbar.ql-snow` | `border:0; border-bottom:1px solid var(--color-border); background: var(--color-surface-2); display:flex; flex-wrap:wrap` |
| Botões da toolbar | `2.75rem` mínimo; hover `background: var(--color-muted)`; ativo `color: var(--color-primary)` sobre `var(--color-primary-subtle)` |
| `.ql-stroke` / `.ql-fill` | `stroke`/`fill: var(--color-foreground)`; ativo `var(--color-primary)` |
| `.ql-picker-options` | `background: var(--color-surface-2); border-color: var(--color-border); color: var(--color-foreground)` |
| `.ql-editor` | `color: var(--color-foreground); min-height: 12rem` |
| placeholder | `color: var(--color-muted-foreground); font-style: normal` |
| `.ql-tooltip` (link) | `background: var(--color-surface-2); color: var(--color-foreground); border: 1px solid var(--color-border); box-shadow: var(--shadow-md)`, input interno `bg-background` |

**Conteúdo rico na página pública** (descrição, regulamento): bloco `rounded-lg bg-surface p-5
text-foreground` com estilos de prosa nos tokens (`a` em `text-link underline`, `strong` em
`text-foreground`, listas com marcador `text-muted-foreground`). Cores inline do organizador são
mantidas; o fundo `surface` fixo garante que o texto padrão passe. Cores inline escuras do
organizador podem ficar com contraste baixo sobre o escuro: o editor do construtor mostra um aviso
quando o organizador escolher cor de texto com < 4,5:1 contra `surface` (decisão em aberto, ver
README).

---

## 20. `BrandLogo`

Componente único da marca (research R5). Contrato em
`specs/006-logo-brand-redesign/contracts/frontend-ui.md`.

| Prop | Valores | Padrão |
|---|---|---|
| `variant` | `full` (símbolo + escrita) · `mark` (só o símbolo) | `full` |
| `tone` | `dark-bg` (escrita branca, original) · `light-bg` (escrita `#1A1030`) | `dark-bg` |
| `className` | controla a **altura** (`h-8`, `h-9`…); a largura é automática | — |

**Arquivos** (`frontend/public/assets/brand/`, gerados em `docs/design/brand/`):

| variant / tone | `src` | `srcSet` | `width`×`height` intrínsecos |
|---|---|---|---|
| `full` / `dark-bg` | `viralt-logo.png` | `viralt-logo@2x.png 2x` | 160×48 |
| `full` / `light-bg` | `viralt-logo-light.png` | `viralt-logo-light@2x.png 2x` | 160×48 |
| `mark` (qualquer tone) | `viralt-mark.png` | `viralt-mark@2x.png 2x` | 56×48 |

- `<img alt={VITE_PROJECT_NAME || 'Viralt'} width height decoding="async" class="w-auto {h-*}">`.
  `width`/`height` explícitos evitam layout shift; a altura real vem da classe. Nada de
  `object-fit` que distorça.
- `mark` ignora `tone` (o símbolo funciona nos dois fundos).
- Mínimos: `full` ≥ 112 px de largura (≥ `h-[34px]`); `mark` ≥ 24 px de altura. Respiro 0,35× a
  altura exibida (brand/README.md §3.1).

**Onde usar**

| Lugar | variant | tone | Altura |
|---|---|---|---|
| Sidebar do painel | `full` | `dark-bg` | `h-9` (36 px) |
| Top bar móvel do painel / header público | `full` (`mark` < 360 px de viewport) | `dark-bg` | `h-8`/`h-9` |
| Telas de autenticação (login, cadastro, recuperação, redefinição) | `full` | `dark-bg` | `h-10` (40 px), centralizada acima do card |
| Home (hero / header) | `full` | `dark-bg` | `h-9` header; o hero não repete a logo |
| Footer | `full` | `dark-bg` | `h-9` |
| "feito com" da página pública e do widget | `full` | conforme o fundo da campanha: `dark-bg` (padrão da marca ou conjunto escuro) ou `light-bg` (conjunto claro) | `h-[34px]` (mínimo) |
| Avatar de marca, sidebar recolhida, favicon em tela | `mark` | — | `h-6`+ |

No link da home: `<a href="/" aria-label="…">` não é necessário, porque o `alt` da imagem nomeia o
link. Ao lado do nome em texto: `alt=""`.

---

## 21. Padrões públicos (página da campanha, widget, preview)

Todos dentro de `CampaignPageView` (container queries `@…/page`, igual à feature 005).

| Padrão | Classes no escuro |
|---|---|
| Hero | `data-tone="dark"` na própria `<section>` (texto claro sobre o scrim em qualquer tom de campanha) + `relative isolate overflow-hidden rounded-xl` (sem `border-2 border-foreground`), foto + scrim `bg-gradient-to-b from-overlay/10 via-overlay/70 to-overlay/90`; fallback sem foto `bg-surface-2` com o símbolo decorativo. Selo de tipo `bg-accent text-accent-foreground`. h1 `font-display font-bold` |
| CountdownTimer | blocos `rounded-md bg-surface-2 text-foreground` (era `bg-secondary`), número `font-display text-3xl font-bold tabular-nums`, rótulo `text-muted-foreground` |
| Formulário de inscrição | Card `highlight` (`brand-edge shadow-pop p-5`); CTA `primary lg pop fullWidth` |
| Estado de sucesso | Card `highlight`; ícone `size-14 rounded-full bg-accent text-accent-foreground shadow-pop-sm` com `motion-safe:animate-rise-in`; "**N pontos**" em `font-display text-4xl font-bold tabular-nums text-gradient-brand`; `perforation`; link de indicação `read-only` |
| `EntryMethodCard` | base `rounded-lg border border-border bg-surface`; obrigatória `border-primary` + selo "Obrigatória" sólido `bg-primary text-primary-foreground` (não o Badge `primary` suave: tokens.md §8.3); ícone `size-11 rounded-md bg-surface-2 text-accent`; ação `accent` (sem borda); concluída `bg-success-subtle` + `text-success`; bloqueada `bg-surface-2 text-muted-foreground` + `fa-lock` e o texto "Inscreva-se para liberar" (sem `opacity`, que derrubaria o contraste) |
| `PrizeCard` | Card `highlight` (sem `ticket`): imagem `h-36 w-full object-cover rounded-t-[calc(var(--radius-lg)-2px)]`, `perforation`, posição `text-xs font-semibold uppercase tracking-wide text-foreground`, título `font-display text-lg font-semibold`. O `style={{'--ticket-at'}}` sai |
| Ranking | ver Table §8 |
| Regra da área da campanha | sem `text-primary` e sem `bg-primary-subtle` + `text-primary` (a cor do organizador é só preenchimento, tokens.md §8.3) |
| Link de texto (regulamento, indicação) | `text-link underline underline-offset-2 hover:text-link-hover` (era `text-primary`) |
| Avatar-letra da campanha (sem logo) | `bg-accent text-accent-foreground font-display` (sem `border-2 border-foreground`) |
| "feito com Viralt" | `text-xs text-muted-foreground` + `BrandLogo` (tone pelo fundo) |

**Fundo do organizador**: o contêiner raiz da campanha recebe `data-tone` e
`--color-background` (tokens.md §8). Dentro dele, todas as classes acima continuam iguais: os tokens
mudam de valor sozinhos.

**Widget**: `html`/`body` em `bg-background` (contrato `viralt-resize`, sem `min-h-dvh`); contêiner
`rounded-xl border border-border bg-surface` (sem `border-2 border-foreground shadow-pop`), faixa de
2 px `bg-brand-gradient` no topo; rodapé `bg-surface-2` com idioma e "feito com".

---

## 22. Avatar, List e PageContainer

- Avatar: `bg-secondary text-secondary-foreground` (iniciais). Igual.
- List: `divide-y divide-border`; item clicável `hover:bg-surface-2`.
- PageContainer: variantes iguais; **novo uso** no construtor `className="max-w-[96rem]"`
  (builder-layout.md §2.4). Recomendado `@container/page` no `default`.
- Página 404: Card `highlight` centralizado (sem `ticket`/`border-2 border-foreground`), ícone em
  `bg-accent text-accent-foreground shadow-pop-sm`, `perforation`.

---

## Apêndice A: migração de classes

Busca feita em `frontend/src` (sem testes). Trocar conforme a tabela; o resto do código não precisa
mudar porque os nomes de token são os mesmos.

| Arquivo | Trocar | Por |
|---|---|---|
| `Components/ui/Button.tsx` | `popClasses`: remover `border-2 border-foreground` e `motion-safe:active:shadow-pop-sm`; `outline`: `bg-surface hover:bg-muted` | `shadow-pop motion-safe:hover:-translate-y-0.5 motion-safe:active:translate-y-0`; `bg-transparent hover:bg-surface-2` |
| `Components/ui/Card.tsx` | variante `ticket` (`ticket rounded-lg border-2 border-foreground … shadow-pop`); `inverted` (`bg-secondary … border-secondary`) | renomear `ticket` → `highlight`: `brand-edge rounded-lg text-surface-foreground shadow-pop`; `inverted`: `bg-surface-2 text-foreground border-border` |
| `Components/ui/Badge.tsx` | `points`: `border-2 border-foreground` | remover a borda |
| `Components/ui/Field.tsx` | `bg-surface`, `hover:border-foreground`, `read-only:bg-muted` | `bg-background min-w-0`, `hover:border-foreground/70`, `read-only:bg-surface-2` |
| `Components/ui/ColorInput.tsx` | amostra `border border-foreground/20` | `ring-1 ring-foreground/20`; placeholder "Padrão da marca" |
| `Components/ui/Modal.tsx`, `ConfirmModal.tsx` | `bg-overlay/60` | `bg-overlay/70`; `Content` + `border border-border` |
| `Components/ui/DropdownMenu.tsx` | `Content` `bg-surface` | `bg-surface-2` |
| `Components/ui/Table.tsx` | `hover:bg-muted/60` | `hover:bg-surface-2` |
| `Components/ui/Tabs.tsx` | vertical `hover:bg-muted` | `hover:bg-surface-2`; o construtor passa a usar o stepper (§14) |
| `Components/ui/Toaster.tsx` | sem `theme`; toast `bg-surface` | `theme="dark"`; `bg-surface-2` |
| `Components/ui/Skeleton.tsx` / `SkeletonPage.tsx` | `react-loading-skeleton` com cores padrão | `SkeletonTheme baseColor="var(--color-muted)" highlightColor="var(--color-surface-2)"` |
| `Components/Header.tsx` | sidebar e drawer `bg-secondary text-secondary-foreground`; itens `text-secondary-muted-foreground hover:bg-secondary-hover`; ativo `bg-accent text-accent-foreground`; foco `outline-ring-inverse`; `bg-overlay/60`; texto "Viralt." | `bg-surface text-foreground border-r border-border`; `text-muted-foreground hover:bg-surface-2 hover:text-foreground`; ativo do §18.1; `outline-ring`; `bg-overlay/70`; `BrandLogo` |
| `Components/Footer.tsx` | `bg-secondary`, `text-secondary-muted-foreground` (5×), `hover:bg-secondary-hover`, `outline-ring-inverse` (4×), `border-secondary`, marca em texto | `bg-surface border-t border-border`, `text-muted-foreground`, `hover:bg-surface-2`, `outline-ring`, `border-border`, `BrandLogo` |
| `Components/Functions.tsx` | `text-secondary-foreground hover:bg-secondary-hover focus-visible:outline-ring-inverse`, `bg-secondary` | `text-foreground hover:bg-surface-2 focus-visible:outline-ring`, `bg-surface-2` |
| `Components/CountdownTimer` | `bg-secondary`, `text-secondary-muted-foreground` | `bg-surface-2 text-foreground`, `text-muted-foreground` |
| `Components/CampaignPreview` | moldura `border-secondary bg-secondary`, alto-falante `bg-secondary-hover`, `outline-ring-inverse`, avatar-letra `border-2 border-foreground`, larguras por `xl:`/`2xl:` | builder-layout.md §5; `outline-ring`; sem borda |
| `Components/CampaignPageView` | hero/vídeo `border-2 border-foreground bg-secondary shadow-pop` (2×); cards `border-2 border-foreground … shadow-pop` (2×); ícone de sucesso `border-2 border-foreground … shadow-pop-sm`; `text-primary` em links (3×) | §21 |
| `Components/PrizeCard` | `ticket … border-2 border-foreground … shadow-pop`, `--ticket-at` | Card `highlight` (§21) |
| `Components/EntryMethodCard` | `active`: `border-2 border-foreground shadow-pop-sm` | `bg-accent text-accent-foreground shadow-pop-sm hover:bg-accent-hover` |
| `Components/EntryActionPicker` | item `border-2 border-foreground … shadow-pop-sm hover:bg-primary-subtle` | `border border-input bg-background hover:bg-primary-subtle hover:border-primary` |
| `Components/LeaderboardTable` | 1º `border-2 border-foreground bg-accent` | `bg-accent text-accent-foreground` + `fa-crown` |
| `Components/LanguageSelect` | `bg-surface … hover:border-foreground` | `bg-background … hover:border-foreground/70` |
| `Components/GalleryGrid` | fundo `bg-secondary`, ícone `text-secondary-foreground` | `bg-surface-2`, `text-muted-foreground` |
| `Components/CampaignJoinForm` | link `text-primary` | `text-link hover:text-link-hover` |
| `Pages/PublicCampaignPage` | avatar-letra `border-2 border-foreground bg-accent` | `bg-accent` (sem borda); `data-tone` no contêiner |
| `Pages/WidgetPage` | contêiner `border-2 border-foreground shadow-pop`; rodapé `bg-secondary border-secondary text-secondary-muted-foreground` | §21 (Widget) |
| `Pages/Error404Page` | `ticket … border-2 border-foreground … shadow-pop`; ícone `border-2 border-foreground` | §22 |
| `Pages/HomePage/Hero.tsx` | 5× `border-2 border-foreground`, `ticket` (bilhete flutuante), `bg-secondary`, `text-secondary-muted-foreground` | ver mockups/home.html: `brand-edge`, sem bilhete rotacionado, `text-gradient-brand` na palavra-chave |
| `Pages/HomePage/Features.tsx` | `ticket` nos 3 passos; ícones `border-2 border-foreground … shadow-pop-sm` | `rounded-lg border border-border bg-surface`; ícone `bg-surface-2 text-accent` |
| `Pages/HomePage/index.tsx` (CTA final) | `bg-secondary`, `text-secondary-muted-foreground`, `outline-ring-inverse` | §18.3 |
| `Pages/CampaignBuilderPage/index.tsx` e `steps/*.tsx` | grids `md:/xl:/2xl:`, `useMediaQuery(LG/XL)`, ícone do estado vazio `border-2 border-foreground` | builder-layout.md |
| `Pages/CampaignBuilderPage/steps/ReviewStep.tsx` | amostra `border border-foreground/20` | `ring-1 ring-foreground/20` |
| `src/index.tsx` | `@fontsource-variable/bricolage-grotesque` | `@fontsource-variable/fredoka` |
| `index.html` / `public/manifest.json` | `theme-color #c2185b`; manifest do CRA | `#120B1F`; brand/README.md §1 |
