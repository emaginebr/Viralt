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

Campos de **imagem** do construtor (logo, capa, fundo, prêmio) usam o `ImageUpload` (§23), feito
sobre este componente.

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

> **Layout compacto (desktop e celular)**: a disposição das seções, o hero, o contador, o estado de
> sucesso e os cartões de tarefa e de prêmio da página pública passam a seguir o
> [§40](#40-página-da-campanha-compacta) e [`campaign-page-layout.md`](./campaign-page-layout.md)
> (implementado em 09/12/2026). As cores abaixo continuam valendo; o widget segue esta tabela.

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
`--color-background` (tokens.md §8).

**Imagem de fundo** (feature 007): camada de imagem + camada de cor atrás do conteúdo, e o header,
os títulos de seção e o rodapé passam a ficar em superfícies sólidas. Ver §24. Dentro dele, todas as classes acima continuam iguais: os tokens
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

## 23. ImageUpload (feature 007, D1)

Campo único de imagem do construtor: **logo**, **capa**, **fundo** (passo Aparência) e **imagem do
prêmio** (passo Prêmios). Feito sobre o `FileInput` (§16): mesma dropzone, mesmo `<input
type="file">` visualmente oculto e focável. Contrato de props em
`specs/007-image-upload/contracts/frontend-ui.md`. Mockup de todos os estados em
[`mockups/builder.html`](./mockups/builder.html) (quadro F).

**Regras fixas**

- **Não existe campo de URL.** Nenhum `input[type=url]`, nenhum "colar link". Um link legado salvo
  aparece como miniatura com "Trocar" e "Remover" (FR-016).
- Aceita `image/jpeg, image/png, image/gif, image/webp` (atributo `accept` com esses quatro tipos),
  até **5 MB**. Validação no cliente antes de enviar; o servidor continua sendo a fonte da verdade.
- Um arquivo por vez (sem `multiple`).
- Todos os alvos ≥ 44 px (`min-h-11`), foco visível (`outline-ring`), operável só por teclado.
- Só tokens do tema. Nada de hex no `.tsx`.

### 23.1 Anatomia

```
<div class="@container flex min-w-0 flex-col gap-1.5" aria-busy={uploading}>
  <span id="{id}-label" class="text-sm font-semibold text-foreground">{label}</span>
  [ zona: vazio | arrastando | enviando | com imagem ]   ← um só bloco, troca por estado
  <p id="{id}-hint" class="text-sm text-muted-foreground">{hint}</p>
  [ Alert danger id="{id}-error" ]                         ← só no estado de erro
  <p class="sr-only" aria-live="polite">{anúncio}</p>
</div>
```

- `<input type="file" id={id} accept="…" class="sr-only" aria-labelledby="{id}-label"
  aria-describedby="{id}-hint [{id}-error]" aria-invalid={!!error}>`. O nome acessível do input é
  o rótulo do campo ("Logo"), não o texto da dropzone.
- O `hint` vem sempre **antes** de qualquer erro e fica visível em todos os estados (formatos,
  limite e tamanho recomendado por uso; textos no §26).

### 23.2 Estados

| Estado | Bloco | Classes / conteúdo |
|---|---|---|
| **Vazio** | `<label htmlFor={id}>` (dropzone) | `group flex cursor-pointer flex-col items-center justify-center gap-2 rounded-lg border-2 border-dashed border-input bg-background p-5 text-center transition-colors duration-150 hover:border-primary hover:bg-primary-subtle has-[:focus-visible]:outline-2 has-[:focus-visible]:outline-offset-2 has-[:focus-visible]:outline-ring` + altura por `aspect` (§23.3). Dentro: ícone `fa-image text-2xl text-muted-foreground` (`aria-hidden`); pseudo-botão `inline-flex min-h-11 items-center gap-2 rounded-md border border-input bg-surface px-4 text-sm font-semibold text-foreground group-hover:border-primary` com `fa-arrow-up-from-bracket` + "Escolher imagem"; linha `text-sm text-muted-foreground` "ou arraste aqui". O input fica dentro do `<label>` |
| **Arrastando** (`data-dragging`) | mesma dropzone | `+ border-solid border-primary bg-primary-subtle`; ícone vira `fa-arrow-down`; o texto vira "Solte para enviar" (`font-semibold text-foreground`). Mudança de **borda (tracejada → sólida) + texto + ícone**, não só cor. Também vale ao arrastar sobre o estado **com imagem** (o cartão ganha `border-primary bg-primary-subtle` e o texto "Solte para trocar") |
| **Enviando** | cartão `flex flex-col gap-3 rounded-lg border border-border bg-surface-2 p-3 @sm:flex-row @sm:items-center` | miniatura **local** (`URL.createObjectURL(file)`, revogada ao sair do estado) no quadro do `aspect` com véu `bg-surface-2/70` e `Spinner` centralizado (`aria-hidden`); nome do arquivo `truncate text-sm font-semibold`; linha `text-sm text-muted-foreground tabular-nums` "Enviando… 45%"; barra (§23.4); botão **Cancelar** (`outline sm`, `fa-xmark`, `aria-label` "Cancelar envio: {label}") que aborta o `AbortController`. `onUploadingChange(true)` ao entrar, `false` ao sair por qualquer caminho (sucesso, erro, cancelamento, desmontagem) |
| **Com imagem** | cartão `flex flex-col gap-3 rounded-lg border border-border bg-surface-2 p-3 @sm:flex-row @sm:items-center` | miniatura (§23.3) com `alt="{label}: imagem atual"`; bloco `min-w-0 flex-1`: nome `truncate text-sm font-semibold text-foreground` (com `title`), meta `text-sm text-muted-foreground`; ações `grid grid-cols-2 gap-2 @sm:flex @sm:shrink-0`: **Trocar** (`outline sm`, `fa-arrows-rotate`, `aria-label` "Trocar {label}") que chama `inputRef.click()`; **Remover** (`ghost sm`, `fa-trash-can`, `aria-label` "Remover {label}") que chama `onChange(null)` sem confirmação (nada é apagado antes de salvar a campanha). Neste estado o input recebe `tabIndex={-1}` (o foco vai para "Trocar"; sem parada dupla) |
| **Erro** | Alert `danger` (§6) logo abaixo do `hint`, `id="{id}-error"` | o bloco de cima **mantém o valor anterior** (vazio continua vazio; com imagem continua com a imagem antiga). Texto do motivo (§26.3). Se o erro for de rede/servidor e o arquivo ainda existir: botão `outline sm` **Tentar de novo** dentro do Alert. O Alert fecha (`ghost icon`) ou some na próxima tentativa. Input com `aria-invalid="true"` e `aria-describedby` incluindo o erro. O Alert **não** tem `role="alert"` (o anúncio sai pela região `aria-live` do componente, sem anúncio duplo) |
| **Desabilitado** | qualquer bloco | `opacity-50 pointer-events-none` no componente, `disabled` no input e nos botões. O `hint` continua legível para o leitor de tela (isento pela 1.4.3) |

**Imagem legada (link `http(s)` salvo)**: estado **com imagem**, nome "Imagem atual", meta "Imagem
por link (antiga)". Sem campo de texto. Se a miniatura falhar ao carregar
(`onError`), o quadro mostra `fa-triangle-exclamation text-warning` sobre `bg-muted` e a meta vira
"Não foi possível carregar a imagem atual."; "Trocar" e "Remover" continuam.

**Nome exibido**: arquivo recém-enviado = nome original do arquivo (guardado no estado do
componente); imagem que veio da campanha salva = "Imagem atual", com a meta "Salva com a campanha" (a chave
`campaigns/…/{guid}.ext` não é mostrada); recém-enviada = meta "Enviada agora".

### 23.3 Proporção por uso (`aspect`)

| `aspect` | Uso | Dropzone vazia | Miniatura | Ajuste |
|---|---|---|---|---|
| `logo` | logo da campanha | `min-h-28` | `h-16 w-32` | `object-contain p-1` sobre `bg-transparency-grid` (mostra transparência, sem fundo branco artificial) |
| `cover` | imagem de capa (topo da página, widget, `og:image`) | `min-h-36` + `aspect-video` no `@sm` | `aspect-video w-full @sm:w-40` | `object-cover` sobre `bg-muted` |
| `background` | imagem de fundo da página | `min-h-36` | `aspect-[3/2] w-full @sm:w-36` | `object-cover` sobre `bg-muted` |
| `square` | imagem do prêmio (padrão) | `min-h-28` | `size-24` | `object-cover` sobre `bg-transparency-grid` |

Quadro da miniatura: `relative shrink-0 overflow-hidden rounded-md ring-1 ring-border`. A
miniatura usa `width`/`height` ou `aspect-*` explícitos (sem layout shift) e `loading="lazy"`
fora do passo ativo. Imagens enormes (8000 × 6000 px) cabem no quadro pelo `object-*`; nada estoura
o layout. O componente é `@container` próprio: abaixo de 384 px (`@sm`) a miniatura fica em cima e
as ações viram uma grade de 2 colunas de largura total (alvos largos no celular).

### 23.4 Progresso

```
<div role="progressbar" aria-labelledby="{id}-label" aria-valuemin="0" aria-valuemax="100"
     aria-valuenow="45" aria-valuetext="45%" class="h-2 w-full overflow-hidden rounded-full bg-muted">
  <div class="h-full origin-left rounded-full bg-brand-gradient transition-transform duration-150"
       style="transform: scaleX(0.45)"></div>
</div>
```

- Anima só `transform` (nunca `width`); com `prefers-reduced-motion` a rede de segurança do tema
  zera a transição.
- Sem `lengthComputable`: omite `aria-valuenow`/`aria-valuetext`, a barra fica cheia com
  `motion-safe:animate-pulse` e o texto vira "Enviando…".
- O gradiente é decorativo; o valor está no texto "45%" e no `aria-valuenow`.

### 23.5 Teclado, foco e anúncios

| Ação | Comportamento |
|---|---|
| `Tab` | vazio: para no input (anel desenhado na dropzone via `has-[:focus-visible]`); enviando: "Cancelar"; com imagem: "Trocar" → "Remover"; erro: + "Tentar de novo" e fechar do Alert |
| `Enter` / `Espaço` no input | abre o seletor de arquivos (nativo) |
| Arrastar | atalho; nunca a única forma (o seletor faz tudo) |
| Envio concluído | foco vai para **Trocar** (o input de onde veio o foco virou `tabIndex=-1`) |
| Cancelar | foco volta para o input/dropzone (ou para "Trocar", se havia imagem antes) |
| Remover | foco vai para o input da dropzone vazia |
| Erro | o foco **não** se move; o Alert entra no `aria-describedby` do input |

Região `<p class="sr-only" aria-live="polite">` própria do componente (uma por campo). Mensagens
(texto em §26.4): início do envio, sucesso, cancelamento, remoção e erro. O progresso **não** é
anunciado a cada passo (o `progressbar` já informa quem consultar).

### 23.6 No construtor

- O `index.tsx` soma os envios em andamento (`onUploadingChange`). Com algum em andamento,
  "Salvar", "Publicar" e "Próximo: Revisar" ficam `disabled` e aparece, ao lado deles, a dica
  `text-sm text-muted-foreground` com `fa-spinner motion-safe:animate-spin`: "Aguarde o envio das
  imagens terminar para salvar." (texto também no `aria-describedby` dos botões).
- **Prêmios**: um `ImageUpload aspect="square"` por prêmio, rótulo "Imagem do prêmio".
- **Revisão**: miniaturas no lugar do texto do link: logo `h-12 w-24 object-contain
  bg-transparency-grid`, capa `aspect-video w-32`, fundo `aspect-[3/2] w-28` + texto do modo e da
  camada ("Cobrir · camada Média"), prêmios `size-12`; todas `rounded-md ring-1 ring-border
  object-cover` (logo `object-contain`). Sem imagem: "Não definida" em `text-muted-foreground`.

---

## 24. Fundo da campanha: imagem, modo e camada (feature 007, D2)

Vale para a página pública (`PublicCampaignPage`), o widget (`WidgetPage`) e o preview do
construtor (`CampaignPreview` → `CampaignPageView`). Tokens em [`tokens.md` §8.4](./tokens.md#84-imagem-de-fundo-da-campanha-feature-007).
Mockup em [`mockups/public-campaign.html`](./mockups/public-campaign.html) (quadros E–H).

### 24.1 Camadas (de baixo para cima)

1. **Cor de fundo** do contêiner raiz da campanha: `bg-background` (cor do organizador inline pelo
   `campaignTheme`, ou o padrão do tom). Aparece enquanto a imagem carrega e se ela falhar (FR-009).
2. **Imagem**: `background-image` de uma `div` decorativa (não `<img>`: não há texto alternativo
   e não entra na ordem de leitura).
3. **Camada** (`BgOverlay`): `div` em `bg-background` com `opacity-(--overlay-*)`. A cor é a do tom
   ativo (`--color-background`), então clareia no tom claro e escurece no escuro sem nenhuma lógica
   no `.tsx`. Em **Nenhuma** a `div` não é renderizada.
4. **Conteúdo**, sempre em superfícies sólidas (§24.3).

```html
<!-- raiz da campanha: acrescenta `relative isolate` (o resto continua igual) -->
<div class="relative isolate flex min-h-dvh flex-col bg-background text-foreground" data-tone="…" style="--color-background:…">
  <div aria-hidden="true" class="pointer-events-none absolute inset-0 -z-10 overflow-hidden">
    <div class="absolute inset-0 {classes do modo}" style="background-image:url(&quot;{bgImageUrl}&quot;)"></div>
    <div class="absolute inset-0 bg-background opacity-(--overlay-medium)"></div>
  </div>
  … header, main, footer …
</div>
```

- `isolate` cria o contexto de empilhamento: o `-z-10` fica acima da cor da raiz e abaixo do
  conteúdo, sem vazar para fora.
- A `url` vai entre aspas duplas, com `"` e `\` escapados, montada a partir do `bgImageUrl`
  resolvido (chave da plataforma ou link legado).
- `inset-0` + `overflow-hidden`: a imagem nunca cria rolagem horizontal, em nenhum modo, de 320 a
  1920 px (SC-005). Nada de `100vw`.

### 24.2 Modos (`BgImageMode`)

| Modo | Rótulo | Classes da camada de imagem | Comportamento |
|---|---|---|---|
| 1 Cover (**padrão**) | "Cobrir" | `bg-cover bg-center bg-no-repeat` | Cobre toda a área da campanha sem distorcer e rola com a página. Em páginas muito altas a imagem é ampliada e recortada; o `hint` recomenda ≥ 1920 px |
| 2 Tile | "Repetir em mosaico" | `bg-auto bg-repeat bg-top-left` | Repete a imagem no **tamanho natural** (sem `background-size`), a partir do canto superior esquerdo. Imagem maior que a página = uma peça só, recortada. Ideal para texturas e padrões pequenos |
| 3 Fixed | "Fixa ao rolar" | `bg-cover bg-center bg-no-repeat campaign-bg-fixed` | A imagem fica parada (relativa à janela) enquanto o conteúdo rola. **Queda no toque**: `campaign-bg-fixed` troca para `scroll` em `(hover: none), (pointer: coarse)` (iOS ignora `fixed`, Android repinta com atraso); aí fica igual a **Cobrir** |

**Onde cada modo vale**

| Superfície | Cobrir | Mosaico | Fixa ao rolar |
|---|---|---|---|
| Página pública | como acima | como acima | como acima (com a queda no toque) |
| Widget (`iframe` que cresce com o conteúdo) | camada atrás do cartão do widget (aparece na margem `p-3`/`sm:p-4` do `body`) | idem | renderiza como **Cobrir** (num `iframe` da altura do conteúdo, "fixo" não tem efeito útil) |
| Preview do construtor | na raiz do `CampaignPageView` do preview | idem | renderiza como **Cobrir** (o preview não pode usar `fixed`, builder-layout.md §5) + nota sob o preview: "No preview o fundo rola junto. Na página publicada ele fica parado ao rolar (exceto em celulares)." |

### 24.3 Regra: todo conteúdo em superfície sólida

**Com imagem de fundo definida**, nenhum texto, ícone informativo ou controle da área da campanha
fica direto sobre o fundo. O que hoje fica direto sobre `bg-background` passa a ficar numa
superfície. **Sem imagem**, nada muda (o `campaignTheme` já garante ≥ 4,5:1 sobre a cor do
organizador, tokens.md §8.1).

| Onde | Hoje (texto direto no fundo?) | Com imagem de fundo |
|---|---|---|
| Header público (`PublicCampaignPage`): logo, título da campanha, `LanguageSelect` | **sim** | `<header>` vira faixa `border-b border-border bg-surface shadow-sm`, largura total; o miolo continua `mx-auto flex h-16 w-full max-w-xl …` |
| Hero (título, descrição, selo de status) | não: `data-tone="dark"` com `bg-surface-2` ou capa + scrim | **sem mudança** (a capa tem scrim próprio; sem capa, `bg-surface-2` escuro sólido) |
| Vídeo | não (`bg-surface-2`, sem texto) | sem mudança |
| Status/contagem, inscrição, sucesso, regulamento | não (`bg-surface` / `brand-edge`) | sem mudança (sugestão: `shadow-md` no status e no regulamento, para separar da foto) |
| Seção **Tarefas**: título h2, "x de y concluídas", "Inscreva-se para liberar…", vazio | **sim** | a `<section>` vira painel `rounded-xl border border-border bg-surface p-4 shadow-md @sm/page:p-5`. Os cartões de tarefa continuam com as classes deles (`bg-surface` + `border`, `bg-success-subtle`, `bg-surface-2`) |
| Seção **Prêmios**: título h2 | **sim** | mesmo painel; `PrizeCard` (`brand-edge`) dentro dele sem mudança |
| Seção **Ranking**: título h2 | **sim** | mesmo painel; a tabela (`bg-surface`) dentro dele sem mudança |
| Rodapé "feito com Viralt" (página pública) | **sim** | `<footer>` vira faixa `border-t border-border bg-surface`; o logo segue `brandLogoToneFor` (a superfície é do mesmo tom) |
| Widget | não: tudo dentro do cartão `bg-surface` | sem mudança; a imagem aparece só na margem em volta do cartão |
| Preview: barra com logo + título da campanha (`CampaignPreview`) | **sim** | mesma faixa `bg-surface border-b border-border` do header público |

Como aplicar: `const hasBg = !!campaign.bgImageUrl` (ou o campo resolvido equivalente) e
`cn(hasBg && 'rounded-xl border border-border bg-surface p-4 shadow-md @sm/page:p-5')` nas três
seções; o mesmo para header e footer. **Foco**: todo controle fica a ≥ 10 px da borda da sua
superfície (header `h-16` com o select de 44 px; painéis `p-4`), então o anel (`outline-offset 2px`
+ 2 px) é desenhado sobre a superfície, nunca sobre a foto.

### 24.4 Cor de fundo por baixo

- A raiz da campanha continua `bg-background` (cor escolhida pelo organizador ou padrão do tom).
  Por isso, durante o carregamento e se a imagem falhar, a página mostra a cor e a camada (que tem a
  mesma cor) não muda nada.
- No passo Aparência, a dica da cor de fundo ganha: "Aparece enquanto a imagem de fundo carrega."
  (só quando há imagem de fundo).

### 24.5 Contraste AA de pior caso (independente da imagem)

Como todo texto e controle está numa superfície sólida (§24.3), o contraste **não depende** da
imagem, do modo nem da camada: o pior caso é o pior par texto/superfície de cada conjunto. Valores
WCAG 2.1 calculados (tokens.md §5).

| Elemento | Par | Tom claro | Tom escuro | Mín. |
|---|---|---|---|---|
| Títulos (h2 dos painéis, título no header), texto | `foreground` / `surface` | 18,09:1 | 15,85:1 | 4,5 |
| Texto em cartão interno, tarefa bloqueada | `foreground` / `surface-2` | 16,38:1 | 14,27:1 | 4,5 |
| Texto secundário ("x de y", dicas, "feito com") | `muted-foreground` / `surface` | 8,15:1 | 8,17:1 | 4,5 |
| Texto secundário em `surface-2` / `muted` | `muted-foreground` / `muted` (pior) | 6,85:1 | 6,72:1 | 4,5 |
| Link (regulamento, indicação) | `link` / `surface` | 6,70:1 | 7,88:1 | 4,5 |
| Erro de campo | `danger` / `surface` | 6,57:1 | 6,38:1 | 4,5 |
| Alert / tarefa concluída | `danger`/`danger-subtle`; `success`/`success-subtle` | 5,55:1; 5,36:1 | 5,91:1; 8,57:1 | 4,5 |
| Pontos, ação "Visitar" | `accent-foreground` / `accent` | 10,44:1 | 10,44:1 | 4,5 |
| Botão principal | `primary-foreground` / `primary` (marca; do organizador ≥ 4,5 por tokens.md §8.3) | 5,74:1 (≥ 4,5) | 6,25:1 (≥ 4,5) | 4,5 |
| Campo recuado (`LanguageSelect`, inputs) | `foreground` / `background` (cor do organizador ≥ 4,5 por §8.1) | 16,10:1 (≥ 4,5) | ≥ 4,5 | 4,5 |
| Borda de controle | `input` / `surface` · `surface-2` | 4,09 · 3,71:1 | 5,16 · 4,64:1 | 3 |
| Anel de foco | `ring` / `surface` · `surface-2` | 8,88 · 8,04:1 | 8,34 · 7,51:1 | 3 |
| Hero (título sobre a capa) | `foreground` do conjunto escuro (o hero é sempre `data-tone="dark"`) / scrim `overlay/70+` sobre foto branca | 7,22:1 | 7,22:1 | 4,5 |
| Hero sem capa | `foreground` / `surface-2` escuro | 14,27:1 | 14,27:1 | 4,5 |

**Pior caso geral**: texto 5,36:1 (claro, `success` sobre `success-subtle`) e 5,91:1 (escuro,
`danger` sobre `danger-subtle`); a cor principal do organizador só é aceita com ≥ 4,5:1. Controles:
3,71:1 (claro) e 4,64:1 (escuro). Todos ≥ AA, com qualquer imagem.

**Informativo (a camada não é a garantia)**: o fundo efetivo atrás das superfícies vai de foto
branca a foto preta misturada com a camada. Com o fundo padrão da marca, `foreground` direto sobre
ele daria no pior caso: Nenhuma ~1,1:1; Leve 2,41:1 (claro) / 2,77:1 (escuro); **Média 4,89:1 /
5,45:1**; Forte 8,85:1 / 9,51:1. Ou seja: a camada padrão (Média) já seria AA por si só, mas a
regra §24.3 não depende disso. As bordas dos cartões contra a foto (1,0–1,2:1) são decorativas; a
separação vem da `border` + `shadow-md` + o degrau de superfície.

### 24.6 Testes visuais (aceite)

- 375 e 1280 px, tom claro e escuro, Cobrir/Mosaico/Fixa × Nenhuma/Forte, com uma foto branca e
  uma preta: nenhum texto fora de superfície; sem rolagem horizontal (320–1920 px).
- Bloquear a URL da imagem (DevTools): aparece a cor de fundo.
- iPhone/Android: "Fixa ao rolar" rola junto, sem tremer.
- `forced-colors`: a imagem pode sumir; superfícies e bordas continuam.

---

## 25. Passo Aparência (feature 007, D3)

Mockup: [`mockups/builder.html`](./mockups/builder.html), quadros D (1366 px, faixa medium) e E
(375 px, faixa narrow); o quadro B (1600 px) usa o mesmo passo.

**Estrutura** (de cima para baixo, dentro do card do formulário):

1. `OptionalStepNote` (igual).
2. **Cores**: `fieldset` com `legend` "Cores" (`text-sm font-semibold uppercase tracking-wide
   text-muted-foreground`): Cor principal, Cor secundária, Cor de fundo (grade atual
   `@xl/form:grid-cols-2 @3xl/form:grid-cols-3`).
3. **Imagens**: `fieldset` "Imagens":
   - grade `grid gap-5 @xl/form:grid-cols-2`: `ImageUpload aspect="logo"` (Logo) e
     `ImageUpload aspect="cover"` (Imagem de capa);
   - `ImageUpload aspect="background"` (Imagem de fundo), largura total;
   - **só com fundo definido** (`values.bgImage` não vazio): bloco `grid gap-5 @xl/form:grid-cols-2
     motion-safe:animate-fade-in` com os dois grupos de rádio abaixo e, embaixo dos dois, a nota
     `flex items-start gap-2 rounded-md bg-surface-2 p-3 text-sm text-muted-foreground` com
     `fa-circle-info text-info`: "Textos e botões ficam sempre sobre cartões. A camada só suaviza a
     imagem." Sem fundo, o bloco não é renderizado (os valores de modo/camada continuam no estado,
     com os padrões 1 e 2).
4. **Texto**: `Fonte` (input) e `CSS personalizado` (textarea). O logo sai da linha da fonte.

**Modo** — `fieldset` + `legend` "Exibição do fundo", `RadioGroup` de cartões (variante `card` do
§3, compacta: `p-3`, ícone `size-9`), um por linha:

| Valor | Ícone | Título | Descrição |
|---|---|---|---|
| 1 | `fa-expand` | Cobrir | Cobre a página inteira, sem distorcer. |
| 2 | `fa-table-cells` | Repetir em mosaico | Repete a imagem no tamanho original. Bom para texturas. |
| 3 | `fa-thumbtack` | Fixa ao rolar | A imagem fica parada enquanto a página rola. Em celulares, rola junto. |

**Camada** — `fieldset` + `legend` "Camada sobre a imagem", `RadioGroup` de 4 cartões em
`grid grid-cols-2 gap-2 @md/form:grid-cols-4` (no 2-col `@xl/form` volta a `grid-cols-2`). Cada
cartão: `label` `min-h-11 rounded-md border border-input bg-background p-2 has-[:checked]:border-primary
has-[:checked]:bg-primary-subtle` + foco `has-[:focus-visible]:outline-ring`, com:
- **amostra** `h-12 w-full overflow-hidden rounded-sm ring-1 ring-border` = a imagem enviada em
  `bg-cover` + a `div` da camada naquela opacidade. A amostra recebe o **`data-tone` e o
  `--color-background` da campanha** (mesma saída do `campaignTheme`), então mostra a camada clara
  ou escura de verdade; `aria-hidden`;
- título `text-sm font-semibold` ("Nenhuma", "Leve", "Média", "Forte") e `fa-circle-check
  text-primary` quando marcado (forma + borda + fundo, não só cor).

**Rótulos e foco**: rádios nativos `sr-only` dentro do `label` (como os cartões de tipo de
campanha); setas trocam a opção dentro do grupo.

**Narrow (375 px)**: tudo em uma coluna; os `ImageUpload` usam o layout empilhado (§23.3); camada
em 2 × 2; nenhum alvo abaixo de 44 px; sem rolagem horizontal.

**Preview**: reflete logo, capa e fundo na hora (FR-004), com o modo e a camada escolhidos (Fixa
ao rolar como Cobrir + nota, §24.2).

---

## 26. Textos (pt) da feature 007 (D5)

Fonte para o `react-developer` traduzir em `en` e `es`. Chaves sugeridas entre parênteses
(`imageUpload.*` genéricas; `campaignBuilder.appearance.*` do passo).

### 26.1 Rótulos e dicas dos campos

| Chave | Texto |
|---|---|
| `campaignBuilder.appearance.colorsTitle` | Cores |
| `campaignBuilder.appearance.imagesTitle` | Imagens |
| `campaignBuilder.appearance.textTitle` | Texto |
| `campaignBuilder.appearance.logo` | Logo |
| `campaignBuilder.appearance.logoHint` | JPG, PNG, GIF ou WEBP, até 5 MB. PNG ou WEBP com fundo transparente fica melhor. |
| `campaignBuilder.appearance.cover` | Imagem de capa |
| `campaignBuilder.appearance.coverHint` | Aparece no topo da página e ao compartilhar o link. JPG, PNG, GIF ou WEBP, até 5 MB. Recomendado: 1600 × 900 px. |
| `campaignBuilder.appearance.background` | Imagem de fundo |
| `campaignBuilder.appearance.backgroundHint` | Fica atrás do conteúdo da página. JPG, PNG, GIF ou WEBP, até 5 MB. Recomendado: 1920 px de largura ou mais; para mosaico, uma textura pequena. |
| `campaignBuilder.appearance.bgColorUnderImage` | Aparece enquanto a imagem de fundo carrega. |
| `campaignBuilder.prizes.image` | Imagem do prêmio |
| `campaignBuilder.prizes.imageHint` | JPG, PNG, GIF ou WEBP, até 5 MB. Imagem quadrada fica melhor. |

### 26.2 Estados do componente

| Chave | Texto |
|---|---|
| `imageUpload.choose` | Escolher imagem |
| `imageUpload.orDrag` | ou arraste aqui |
| `imageUpload.dropToUpload` | Solte para enviar |
| `imageUpload.dropToReplace` | Solte para trocar |
| `imageUpload.uploading` | Enviando… {{percent}}% |
| `imageUpload.uploadingIndeterminate` | Enviando… |
| `imageUpload.cancel` | Cancelar |
| `imageUpload.cancelLabel` | Cancelar envio: {{label}} |
| `imageUpload.replace` | Trocar |
| `imageUpload.replaceLabel` | Trocar {{label}} |
| `imageUpload.remove` | Remover |
| `imageUpload.removeLabel` | Remover {{label}} |
| `imageUpload.retry` | Tentar de novo |
| `imageUpload.current` | Imagem atual |
| `imageUpload.justUploaded` | Enviada agora |
| `imageUpload.saved` | Salva com a campanha |
| `imageUpload.legacy` | Imagem por link (antiga) |
| `imageUpload.loadFailed` | Não foi possível carregar a imagem atual. |
| `imageUpload.thumbAlt` | {{label}}: imagem atual |
| `imageUpload.notSet` | Não definida |
| `campaignBuilder.uploadsPending` | Aguarde o envio das imagens terminar para salvar. |

### 26.3 Erros

| Chave | Texto |
|---|---|
| `imageUpload.errorType` | Formato não suportado. Envie uma imagem JPG, PNG, GIF ou WEBP. |
| `imageUpload.errorSize` | A imagem tem {{size}} MB. O limite é 5 MB. |
| `imageUpload.errorMultiple` | Envie uma imagem por vez. |
| `imageUpload.errorNetwork` | Não foi possível enviar a imagem. Verifique a conexão e tente de novo. |
| `imageUpload.errorServer` | Não foi possível enviar a imagem. {{message}} (usa a `mensagem` da API) |
| `imageUpload.errorKeptPrevious` | A imagem anterior foi mantida. (acrescentado ao erro quando havia imagem) |

### 26.4 Anúncios (`aria-live="polite"`)

| Chave | Texto |
|---|---|
| `imageUpload.announceStart` | Enviando {{file}}. |
| `imageUpload.announceSuccess` | Imagem enviada: {{label}}. |
| `imageUpload.announceCancel` | Envio cancelado: {{label}}. |
| `imageUpload.announceRemoved` | Imagem removida: {{label}}. |
| `imageUpload.announceError` | Erro ao enviar {{label}}: {{reason}} |

### 26.5 Modo e camada do fundo

| Chave | Texto |
|---|---|
| `campaignBuilder.appearance.bgModeLegend` | Exibição do fundo |
| `campaignBuilder.appearance.bgMode.cover` | Cobrir |
| `campaignBuilder.appearance.bgMode.coverHint` | Cobre a página inteira, sem distorcer. |
| `campaignBuilder.appearance.bgMode.tile` | Repetir em mosaico |
| `campaignBuilder.appearance.bgMode.tileHint` | Repete a imagem no tamanho original. Bom para texturas. |
| `campaignBuilder.appearance.bgMode.fixed` | Fixa ao rolar |
| `campaignBuilder.appearance.bgMode.fixedHint` | A imagem fica parada enquanto a página rola. Em celulares, rola junto. |
| `campaignBuilder.appearance.bgOverlayLegend` | Camada sobre a imagem |
| `campaignBuilder.appearance.bgOverlay.none` | Nenhuma |
| `campaignBuilder.appearance.bgOverlay.light` | Leve |
| `campaignBuilder.appearance.bgOverlay.medium` | Média |
| `campaignBuilder.appearance.bgOverlay.strong` | Forte |
| `campaignBuilder.appearance.bgNote` | Textos e botões ficam sempre sobre cartões. A camada só suaviza a imagem. |
| `campaignBuilder.preview.fixedNote` | No preview o fundo rola junto. Na página publicada ele fica parado ao rolar (exceto em celulares). |
| `campaignBuilder.review.bgSummary` | {{mode}} · camada {{overlay}} |

---

## 27. Cartão público das ações com resposta (feature 008, D2)

> Feature `specs/008-simple-entry-methods` (T004). Fonte: `spec.md` US2 e FR-003 a FR-008,
> `contracts/frontend-ui.md`, `contracts/api.md` e `data-model.md` §3–§4. CTAs, ícones e cores:
> [`entry-methods.md` §9](./entry-methods.md#9-ações-de-link-feature-008-d1). Mockup:
> [`mockups/entry-answer-cards.html`](./mockups/entry-answer-cards.html) (tons claro e escuro).
> Alvo: `Components/EntryMethodCard` (um `kind` por variante de corpo). **Status: aguardando o gate
> T007.**

Vale tudo do `EntryMethodCard` (entry-methods.md §3 e §21 aqui): cabeçalho com tile, título
(`title`), selos Obrigatória/Diária e selo de pontos; os 6 estados; `aria-disabled` em vez de
`disabled`; anúncio de sucesso pela região `aria-live` da página. O que muda é o **corpo** do cartão
quando a tarefa está `available` e o participante está inscrito:

| `kind` | Tipo | Corpo `available` + inscrito |
|---|---|---|
| `question` | 7 | Formulário: campo de texto (a pergunta é o rótulo) + Enviar |
| `secretCode` | 8 | Formulário: campo de código (+ dica opcional) + Enviar |
| `wallet` | 22 | Formulário: campo de endereço (rede no rótulo) + Enviar |
| `custom` | 6 | Bloco "Como fazer" com a instrução + botão "Fiz" |
| `calendar` | 49 | Bloco do evento + botão com menu de agenda |

Em **todos os outros casos** (não inscrito, `locked`, `waitingMandatory`, `closed`, `done`,
`doneToday`) o corpo é o botão único do §3.2 de entry-methods.md, com o CTA da ação (entry-methods.md
§9.2: "Responder", "Enviar código", "Informar carteira", "Fiz", "Adicionar à agenda"). Assim, o
formulário só aparece quando enviar é possível.

### 27.1 Regras comuns aos formulários (pergunta, código, carteira)

- `<form novalidate>` dentro do `<article>`; o envio é por **Enter** no campo ou pelo botão.
- **O botão Enviar nunca fica desabilitado por campo vazio.** Enviar vazio mostra o erro local
  ("Digite o código antes de enviar.") sem chamar a API. Botão desabilitado por estado do campo é
  invisível para quem usa leitor de tela e não explica o motivo.
- Botão: Button `accent`, `min-h-12 text-base font-semibold`, ícone `fa-paper-plane` à direita.
  Nome acessível: `Enviar<span class="sr-only">: {título da tarefa}</span>` (vários cartões na
  página, cada "Enviar" distinguível na lista de botões).
- Campo: Input/Textarea do §2 com `min-h-12` (alinha com o botão). `bg-background` dentro do card
  `surface` (campo recuado). `aria-describedby="{id}-hint {id}-msg"`.
- **Mensagem do campo** (`{id}-msg`): um `<p>` **sempre presente** (vazio quando não há mensagem),
  com `aria-live="assertive" aria-atomic="true"`. Ao enviar, o `react-developer` **esvazia** a
  região antes da chamada e preenche depois: assim, o mesmo erro repetido ("Código incorreto") é
  anunciado de novo a cada tentativa.
- Layout por container (`@container/page`): pergunta sempre empilhada (textarea em cima, botão
  embaixo, largura total). Código e carteira: empilhados abaixo de `@sm/page` (24 rem); a partir
  dele, campo e botão na mesma linha (`@sm/page:flex-row`, botão `shrink-0 @sm/page:w-auto
  @sm/page:min-w-32`).
- Limites: `maxLength` nativo no campo (300 pergunta, 100 código, 128 carteira), então
  "longo demais" não acontece pelo teclado; o servidor continua validando.
- Valor enviado: o texto como digitado; o servidor apara (`Trim`). O cliente só apara para decidir
  se está vazio.

```html
<form novalidate class="flex flex-col gap-2" aria-label="Responder: {título}">
  <label for="em-45-input" class="text-sm font-semibold text-foreground">{rótulo do campo}</label>
  <div class="flex flex-col gap-2 @sm/page:flex-row">
    <input id="em-45-input" … class="block min-h-12 w-full min-w-0 rounded-md border border-input bg-background px-3 py-2 text-base
           text-foreground placeholder:text-muted-foreground focus-visible:outline-2 focus-visible:outline-offset-2
           focus-visible:outline-ring aria-[invalid=true]:border-danger aria-[invalid=true]:ring-1 aria-[invalid=true]:ring-danger"
           aria-describedby="em-45-hint em-45-msg">
    <button type="submit" class="inline-flex min-h-12 w-full shrink-0 items-center justify-center gap-2 rounded-md bg-accent px-5
            text-base font-semibold text-accent-foreground shadow-pop-sm hover:bg-accent-hover @sm/page:w-auto @sm/page:min-w-32
            focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-ring">
      Enviar<span class="sr-only">: {título}</span><i class="fa-solid fa-paper-plane" aria-hidden="true"></i>
    </button>
  </div>
  <p id="em-45-hint" class="text-sm text-muted-foreground">{dica}</p>
  <p id="em-45-msg" aria-live="assertive" aria-atomic="true" class="empty:hidden …">{erro, ver 27.2}</p>
</form>
```

### 27.2 Estados do formulário

| Estado | Campo | Botão | Mensagem (`{id}-msg`) | Foco |
|---|---|---|---|---|
| **Vazio** (inicial) | editável, placeholder discreto | "Enviar", ativo | vazia (oculta) | — |
| **Vazio enviado** (local) | `aria-invalid="true"`, borda `danger` | ativo | erro local (ver §30.3: `answerEmpty`, `codeEmpty`, `walletEmpty`) | fica/volta no campo |
| **Enviando** | `readOnly` (mantém o valor e o foco), `aria-busy` no form | `aria-disabled="true"`, `aria-busy="true"`, Spinner `sm` + "Enviando…", largura mantida, `cursor-progress` | vazia | fica onde estava |
| **`WRONG_CODE`** | `aria-invalid="true"`, borda `danger`; o valor fica (o participante corrige) e é **selecionado** | ativo | `fa-circle-exclamation` + "Código incorreto. Confira e tente de novo." | volta ao campo, texto selecionado |
| **`TOO_MANY_ATTEMPTS`** | `readOnly`, **sem** `aria-invalid` (o campo não está errado; está em espera) | `aria-disabled="true"` com `fa-hourglass-half` no lugar do avião | bloco de espera (abaixo) | fica no campo |
| **`INVALID_ANSWER`** | `aria-invalid="true"` | ativo | "Escreva uma resposta de 1 a 300 caracteres." | volta ao campo |
| **`INVALID_WALLET`** | `aria-invalid="true"` | ativo | "Endereço inválido. Use de 26 a 128 caracteres: letras, números, “:”, “_” ou “-”." | volta ao campo |
| **Outro `code`** (`mandatory_pending`, `already_completed`, `campaign_closed`…) | volta ao estado anterior | — | como hoje: toast `error` com `entryMethod.errors.<code>`; o cartão recalcula o estado | — |
| **Falha de rede / 429** | mantém o valor | ativo | "Não foi possível enviar. Verifique a conexão e tente de novo." | volta ao campo |
| **Sucesso** | o formulário sai | vira o botão "Concluída" (`aria-disabled`, §3.2) | — (a região da página anuncia "+N pontos! …") | vai para o botão "Concluída" |

**Erro** (`WRONG_CODE`, `INVALID_*`, vazio, rede): `<p>` com
`flex items-start gap-1.5 text-sm font-medium text-danger` e `fa-circle-exclamation mt-0.5`
(`aria-hidden`). Contraste `danger`/`surface`: 6,57:1 (claro), 6,38:1 (escuro). O erro é **texto +
ícone + borda**, não só cor.

**Espera (`TOO_MANY_ATTEMPTS`)**: dentro da mesma região `{id}-msg`:

```html
<p id="em-45-msg" aria-live="assertive" aria-atomic="true"
   class="flex items-start gap-2 rounded-md bg-warning-subtle px-3 py-2 text-sm text-foreground">
  <i class="fa-solid fa-hourglass-half mt-0.5 text-warning" aria-hidden="true"></i>
  Muitas tentativas erradas. Tente de novo em 10 minutos, às 15:42.
</p>
```

- Minutos = `Math.ceil(retryAfterSeconds / 60)` (plural i18n: "1 minuto" / "N minutos"); hora =
  agora + `retryAfterSeconds`, formatada `HH:mm` no idioma ativo.
- **Texto estático**, sem contagem regressiva: uma contagem dentro de `aria-live` seria lida a cada
  minuto. A hora absoluta dá a mesma informação sem ruído.
- Quando o tempo passa (um `setTimeout`), o bloco some, o campo e o botão voltam ao normal e a
  região anuncia uma vez, em `polite`: "Você já pode tentar de novo." (o `react-developer` pode
  usar a região da página para este aviso, para não trocar a politeness da região do campo).
- Contraste: `foreground`/`warning-subtle` 16,06:1 (claro) e 13,61:1 (escuro); ícone `warning`
  5,52:1 e 9,64:1.

**Sucesso**: o card troca para `done`/`doneToday` (fundo `success-subtle`, tile `fa-circle-check`).
Abaixo do botão "Concluída", uma linha de recapitulação, em texto puro:

| `kind` | Recapitulação (pt) | Classes |
|---|---|---|
| `question` | "Sua resposta: {valor}" | `text-sm text-foreground break-words`; "Sua resposta:" em `font-semibold` |
| `secretCode` | "Código aceito." (o código **não** é repetido) | `text-sm text-foreground` + `fa-key text-success` |
| `wallet` | "Carteira registrada: {endereço}" | endereço em `font-mono break-all` |

A recapitulação só aparece se o valor estiver disponível no cliente (acabou de enviar, ou veio da
leitura do participante). Sem valor: só "Concluída".

### 27.3 Pergunta bônus (`question`, tipo 7)

| Parte | Especificação |
|---|---|
| Rótulo do campo | **a própria pergunta** (`entryLabel`), `text-base font-semibold text-foreground break-words`. É o `<label for>` do campo: o leitor de tela lê a pergunta ao focar |
| Campo | `Textarea` `rows={2}` `maxLength={300}` `min-h-12 resize-y`, `autocomplete="off"`, `enterKeyHint="send"`. **Enter** quebra linha (textarea); envia pelo botão ou `Ctrl/⌘+Enter` |
| Dica | "Até 300 caracteres." + contador `{n}/300` à direita (`tabular-nums text-muted-foreground`, `aria-hidden`: a dica já diz o limite). Acima de 270, o contador fica `text-foreground font-semibold` |
| Placeholder | "Sua resposta" |
| Botão | "Enviar" (sempre empilhado, largura total) |

### 27.4 Código secreto (`secretCode`, tipo 8)

| Parte | Especificação |
|---|---|
| Dica do organizador (`instructions`, opcional) | Acima do rótulo: `flex items-start gap-2 rounded-md bg-surface-2 px-3 py-2 text-sm text-foreground` com `fa-lightbulb text-muted-foreground` (`aria-hidden`; 7,37:1 sobre `surface-2`). **Não** usar `text-accent` no ícone: o âmbar como cor de primeiro plano não fecha 3:1 no claro. Texto `break-words whitespace-pre-line`. Ligada ao campo por `aria-describedby` (`{id}-tip`) |
| Rótulo | "Código secreto" |
| Campo | `type="text"` (o participante precisa ver o que digita), `font-mono`, `autocomplete="off"`, `autocapitalize="characters"`, `autocorrect="off"`, `spellcheck={false}`, `maxLength={100}`, `enterKeyHint="send"`. Placeholder "Digite o código" |
| Dica fixa | "Maiúsculas e minúsculas não fazem diferença." |
| Botão | "Enviar" (na linha do campo a partir de `@sm/page`) |
| Segurança | o código certo **nunca** vem ao cliente; não existe validação local além de "vazio" |

### 27.5 Carteira de criptomoedas (`wallet`, tipo 22)

| Parte | Especificação |
|---|---|
| Rótulo | "Endereço da carteira" ou, com rede (`entryLabel`), "Endereço da carteira ({rede})" |
| Campo | `type="text"`, `font-mono`, `autocomplete="off"`, `autocapitalize="off"`, `autocorrect="off"`, `spellcheck={false}`, `maxLength={128}`, `inputMode="text"`, `enterKeyHint="send"`. Placeholder "0x…" só quando a rede for Ethereum/EVM; senão, sem placeholder |
| Dica fixa | "Confira antes de enviar: o endereço não pode ser trocado depois." |
| Validação local | só "vazio". O formato (26–128, `[A-Za-z0-9:_-]`) é do servidor (`INVALID_WALLET`); o cliente **pode** antecipar a mesma regra no envio, com a mesma mensagem |
| Botão | "Enviar" (na linha do campo a partir de `@sm/page`) |

### 27.6 Ação personalizada (`custom`, tipo 6)

```html
<div class="flex flex-col gap-1 rounded-md bg-surface-2 px-3 py-2.5">
  <p class="text-xs font-semibold uppercase tracking-wide text-muted-foreground">Como fazer</p>
  <p class="whitespace-pre-line break-words text-sm text-foreground">{instructions}</p>
</div>
<button … class="(Button accent) min-h-12 w-full …" aria-describedby="em-46-status">
  <i class="fa-solid fa-check" aria-hidden="true"></i>Fiz<span class="sr-only">: {título}, +N pontos{ (abre {host} em nova aba)}</span>
  [<i class="fa-solid fa-arrow-up-right-from-square" aria-hidden="true"></i>]   ← só com link
</button>
[<p id="em-46-status" class="flex items-center gap-2 text-sm text-muted-foreground">
   <i class="fa-solid fa-link" aria-hidden="true"></i>Abre {host} em nova aba.</p>]   ← só com link
```

- **Sem link**: "Fiz" credita na hora (honra), com o "Registrando…" e o sucesso do §3.2.
- **Com link** (`targetUrl`): "Fiz" abre o link em nova aba **no próprio clique** (antes de qualquer
  `await`, como Visitar página) e credita. O texto de apoio "Abre {host} em nova aba." avisa antes
  do clique. `host` = `new URL(targetUrl).hostname` sem `www.`.
- A instrução é **texto puro** (`whitespace-pre-line` preserva as quebras do organizador); URLs na
  instrução **não** viram links (evita link não confiável dentro do card).
- Nos estados bloqueados/não inscrito, o bloco "Como fazer" **continua visível** (o participante
  sabe o que vai precisar fazer) e o botão segue o §3.2 com o CTA "Fiz".

### 27.7 Adicionar à agenda (`calendar`, tipo 49)

```html
<div class="flex items-center gap-3 rounded-md bg-surface-2 p-3">
  <span aria-hidden="true" class="flex w-12 shrink-0 flex-col items-center rounded-md bg-surface py-1 shadow-sm">
    <span class="text-xs font-semibold uppercase text-muted-foreground">dez</span>
    <span class="font-display text-xl font-bold tabular-nums leading-none text-foreground">20</span>
  </span>
  <div class="min-w-0">
    <p class="break-words font-semibold text-foreground">{título do evento}</p>
    <p class="text-sm text-muted-foreground"><time datetime="2026-12-20T19:00">sáb., 20 de dez. de 2026, 19:00</time>–<time datetime="2026-12-20T21:00">21:00</time></p>
  </div>
</div>
<DropdownMenu>
  <Trigger asChild><button … (Button accent) min-h-12 w-full aria-haspopup="menu" aria-expanded="…">
    <i class="fa-solid fa-calendar-plus" aria-hidden="true"></i>Adicionar à agenda<span class="sr-only">: {título}, +N pontos</span>
    <i class="fa-solid fa-chevron-down text-sm" aria-hidden="true"></i></button></Trigger>
  <Content align="start" class="(§11) w-(--radix-dropdown-menu-trigger-width)">
    <Item> fa-file-arrow-down · "Baixar arquivo (.ics)" / sub "Apple Calendário, Outlook e outros"</Item>
    <Item> fa-brands fa-google · "Google Agenda" / sub "Abre em nova aba"</Item>
  </Content>
</DropdownMenu>
```

- **Evento**: título = `entryLabel` ou, sem ele, o título da campanha. Início/fim = `eventStartAt` /
  `eventEndAt`; sem eles, o término da campanha (evento de 1 hora terminando no `endTime`, a regra
  do `.ics` é do `react-developer`). Datas no fuso da campanha, formatadas com `Intl.DateTimeFormat`
  no idioma ativo. Sem fim: só o início.
- **Menu** (Radix DropdownMenu, §11): itens `min-h-14` com duas linhas (título `font-semibold`,
  sub `text-xs text-muted-foreground`), ícone `size-5` `text-muted-foreground`. O conteúdo tem a
  largura do botão. Setas/Enter/Esc do Radix; o foco volta ao botão ao fechar.
- **Escolher um item** gera o `.ics` (download) ou abre o Google Agenda (`action=TEMPLATE`, nova aba,
  no próprio gesto) e **credita os pontos** (honra). O menu fecha; o botão vira "Concluída" e recebe
  o foco.
- Contraste do item realçado: `foreground`/`muted` 15,22:1 (claro), 13,04:1 (escuro); sub
  `muted-foreground`/`muted` 6,85:1 e 6,72:1.

### 27.8 Preview e widget

> **Superado no preview** pela feature 012 ([`campaign-page-layout.md` §8](./campaign-page-layout.md#8-dentro-do-preview-do-construtor)):
> o preview usa `EntryMethodCard density="compact"` e mostra as linhas de visitante (sem ação e sem
> painel). O item abaixo vale só para a densidade `comfortable`.

- **Preview** (`mode="preview"`, contêiner `inert`): o corpo do estado `available` + inscrito é
  mostrado **como se o participante estivesse inscrito**, com os campos vazios (placeholder) e o
  menu fechado, para o organizador ver a pergunta, a dica e o evento. Nada é enviado.
- Campos novos refletem o formulário na hora: pergunta, rede, instrução, dica, título e datas do
  evento. O código secreto **nunca** aparece no preview (o campo do participante fica vazio).
- **Widget**: mesmo cartão; nenhuma regra extra.

### 27.9 Checklist de acessibilidade (delta)

| Requisito | Como fica |
|---|---|
| Rótulo (1.3.1, 3.3.2) | Todo campo com `<label for>` visível; pergunta = rótulo; placeholder nunca substitui |
| Erro identificado (3.3.1) e sugestão (3.3.3) | Texto + ícone + borda; a mensagem diz como corrigir |
| Anúncio (4.1.3) | `{id}-msg` `aria-live="assertive"` esvaziada a cada envio; espera e sucesso em `polite` |
| Foco (2.4.3, 2.4.7) | Erro: volta ao campo; sucesso: botão "Concluída"; menu: volta ao gatilho; anel `outline-ring` (claro 8,88:1 sobre `surface`; escuro 8,34:1) |
| Alvos (2.5.8) | Campos e botões `min-h-12`; itens do menu `min-h-14` |
| Rótulo no nome (2.5.3) | "Enviar…", "Fiz…", "Adicionar à agenda…" começam pelo texto visível |
| Não só cor (1.4.1) | Erro e espera com ícone e texto; concluída com ícone e texto |
| Contraste (1.4.3/1.4.11) | Pares do §27.2 e §27.7; borda `input`/`background` 3,64:1 (claro), 5,59:1 (escuro) |
| Movimento | Só `motion-safe:` (selo de pontos `animate-pop-in`, como hoje) |

---

## 28. Construtor: campos das ações com resposta (feature 008, D3)

Passo "Como pontuar" (`steps/EntriesStep.tsx`), item de tarefa do entry-methods.md §1.3. As linhas
**Rótulo | Pontos** e **Diária | Obrigatória | Liberar após** não mudam. A linha de **URL** é
trocada pelos campos do `kind`. Componentes `Field` + `Input`/`Textarea` do §2; erros e hints com o
padrão do entry-methods.md §1.5 (`aria-invalid` + `aria-describedby`). Mockup: quadros C e D de
[`mockups/entry-answer-cards.html`](./mockups/entry-answer-cards.html).

### 28.1 Campos por tipo

| Tipo | Campo (`prop`) | Componente | Rótulo (pt) | Hint (pt) | Regras / erro (pt) |
|---|---|---|---|---|---|
| 6 | Instrução (`instructions`) | `Textarea rows={3} maxLength={500}` + contador `{n}/500` | Instrução | "Diga o que o participante precisa fazer. Ele confirma com o botão “Fiz”." | Obrigatória: "Descreva o que o participante precisa fazer." Placeholder: "Ex.: Marque dois amigos no nosso último post." |
| 6 | Link (`targetUrl`) | `Input type="url"` `font-mono`, `leftAddon fa-link` | Link (opcional) | "Abre em nova aba quando o participante tocar em “Fiz”." | Se preenchido: os erros de URL do §1.5 |
| 7 | Pergunta (`entryLabel`) | `Textarea rows={2} maxLength={300}` + contador | Pergunta | "O participante responde em até 300 caracteres. As respostas aparecem na lista de participantes." | Obrigatória: "Escreva a pergunta." Placeholder: "Ex.: Qual é o seu sabor favorito?" |
| 8 | Código (`entryValue`) | `Input type="password"` + botão Mostrar/Ocultar (§28.2) | Código secreto | "Divulgue o código onde quiser (live, embalagem, e-mail). Maiúsculas e minúsculas não fazem diferença. Ele nunca aparece na página pública." | Obrigatório: "Defina o código secreto." Espaços nas pontas: aparados no `blur` (sem erro). Até 100 |
| 8 | Dica (`instructions`) | `Textarea rows={2} maxLength={500}` | Dica para o participante (opcional) | "Aparece acima do campo do código. Ex.: “O código foi dito na live de sexta.”" | — |
| 22 | Rede (`entryLabel`) | `Input maxLength={60}` | Rede (opcional) | "Aparece no rótulo do campo, como “Endereço da carteira (Ethereum)”. Não validamos a rede." | Placeholder: "Ex.: Ethereum, Bitcoin, Solana" |
| 49 | Título do evento (`entryLabel`) | `Input maxLength={300}` | Título do evento (opcional) | "Sem título, usamos o nome da campanha." | Placeholder = título atual da campanha |
| 49 | Início (`eventStartAt`) | `Input type="datetime-local"` | Início (opcional) | "No fuso da campanha ({fuso})." | — |
| 49 | Fim (`eventEndAt`) | `Input type="datetime-local"` | Fim (opcional) | "Sem datas, o evento é o término da campanha ({data})." / sem término: "Defina as datas ou o término da campanha." | Fim < início: "O fim precisa ser depois do início." (no campo Fim). Sem `eventEndAt` e sem `endTime` da campanha: "Defina as datas do evento ou a data de término da campanha." (no campo Fim; bloqueia publicar) |

Layout: campos de texto em linha inteira; no 49, Início e Fim em
`grid gap-5 @md/step:grid-cols-2`. Ordem dos campos = ordem da tabela.

### 28.2 Campo do código com Mostrar/Ocultar

```html
<label for="code-k1" class="text-sm font-semibold">Código secreto <span class="text-danger" aria-hidden="true">*</span><span class="sr-only"> (obrigatório)</span></label>
<div class="flex">
  <input id="code-k1" type="password" required maxlength="100"
         autocomplete="off" autocapitalize="off" autocorrect="off" spellcheck="false"
         data-1p-ignore data-lpignore="true" data-form-type="other"
         aria-describedby="code-k1-hint [code-k1-error]"
         class="(Input §2) min-w-0 flex-1 rounded-r-none font-mono tracking-wide focus-visible:z-10">
  <button type="button" aria-controls="code-k1"
          class="(Button outline) -ml-px min-h-11 min-w-28 shrink-0 rounded-l-none focus-visible:z-10">
    <i class="fa-solid fa-eye" aria-hidden="true"></i>Mostrar<span class="sr-only"> código</span>
  </button>
</div>
<p id="code-k1-hint" class="text-sm text-muted-foreground">…</p>
```

- O botão alterna `type="password"` ↔ `type="text"` e troca **o próprio texto**: "Mostrar código" ↔
  "Ocultar código" (ícone `fa-eye` ↔ `fa-eye-slash`). Como o nome muda, **não** usar
  `aria-pressed` junto. O foco fica no botão.
- Começa **oculto** sempre (inclusive ao editar uma tarefa salva: o DTO do organizador traz o
  `entryValue`, o campo vem preenchido e mascarado).
- `autocomplete="off"` + atributos de gerenciadores (`data-1p-ignore`, `data-lpignore`) evitam o
  "Salvar senha?" do navegador. Não usar `autocomplete="new-password"` (dispara sugestão de senha).
- Botão com texto visível (não só ícone) porque o alvo fica ≥ 44 px e o significado não depende do
  ícone de olho.

### 28.3 Resumo da tarefa recolhida

O resumo (`entry-{key}-summary`, uma linha `truncate`) segue "{rótulo} · {N pontos} · {extra}":

| Tipo | Extra (pt) | Sem o dado obrigatório |
|---|---|---|
| link (35 + 1) | o link (host + caminho) | "Link não informado" + `fa-circle-exclamation text-danger` |
| 6 | a instrução (primeiros caracteres; o `truncate` corta) | "Instrução não informada" (erro) |
| 7 | "Pergunta: {pergunta}" | "Pergunta não informada" (erro) |
| 8 | `fa-key` + **"Código definido"** (o código nunca aparece no resumo, no preview nem no passo Revisar) | "Código não definido" (erro) |
| 22 | "Rede: {rede}" ou "Qualquer rede" | — |
| 49 | "Evento: {data e hora de início}" ou "Término da campanha" | "Sem data do evento" (erro, quando nem a campanha tem término) |

O passo **Revisar e publicar** usa o mesmo extra ao lado dos selos.

---

## 29. Modal "Respostas" da lista de participantes (feature 008, D4)

> T005. Fonte: `spec.md` US3, FR-010, `contracts/frontend-ui.md` §"Lista de participantes" e
> `data-model.md` §5. Alvo: `Pages/ParticipantListPage` + `Modal` (§10). Mockup:
> [`mockups/participant-answers-modal.html`](./mockups/participant-answers-modal.html).

### 29.1 Coluna "Respostas" na tabela

- Só aparece se a campanha tem pelo menos uma tarefa de resposta (tipos 7, 8 ou 22). Fica entre
  "Inscrições" e "Status".
- As respostas vêm numa chamada só (`getAnswers(campaignId)`), agrupadas no cliente por
  `clientId`.

| Situação | Célula |
|---|---|
| Carregando | `Skeleton` `h-5 w-20` |
| Com respostas | Button `ghost size="sm"` com `fa-comment-dots` + "Ver (2)" (`tabular-nums`); `aria-label="Ver respostas de {nome} (2)"`, `aria-haspopup="dialog"` |
| Sem respostas | texto `text-sm text-muted-foreground` "Nenhuma" (sem botão: não há o que abrir) |
| Falha ao carregar | célula "—" (`aria-hidden`) + `sr-only` "Respostas indisponíveis"; acima da tabela, `Alert warning` "Não foi possível carregar as respostas." com Button `outline sm` "Tentar de novo" |

A contagem = número de tarefas de resposta **respondidas** pelo participante (uma pergunta diária
respondida 3 vezes conta 1; o modal mostra as 3).

### 29.2 Modal

| Parte | Especificação |
|---|---|
| `Modal` | `size="md"` (`max-w-lg`); abaixo de `sm`, `size="full"` (§10), como o seletor de ações |
| Título | "Respostas de {nome}" (`font-display text-xl font-semibold`, `break-words`) |
| Descrição | "{e-mail} · {N} de {T} tarefas respondidas" (`text-sm text-muted-foreground`, e-mail `break-all`) |
| Corpo | `flex max-h-[min(70dvh,36rem)] flex-col gap-4 overflow-y-auto` (no `full`, `flex-1`). Uma `<section aria-labelledby>` por **tarefa de resposta da campanha**, na ordem das tarefas |
| Footer | só "Fechar" (Button `outline`). Foco inicial no **título** (`tabIndex=-1`) para o leitor começar pelo nome; ao fechar, volta ao botão "Ver" da linha (Radix) |

**Grupo por tarefa:**

```html
<section aria-labelledby="ans-45-title" class="flex flex-col gap-2 rounded-lg border border-border bg-surface-2 p-4">
  <div class="flex items-start gap-3">
    <span aria-hidden="true" class="grid size-9 shrink-0 place-items-center rounded-md ring-1 ring-inset ring-foreground/10"
          style="background: var(--color-accent); color: var(--color-accent-foreground)"><i class="fa-solid fa-list-check"></i></span>
    <div class="min-w-0">
      <h3 id="ans-45-title" class="break-words font-sans text-base font-semibold">{título da tarefa}</h3>
      <p class="text-xs text-muted-foreground">{nome da ação: Pergunta bônus | Código secreto | Carteira de criptomoedas}</p>
    </div>
  </div>
  <!-- uma ou mais respostas -->
  <figure class="flex flex-col gap-1 rounded-md bg-surface px-3 py-2">
    <blockquote class="whitespace-pre-wrap break-words text-sm text-foreground [overflow-wrap:anywhere]">{valor, texto puro}</blockquote>
    <figcaption class="text-xs text-muted-foreground"><time datetime="…">6 de dez. de 2026, 15:00</time></figcaption>
  </figure>
</section>
```

| Caso | Exibição |
|---|---|
| Pergunta (7) | o texto da resposta (`whitespace-pre-wrap`); diária com várias respostas: uma `<figure>` por resposta, mais recente primeiro |
| Código (8) | "Código aceito:" + o código acertado em `font-mono` (só o que acertou; as tentativas erradas não são guardadas) |
| Carteira (22) | endereço em `font-mono break-all` + Button `ghost size="icon"` `fa-copy` com `aria-label="Copiar endereço"` (toast "Endereço copiado.") |
| **Sem resposta** | no lugar da `<figure>`: `<p class="flex items-center gap-2 text-sm text-muted-foreground"><i class="fa-solid fa-minus" aria-hidden="true"></i>Sem resposta</p>` |

- **Texto puro, sempre**: o valor entra como **nó de texto** (`{value}` no JSX), nunca
  `dangerouslySetInnerHTML`, Markdown ou autolink. Uma resposta `<script>alert(1)</script>` aparece
  literalmente, como no mockup. `[overflow-wrap:anywhere]` impede que um texto sem espaços estoure o
  modal.
- Tile do grupo: mesmo par de cor do catálogo (entry-methods.md §9.2), `size-9`, decorativo.
- Contraste: `foreground`/`surface-2` 16,38:1 (claro), 14,27:1 (escuro); data e "Sem resposta"
  `muted-foreground`/`surface-2` 7,37:1 e 7,36:1; `muted-foreground`/`surface` 8,15:1 e 8,17:1.
- O painel do organizador é **claro** (padrão); o mockup mostra também o modal dentro de
  `data-tone="dark"` para provar que os mesmos tokens fecham AA.

---

## 30. Textos (pt) da feature 008

Chaves sugeridas; o `react-developer` traduz `en` e `es` (os CTAs em en/es já estão em
entry-methods.md §9.2).

### 30.1 Cartão público

| Chave | Texto |
|---|---|
| `entryActions.<key>.cta` | entry-methods.md §9.2 |
| `entryMethod.answer.submit` | Enviar |
| `entryMethod.answer.submitting` | Enviando… |
| `entryMethod.answer.formLabel` | Responder: {{title}} |
| `entryMethod.answer.questionPlaceholder` | Sua resposta |
| `entryMethod.answer.questionHint` | Até 300 caracteres. |
| `entryMethod.answer.counter` | {{count}}/{{max}} |
| `entryMethod.answer.codeLabel` | Código secreto |
| `entryMethod.answer.codePlaceholder` | Digite o código |
| `entryMethod.answer.codeHint` | Maiúsculas e minúsculas não fazem diferença. |
| `entryMethod.answer.walletLabel` | Endereço da carteira |
| `entryMethod.answer.walletLabelNetwork` | Endereço da carteira ({{network}}) |
| `entryMethod.answer.walletHint` | Confira antes de enviar: o endereço não pode ser trocado depois. |
| `entryMethod.answer.sentAnswer` | Sua resposta: {{value}} |
| `entryMethod.answer.codeAccepted` | Código aceito. |
| `entryMethod.answer.walletSaved` | Carteira registrada: {{value}} |
| `entryMethod.answer.retryReady` | Você já pode tentar de novo. |
| `entryMethod.custom.howTo` | Como fazer |
| `entryMethod.custom.opensHost` | Abre {{host}} em nova aba. |
| `entryMethod.calendar.ics` | Baixar arquivo (.ics) |
| `entryMethod.calendar.icsHint` | Apple Calendário, Outlook e outros |
| `entryMethod.calendar.google` | Google Agenda |
| `entryMethod.calendar.googleHint` | Abre em nova aba |
| `entryMethod.newTab` | (abre em nova aba) |

### 30.2 Erros do envio (`entryMethod.errors.<code>`)

| Chave | Texto |
|---|---|
| `WRONG_CODE` | Código incorreto. Confira e tente de novo. |
| `TOO_MANY_ATTEMPTS_one` | Muitas tentativas erradas. Tente de novo em {{count}} minuto, às {{time}}. |
| `TOO_MANY_ATTEMPTS_other` | Muitas tentativas erradas. Tente de novo em {{count}} minutos, às {{time}}. |
| `INVALID_ANSWER` | Escreva uma resposta de 1 a 300 caracteres. |
| `INVALID_WALLET` | Endereço inválido. Use de 26 a 128 caracteres: letras, números, “:”, “_” ou “-”. |
| `network` | Não foi possível enviar. Verifique a conexão e tente de novo. |

### 30.3 Validação local do cartão

| Chave | Texto |
|---|---|
| `entryMethod.answer.answerEmpty` | Escreva sua resposta antes de enviar. |
| `entryMethod.answer.codeEmpty` | Digite o código antes de enviar. |
| `entryMethod.answer.walletEmpty` | Informe o endereço antes de enviar. |

### 30.4 Construtor (`campaignBuilder.entries.*`)

| Chave | Texto |
|---|---|
| `fields.link` | Link |
| `fields.linkHint` | Abre em nova aba quando o participante tocar em “{{cta}}”. |
| `fields.instructions` / `instructionsHint` | Instrução / Diga o que o participante precisa fazer. Ele confirma com o botão “Fiz”. |
| `fields.instructionsPlaceholder` | Ex.: Marque dois amigos no nosso último post. |
| `fields.optionalLink` / `optionalLinkHint` | Link (opcional) / Abre em nova aba quando o participante tocar em “Fiz”. |
| `fields.question` / `questionHint` | Pergunta / O participante responde em até 300 caracteres. As respostas aparecem na lista de participantes. |
| `fields.questionPlaceholder` | Ex.: Qual é o seu sabor favorito? |
| `fields.code` / `codeHint` | Código secreto / Divulgue o código onde quiser (live, embalagem, e-mail). Maiúsculas e minúsculas não fazem diferença. Ele nunca aparece na página pública. |
| `fields.codeShow` / `codeHide` | Mostrar código / Ocultar código (visível: "Mostrar" / "Ocultar") |
| `fields.codeTip` / `codeTipHint` | Dica para o participante (opcional) / Aparece acima do campo do código. Ex.: “O código foi dito na live de sexta.” |
| `fields.network` / `networkHint` | Rede (opcional) / Aparece no rótulo do campo, como “Endereço da carteira (Ethereum)”. Não validamos a rede. |
| `fields.networkPlaceholder` | Ex.: Ethereum, Bitcoin, Solana |
| `fields.eventTitle` / `eventTitleHint` | Título do evento (opcional) / Sem título, usamos o nome da campanha. |
| `fields.eventStart` / `eventStartHint` | Início (opcional) / No fuso da campanha ({{timezone}}). |
| `fields.eventEnd` / `eventEndHint` | Fim (opcional) / Sem datas, o evento é o término da campanha ({{date}}). |
| `errors.linkRequired` | Informe o link. |
| `errors.instructionsRequired` | Descreva o que o participante precisa fazer. |
| `errors.questionRequired` | Escreva a pergunta. |
| `errors.codeRequired` | Defina o código secreto. |
| `errors.eventEndBeforeStart` | O fim precisa ser depois do início. |
| `errors.eventDateRequired` | Defina as datas do evento ou a data de término da campanha. |
| `summaryNoLink` | Link não informado |
| `summaryQuestion` | Pergunta: {{question}} |
| `summaryCodeSet` / `summaryCodeMissing` | Código definido / Código não definido |
| `summaryNetwork` / `summaryAnyNetwork` | Rede: {{network}} / Qualquer rede |
| `summaryEvent` / `summaryEventCampaignEnd` / `summaryEventMissing` | Evento: {{date}} / Término da campanha / Sem data do evento |
| `picker.description` | Escolha o que o participante vai fazer para ganhar pontos. As ações marcadas com “Em breve” ainda não estão disponíveis. |

### 30.5 Lista de participantes (`participantList.*`)

| Chave | Texto |
|---|---|
| `columns.answers` | Respostas |
| `answers.view_one` / `view_other` | Ver ({{count}}) |
| `answers.viewNamed` | Ver respostas de {{name}} ({{count}}) |
| `answers.none` | Nenhuma |
| `answers.unavailable` | Respostas indisponíveis |
| `answers.loadFailed` | Não foi possível carregar as respostas. |
| `answers.retry` | Tentar de novo |
| `answers.title` | Respostas de {{name}} |
| `answers.summary` | {{email}} · {{answered}} de {{total}} tarefas respondidas |
| `answers.noAnswer` | Sem resposta |
| `answers.codeAccepted` | Código aceito: |
| `answers.copyWallet` / `walletCopied` | Copiar endereço / Endereço copiado. |
| `answers.close` | Fechar |

---

## 31. Cartões públicos do nível 3 (feature 009, D1)

> Feature `specs/009-level3-entry-methods` (T003). Fonte: `spec.md` US1–US5, FR-002 a FR-015,
> `contracts/frontend-ui.md`, `contracts/api.md` §2–§3 e `research.md` R2, R6, R8–R12. Mockup:
> [`mockups/entry-level3-cards.html`](./mockups/entry-level3-cards.html) (tons claro e escuro, até
> 375 px e até 560 px). Alvo: `Components/EntryMethodCard` (um `kind` por variante de corpo). Sem
> token novo. **Status: aguardando o gate T010.**

Vale tudo do §27: cabeçalho com tile, título (`title`), selos Obrigatória/Diária e selo de pontos;
os estados do entry-methods.md §3.2; `aria-disabled` em vez de `disabled`; formulário só quando
enviar é possível; região `{id}-msg` sempre presente e esvaziada antes de cada envio; foco no botão
"Concluída" depois do sucesso; anúncio "+N pontos!…" pela região `aria-live` da página; Preview
inerte (§31.8). O que muda é o corpo de cada `kind`.

### 31.1 Catálogo: ícone, tile e CTA

| Tipo | `key` | `kind` | Ícone | Tile (`style`) | CTA pt (fora do formulário) | CTA en | CTA es | Botão no formulário |
|---|---|---|---|---|---|---|---|---|
| 3 | `referAFriend` | `referral` | `faUserPlus` | `accent` | Indicar amigos | Refer friends | Invitar amigos | (sem botão de cumprir) |
| 4 | `newsletterSubscription` | `newsletter` | `faEnvelopeOpenText` | `accent` | Assinar a newsletter | Subscribe to the newsletter | Suscribirse al boletín | Assinar / Subscribe / Suscribirme |
| 5 | `uploadFile` | `upload` | `faFileArrowUp` | `accent` | Enviar arquivo | Upload a file | Subir archivo | Enviar / Send / Enviar |
| 16 | `manualPurchase` | `purchase` | `faReceipt` | `success` (categoria Compras) | Enviar comprovante | Upload receipt | Subir comprobante | Enviar / Send / Enviar |
| 46 | `survey` | `survey` | `faSquarePollVertical` | `accent` | Responder pesquisa | Take the survey | Responder encuesta | Enviar respostas / Send answers / Enviar respuestas |
| 47 | `loyaltyBonus` | `loyalty` | `faAward` | `secondary` | Resgatar bônus | Claim bonus | Reclamar bono | (é o próprio CTA) |

Tiles = `entryActionTileStyle` (categoria): `accent` = `--color-accent`/`--color-accent-foreground`,
`success` = `--color-success`/`--color-success-foreground`, `secondary` =
`--color-secondary`/`--color-secondary-foreground`. Decorativos (`aria-hidden`). Concluída: tile
`bg-surface text-success` com `fa-circle-check` (§9.3).

**Selo de pontos da indicação**: "+3 por indicação" / "+1 por indicação" (chave
`entryMethod.referral.pointsBadge`), porque os pontos se repetem a cada amigo. As demais usam o
"+N pontos" de sempre.

### 31.2 Indicar amigos (`referral`, tipo 3)

Sem botão de cumprir: os pontos entram sozinhos quando um amigo se inscreve pelo link (R6). O
`complete-entry` recusa o tipo 3 com `REFERRAL_AUTOMATIC`; o cartão nunca chama o endpoint.

| Situação | Corpo |
|---|---|
| **Liberada + inscrito** (`available`) | (1) frase "Você ganha **N pontos** para cada amigo que se inscrever pelo seu link." (2) rótulo "Seu link de indicação" + `Input readOnly` `font-mono text-sm` (seleciona tudo no foco) + Button `outline` **Copiar** na mesma linha a partir de `@sm/page` (empilhado abaixo). (3) Button `accent` largura total **Compartilhar** (`fa-share-nodes`). (4) contador + barra |
| **Limite atingido** | card `done` (`bg-success-subtle`, tile check) + selo `bg-surface text-success` `fa-flag-checkered` "Limite atingido"; contador "5 de 5 indicações"; texto "Você já ganhou os pontos de todas as indicações. Seus amigos ainda podem participar pelo link, mas novas indicações não somam pontos."; link + Copiar continuam (sem Compartilhar em destaque) |
| **Bloqueada** (`locked` / `waitingMandatory`) | **sem o link**. Botão bloqueado "Indicar amigos" (`fa-lock`) + texto de apoio do §3.2 ("Faltam N pontos para liberar" + barra, ou "Conclua as tarefas obrigatórias primeiro") + nota `bg-surface-2` `fa-circle-info`: "As indicações só valem pontos depois que esta tarefa for liberada. Amigos que se inscreverem antes disso não contam." Ligada ao botão por `aria-describedby` |
| **Encerrada** (`closed`) | botão bloqueado "Indicar amigos" (`fa-flag-checkered`) + "Campanha encerrada"; contador continua se > 0 |
| **Não inscrito** | botão `accent` "Indicar amigos" → `onJoinFirst` + "Inscreva-se para ganhar pontos" (§3.2) |

- **Contador**: `<p class="flex items-center gap-2 text-sm font-semibold text-foreground">` com
  `fa-users` (`aria-hidden`) e o texto em `tabular-nums`. Com limite: "2 de 5 indicações"; sem
  limite: "3 indicações" / "1 indicação" / "Nenhuma indicação ainda". Barra (só com limite)
  `h-1.5 rounded-full bg-muted` + `bg-primary` em `width: n/limite`, `aria-hidden` (o texto já
  diz). Fonte: linhas do tipo 3 em `myEntries`.
- **Copiar**: `navigator.clipboard.writeText`. O texto do botão vira "Copiado" com `fa-check` por
  2 s e a região `aria-live` da página anuncia "Link copiado." Falha (sem permissão): seleciona o
  texto do campo e anuncia "Não foi possível copiar. O link está selecionado: use Ctrl+C." Nome
  acessível: "Copiar link de indicação".
- **Compartilhar**: com `navigator.share` disponível, chama `share({ title, text, url })` (texto =
  `public.share_message`). Sem Web Share (desktop), o botão vira um DropdownMenu (§11) com
  "WhatsApp" (`fa-brands fa-whatsapp`, nova aba) e "E-mail" (`fa-envelope`, `mailto:`), os mesmos
  links que já existem no painel de sucesso. `AbortError` do `share` (o usuário fechou) não é erro.
- **Painel de sucesso** (`CampaignPageView`, bloco "Indique amigos"): **some** quando a campanha
  tem a tarefa de indicação (o cartão é o único lugar do link). Sem a tarefa, continua, mas a
  descrição troca para "Compartilhe a campanha com seus amigos." (o ponto fixo deixou de existir,
  clarificação Q2; a frase antiga prometia entradas extras).

### 31.3 Enviar arquivo e Compra manual (`upload` tipo 5, `purchase` tipo 16)

Mesmo formulário, com duas diferenças na compra (rótulo "Comprovante" e o número do pedido).

```html
<form novalidate aria-label="Enviar arquivo: {título}">           ← compra: "Enviar comprovante: {título}"
  <div id="{id}-how" class="flex flex-col gap-1 rounded-md bg-surface-2 px-3 py-2.5">   ← só se houver texto
    <p class="text-xs font-semibold uppercase tracking-wide text-muted-foreground">O que enviar</p>  ← compra: "Como comprovar"
    <p class="whitespace-pre-line break-words text-sm text-foreground">{instructions}</p>
  </div>
  <label for="{id}-file" class="text-sm font-semibold">Arquivo</label>                  ← compra: "Comprovante"
  <input id="{id}-file" type="file" accept="image/jpeg,image/png,image/webp,image/gif,application/pdf"
         aria-describedby="{id}-how {id}-hint {id}-msg" class="(abaixo)">
  <p id="{id}-hint" class="text-sm text-muted-foreground">JPG, PNG, WEBP, GIF ou PDF, até 10 MB. Os pontos entram quando o organizador aprovar.</p>
  [chip do arquivo escolhido]
  [compra com rótulo do pedido: <label>{entryLabel} (opcional)</label><input maxlength=100 font-mono autocomplete=off>]
  <p id="{id}-msg" aria-live="assertive" aria-atomic="true" class="empty:hidden …"></p>
  <button type="submit" class="(Button accent) min-h-12 w-full">Enviar<span class="sr-only">: {título}</span> fa-paper-plane</button>
</form>
```

- **Campo de arquivo nativo** (decisão): `<input type="file">` visível e estilizado com a variante
  `file:` do Tailwind. É focável, abre o seletor com Enter/Espaço, anuncia o nome do arquivo e, no
  celular, oferece câmera e galeria sem código extra. Sem `capture` (o participante escolhe entre
  câmera e galeria). Sem arrastar e soltar no cartão público (mobile-first; o seletor resolve).
  Classes:
  `block w-full min-w-0 cursor-pointer rounded-md border border-dashed border-input bg-background p-2 text-sm text-foreground hover:border-foreground/70 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-ring aria-[invalid=true]:border-solid aria-[invalid=true]:border-danger aria-[invalid=true]:ring-1 aria-[invalid=true]:ring-danger file:mr-3 file:min-h-11 file:cursor-pointer file:rounded-md file:border file:border-solid file:border-input file:bg-surface file:px-4 file:text-sm file:font-semibold file:text-foreground`
  (alvo do botão interno 44 px; o campo inteiro tem 60 px).
- **Chip do arquivo escolhido**: `flex items-center gap-3 rounded-md bg-surface-2 p-2` com miniatura
  `size-12 rounded-md object-cover` (imagem: `URL.createObjectURL`, revogada ao trocar/remover/
  desmontar; PDF: tile `bg-muted` com `fa-file-pdf`), nome `truncate font-semibold` e tamanho
  `tabular-nums text-muted-foreground` ("2,1 MB", `Intl.NumberFormat` 1 casa). Botão `ghost
  size="icon"` `fa-xmark`, `aria-label="Remover arquivo {nome}"`, limpa o input e devolve o foco a
  ele. A miniatura é decorativa (`alt=""`): o nome já está em texto.
- **Checagem local no `change`** (antes de enviar, sem chamar a API): tipo fora da lista →
  `INVALID_FILE_TYPE`; tamanho > 10 MB (10 × 1024 × 1024) → `FILE_TOO_LARGE` com o tamanho real
  ("O arquivo tem 12,4 MB. O limite é 10 MB: escolha um arquivo menor."). Campo com
  `aria-invalid="true"`, chip continua (mostra o que foi escolhido). Enviar sem arquivo →
  `FILE_REQUIRED` local ("Escolha um arquivo para enviar."), foco no campo. O servidor confere de
  novo pela assinatura (R4); a resposta dele usa as mesmas mensagens.
- **Número do pedido** (só compra, só quando o organizador definiu o rótulo `entryLabel`): rótulo
  "{entryLabel} (opcional)", `maxLength={100}`, `font-mono`, `autocomplete="off"`. Vazio é válido.
- **Envio**: `FormData` (`token`, `entryId`, `file`, `orderNumber`) para `submit-entry`.

| Estado | Cartão | Botão | Mensagem / bloco |
|---|---|---|---|
| **Vazio** | normal | "Enviar", ativo | — |
| **Arquivo escolhido** | chip visível | ativo | — |
| **Erro local ou do servidor** (`FILE_REQUIRED`, `INVALID_FILE_TYPE`, `FILE_TOO_LARGE`) | campo `aria-invalid` | ativo | `{id}-msg`: `fa-circle-exclamation` + texto (§33.2); foco volta ao campo de arquivo |
| **Enviando** | `aria-busy` no form; o campo de arquivo e o "Remover" somem (o chip fica, sem ação) | `aria-disabled`, `aria-busy`, Spinner + "Enviando arquivo…" | — |
| **Em análise** (`status 2`, `pending`) | normal; **sem formulário** | bloqueado "Em análise" (`fa-hourglass-half`, classes de `locked`) | nota `bg-warning-subtle text-foreground` `fa-hourglass-half text-warning`: "Recebemos seu arquivo em 6/12 às 15:02. Os N pontos entram quando o organizador aprovar." (data de `completedAt`, fuso da campanha). Ligada ao botão por `aria-describedby` |
| **Recusado** (`status 3`, `rejected`) | normal; nota de recusa **acima** do formulário, que volta | "Enviar de novo" | nota `bg-danger-subtle text-foreground` `fa-circle-xmark text-danger`: "**Recusado:** {motivo} Você pode enviar de novo." Sem motivo: "**Recusado.** O organizador não informou o motivo. Você pode enviar de novo." O motivo é **texto puro**. A nota entra no `aria-describedby` do campo de arquivo |
| **Concluída** (`status 1`) | `done` | "Concluída" | "Arquivo aprovado pelo organizador." / compra: "Comprovante aprovado pelo organizador." |
| **`SUBMISSION_PENDING`** (outra aba) | recalcula para "Em análise" | — | toast `error` com o texto do §33.2 |
| **Não inscrito / bloqueada / encerrada** | o bloco "O que enviar"/"Como comprovar" continua visível (como o "Como fazer" do §27.6) | CTA "Enviar arquivo" / "Enviar comprovante" (§3.2) | apoio do §3.2 |

- **Sucesso do envio**: o cartão vai para "Em análise" (não para "Concluída") e a região da página
  anuncia, em `polite`: "Arquivo enviado. Os pontos entram quando o organizador aprovar." O foco vai
  para o botão "Em análise". O selo de pontos **não** faz `animate-pop-in` (nada foi creditado).
- **Obrigatória em análise** conta como cumprida para "obrigatória primeiro" (R2): as outras tarefas
  liberam na hora; o cartão em análise não ganha o destaque "Comece por esta tarefa.".
- **Diária**: "Em análise hoje" segue a mesma tabela; depois da aprovação, `doneToday` do §3.2.
- O endereço do arquivo **nunca** aparece na página pública (FR-006): o cartão mostra só o que o
  próprio navegador escolheu, e só até recarregar.

### 31.4 Pesquisa (`survey`, tipo 46)

```html
<form novalidate aria-label="Responder pesquisa: {título}" class="flex flex-col gap-4">
  <p class="whitespace-pre-line break-words text-sm text-foreground">{instructions}</p>      ← introdução, se houver
  <fieldset id="{q}" aria-describedby="[{q}-hint] {q}-err" class="flex min-w-0 flex-col gap-2 rounded-md border border-border bg-surface p-3 pt-1">
    <legend id="{q}-l" class="px-1 text-base font-semibold break-words">
      <span class="tabular-nums">1.</span> {pergunta} <span class="text-sm font-normal text-muted-foreground">(obrigatória)</span>
    </legend>
    … controles por tipo …
    <p id="{q}-err" class="empty:hidden (erro §27.2)"></p>
  </fieldset>
  …
  <div id="{id}-summary" aria-live="assertive" aria-atomic="true"></div>
  <button type="submit" class="(Button accent) min-h-12 w-full">Enviar respostas<span class="sr-only">: {título}</span> fa-paper-plane</button>
</form>
```

| Tipo | Controles |
|---|---|
| `text` | `Textarea rows={2} maxLength={300}` `aria-labelledby="{q}-l"` `aria-describedby="{q}-hint {q}-err"`, placeholder "Sua resposta", dica "Até 300 caracteres." + contador do §27.3 |
| `single` | um `<label>` por opção: `flex min-h-11 cursor-pointer items-center gap-3 rounded-md px-2 hover:bg-surface-2 has-[:focus-visible]:outline-2 has-[:focus-visible]:outline-offset-2 has-[:focus-visible]:outline-ring` com `<input type="radio" name="{q}" value="{optionId}" class="size-5 accent-primary">` + texto `text-base`. Setas do navegador trocam a opção |
| `multiple` | igual, com `type="checkbox"`; dica `{q}-hint` "Marque quantas quiser." logo abaixo da legenda |

- **Obrigatória em texto**, não em cor: "(obrigatória)" na legenda (`text-muted-foreground`). Sem
  asterisco solto.
- **Validação local no envio** (espelha o servidor, R8): obrigatória `text` vazia (aparada) →
  "Responda esta pergunta."; obrigatória `single`/`multiple` sem marcação → "Escolha uma opção." /
  "Marque pelo menos uma opção.". Opcionais vazias vão sem resposta.
- **Erro por pergunta**: o `fieldset` ganha `border-2 border-danger` (borda + texto + ícone, não só
  cor); o texto vai em `{q}-err` (ligado por `aria-describedby` no `fieldset` e, no `text`, também
  no `textarea` com `aria-invalid="true"`). Sem `aria-invalid` em rádio/checkbox.
- **Resumo** (`{id}-summary`, `aria-live="assertive"`, logo **acima** do botão): esvaziado antes de
  cada envio; com erro, `rounded-md border border-danger bg-danger-subtle px-3 py-2.5 text-sm
  text-foreground` com "Faltam 2 respostas obrigatórias:" (plural i18n) e uma lista de links
  "Pergunta 1", "Pergunta 2" (`underline`, `min-h-11`) que levam ao campo (texto) ou ao `fieldset`
  (escolha; `tabIndex=-1` para receber foco). O **foco fica no botão**: quem usa leitor ouve o
  resumo, e os links estão a um Shift+Tab. Decisão: o resumo fica junto do botão, e não no topo do
  formulário, porque o cartão pode ser longo e o participante acabou de tocar em "Enviar".
- **`INVALID_SURVEY` do servidor**: `erros` vem como `["q1: …"]`; o cliente separa pelo prefixo
  `{questionId}:` e mostra cada mensagem na pergunta (texto da tabela §33.2 quando a mensagem do
  servidor não for traduzível). Sem prefixo reconhecível: só o resumo, com o texto de
  `INVALID_SURVEY`.
- **Corpo enviado**: `surveyAnswers: [{ questionId, text }]` para `text`, `[{ questionId, optionIds }]`
  para escolha; perguntas opcionais vazias são omitidas.
- **Sucesso**: `done` + recapitulação "Respostas enviadas. Obrigado!" (sem repetir as respostas).
- **Estados fora do formulário** (não inscrito, bloqueada, encerrada): introdução visível + CTA
  "Responder pesquisa" (§3.2); as perguntas só aparecem com o formulário.

### 31.5 Assinar a newsletter (`newsletter`, tipo 4)

```html
<form novalidate aria-label="Assinar a newsletter: {título}" class="flex flex-col gap-2">
  <label for="{id}-c" class="flex min-h-11 cursor-pointer items-start gap-3 rounded-md border border-input bg-background p-3
         has-[:focus-visible]:outline-2 has-[:focus-visible]:outline-offset-2 has-[:focus-visible]:outline-ring
         has-[[aria-invalid=true]]:border-2 has-[[aria-invalid=true]]:border-danger">
    <input id="{id}-c" type="checkbox" aria-describedby="{id}-email {id}-msg" class="mt-0.5 size-5 shrink-0 accent-primary">
    <span class="min-w-0 whitespace-pre-line break-words text-base text-foreground">{entryLabel: texto do organizador}</span>
  </label>
  <p id="{id}-email" class="text-sm text-muted-foreground">Usaremos o e-mail da sua inscrição: {email}. Você pode cancelar quando quiser.</p>
  <p id="{id}-msg" aria-live="assertive" aria-atomic="true" class="empty:hidden …"></p>
  <button type="submit" class="(Button accent) min-h-12 w-full">fa-envelope-open-text Assinar<span class="sr-only">: {título}</span></button>
</form>
```

- O **texto do organizador é o rótulo** da caixa (texto puro, `whitespace-pre-line`). Nunca vem
  marcada.
- Enviar sem marcar → `CONSENT_REQUIRED` local (sem chamar a API), `aria-invalid="true"` na caixa,
  borda `danger` no cartão da caixa, foco volta à caixa. Marcar limpa o erro.
- Envio: `complete-entry` com `consent: true`. Sucesso: `done` + "Você assinou a newsletter."
- **Sem e-mail** (inscrição sem e-mail, ou `EMAIL_REQUIRED`): sem formulário; botão bloqueado
  "Assinar a newsletter" (`fa-at`) + apoio `font-semibold text-foreground` "Esta tarefa precisa de
  um e-mail na sua inscrição." O e-mail vem do participante na página; sem ele no cliente, o
  formulário aparece e a recusa do servidor leva a este estado.
- "Uma vez só": não há estado `doneToday`.

### 31.6 Bônus de fidelidade (`loyalty`, tipo 47)

- Corpo: frase `text-sm text-foreground` "Já participou de outra campanha de {organizador}? Resgate
  seus pontos extras." (sem nome do organizador disponível: "Já participou de outra campanha deste
  organizador? …") + Button `accent` "Resgatar bônus" (`fa-award`), com `aria-describedby` da frase
  e da região `{id}-msg` (`aria-live="polite"`: uma recusa aqui não é erro do participante).
- **Verificando**: Spinner + "Verificando…", `aria-busy`.
- **Sucesso**: `done` + "+N pontos!" pela região da página.
- **`LOYALTY_NOT_ELIGIBLE`**: o botão vira bloqueado (`aria-disabled`, classes de `locked`) e a
  região mostra a nota `bg-surface-2 text-foreground` `fa-circle-info text-muted-foreground`: "Bônus
  para quem já participou antes de outras campanhas deste organizador. Continue com as outras
  tarefas!" A mensagem **não** diz quantas nem quais campanhas (FR-011). Ao recarregar a página, o
  botão volta (tentar de novo é inofensivo).
- **`EMAIL_REQUIRED`**: mesmo estado "sem e-mail" do §31.5, com o CTA "Resgatar bônus".

### 31.7 Estados novos em `entryMethodState.ts`

| Estado | Quando | Prioridade |
|---|---|---|
| `pending` | última linha da tarefa com `status 2` | antes de `available`; depois de `closed` só para o texto (o botão continua "Em análise" mesmo com a campanha encerrada, porque a decisão ainda vem) |
| `rejected` | última linha com `status 3` e nenhuma em análise/aprovada | equivale a `available` com a nota de recusa (`rejectionReason`) |
| `referralCapped` | tipo 3 com `referralLimit` e linhas do tipo 3 ≥ limite | visual `done` + "Limite atingido" |

"Concluída" nos tipos 5/16 = existe linha `status 1`. Linhas `status 3` não contam para nada (R2).

### 31.8 Preview e widget

> **Superado no preview** pela feature 012 ([`campaign-page-layout.md` §8](./campaign-page-layout.md#8-dentro-do-preview-do-construtor)):
> o preview não mostra mais o corpo "como se inscrito". Ele usa `EntryMethodCard
> density="compact"` com as linhas de visitante (título, pontos e selos; sem ação e sem painel),
> coerente com D6/US5. O item abaixo vale só para a densidade `comfortable`.

- **Preview** (inerte): cada `kind` mostra o corpo `available` + inscrito com dados de exemplo:
  indicação com o link `https://…/c/{slug}?ref=…` e "0 de N indicações" (ou "Nenhuma indicação
  ainda"); envio com o bloco "O que enviar" e o campo vazio; compra com o campo do pedido se houver
  rótulo; pesquisa com todas as perguntas vazias; newsletter com a caixa desmarcada e "Usaremos o
  e-mail da sua inscrição." (sem endereço); fidelidade com o botão.
- Os campos refletem o construtor na hora (texto de consentimento, perguntas, opções, instruções,
  rótulo do pedido, limite).
- **Widget**: mesmo cartão. O envio de arquivo funciona no widget (mesmo endpoint).

### 31.9 Checklist de acessibilidade (delta)

| Requisito | Como fica |
|---|---|
| Rótulos (1.3.1, 3.3.2) | Arquivo/Comprovante, pedido, link e consentimento com `<label for>`; perguntas da pesquisa em `fieldset/legend`; o `textarea` de texto livre usa `aria-labelledby` da legenda |
| Erro identificado e sugestão (3.3.1, 3.3.3) | Ícone + texto + borda; a mensagem diz o que fazer (tipo, limite, pergunta) |
| Anúncios (4.1.3) | `{id}-msg` e o resumo da pesquisa em `assertive`, esvaziados a cada envio; "Link copiado.", envio recebido e recusa da fidelidade em `polite` |
| Não só cor (1.4.1) | "Em análise", "Recusado", "Limite atingido", "(obrigatória)" sempre em texto + ícone |
| Alvos (2.5.5 como meta do projeto) | botões `min-h-12`, botão do campo de arquivo `min-h-11`, opções e links do resumo `min-h-11`, "Remover arquivo" `size-11` |
| Foco (2.4.3, 2.4.7) | erro → campo; pesquisa → fica no botão; sucesso do envio → botão "Em análise"; Copiar mantém o foco; anel `outline-ring` nos dois tons |
| Contraste (1.4.3, 1.4.11) | só pares do tema: `foreground` sobre `warning-subtle`, `danger-subtle`, `success-subtle` e `surface-2`; `muted-foreground` sobre `surface`/`surface-2`; borda `input` (≥ 3:1). axe 0 violações a 375 e 1280 px nos dois tons |
| Reflow (1.4.10) | campo + botão empilham abaixo de `@sm/page`; nomes de arquivo `truncate`, link `font-mono` dentro de `min-w-0`, motivos e opções com `break-words`. Sem rolagem horizontal de 375 a 1280 px |

---

## 32. Envios e moderação na tela de participantes (feature 009, D3)

> T005. Fonte: `spec.md` US2, US4, FR-005 a FR-007, FR-010, FR-012, `contracts/frontend-ui.md`
> §"Participantes" e `contracts/api.md` §4–§6. Alvo: `Pages/ParticipantListPage`. Mockup:
> [`mockups/participant-submissions.html`](./mockups/participant-submissions.html).

### 32.1 Onde fica: abas Participantes | Envios

- `Tabs` (Radix, §9) logo abaixo do `PageHeader`: **Participantes ({total})** e **Envios**. A aba
  Envios só existe quando a campanha tem tarefa tipo 5 ou 16 **ou** já tem envios (tarefa removida
  depois de receber envios). Sem ela, a tela fica como hoje (sem abas).
- **Contador de pendentes** dentro da aba: Badge `bg-warning-subtle text-foreground` com
  `fa-hourglass-half text-warning` e o **texto** "3 em análise" (nunca só um número ou uma bolinha).
  Nome acessível da aba: "Envios 3 em análise". Sem pendentes, o selo some.
- A aba guarda o estado na URL (`?tab=envios`) para o organizador voltar direto da notificação ou do
  link "Envios" do construtor (entry-methods.md §10).
- **Exportar newsletter (CSV)**: Button `outline` `fa-envelope-open-text` nas ações do `PageHeader`,
  ao lado de "Exportar CSV"/"Exportar JSON", só quando a campanha tem tarefa tipo 4. Baixa
  `GET api/Client/newsletter/{campaignId}` com `fetch` autenticado (mesmo padrão do export atual;
  nome do arquivo do `Content-Disposition`). Enquanto baixa: Spinner + "Exportando…". Falha: o
  `Alert danger` da página com "Não foi possível exportar a lista da newsletter." Lista vazia: o CSV
  sai só com o cabeçalho (o servidor decide) e o toast `info` "Ninguém assinou a newsletter ainda."
  quando o corpo tiver uma linha.

### 32.2 Cabeçalho da aba e filtro

- Título `h2` "Envios de arquivo e comprovante" + frase `text-sm` "**3** envios aguardam sua
  decisão." (`fa-hourglass-half text-warning`); sem pendentes: "Nenhum envio aguardando decisão."
  (`fa-circle-check text-success`).
- **Filtro**: `fieldset` com `legend` "Mostrar" e 4 rádios nativos em pílulas (`sr-only` no input,
  rótulo visível): **Em análise (3)**, **Aprovados (12)**, **Recusados (2)**, **Todos (17)**. Pílula:
  `flex min-h-11 items-center gap-2 rounded-full border border-input bg-surface px-4 text-sm
  font-semibold` ; marcada: `border-2 border-primary bg-primary-subtle` **+ `fa-check`** (não só
  cor); foco `has-[:focus-visible]:outline-…`. Padrão: **Em análise**. Setas trocam (rádio nativo).
- Os dados vêm numa chamada (`getSubmissions(campaignId)` sem `status`) e o filtro é no cliente:
  assim as contagens de todas as pílulas existem sem chamadas extras.

### 32.3 Lista de envios

`<ul aria-label="Envios">` de cartões (não tabela: cabe a 375 px sem rolagem). Mais recentes
primeiro. Cada item:

```html
<li><article aria-labelledby="sub-{id}-n" class="flex min-w-0 flex-col gap-3 rounded-lg border border-border bg-surface p-4 shadow-sm">
  <div class="flex flex-wrap items-start gap-3">
    <span aria-hidden="true" class="grid size-10 … ring-1 ring-inset ring-foreground/10" style="(tile do tipo)"><i …></i></span>
    <div class="min-w-0 flex-1">
      <h3 id="sub-{id}-n" class="break-words text-base font-semibold">{nome} <span class="text-sm font-normal break-all text-muted-foreground">{e-mail}</span></h3>
      <p class="break-words text-sm">{título da tarefa} <span class="text-muted-foreground">· {Enviar arquivo | Compra manual} · +N pontos</span></p>
      <dl class="flex flex-wrap gap-x-4 gap-y-1 text-sm text-muted-foreground mt-1">
        <div class="flex gap-1"><dt>Enviado em</dt><dd><time>…</time></dd></div>
        <div class="flex gap-1"><dt>Pedido</dt><dd class="font-mono text-foreground">{orderNumber}</dd></div>   ← só se houver
        <div class="flex gap-1"><dt>Arquivo</dt><dd>Imagem JPG | PDF</dd></div>
      </dl>
    </div>
    <Badge>{status}</Badge>
  </div>
  <div class="flex flex-wrap gap-2"> [Ver imagem | Abrir PDF]  <div class="ml-auto flex flex-wrap gap-2">[Recusar] [Aprovar]</div> </div>
  [visualizador]
</article></li>
```

| Status | Badge | Ações | Extra |
|---|---|---|---|
| Em análise (2) | `bg-warning-subtle text-foreground`, `fa-hourglass-half text-warning`, "Em análise" | Ver/Abrir + **Recusar** + **Aprovar** | — |
| Aprovado (1) | `bg-success-subtle text-success`, `fa-circle-check`, "Aprovado · +N pontos" (`entriesEarned`) | Ver/Abrir | `dt` "Aprovado em" (`reviewedAt`) |
| Recusado (3) | `bg-danger-subtle text-danger`, `fa-circle-xmark`, "Recusado" | Ver/Abrir | `dt` "Recusado em"; bloco `bg-surface-2` "**Motivo:** {texto puro}" (sem motivo: "Sem motivo informado.") |

- **Aprovar**: Button `success` (`bg-success text-success-foreground hover:bg-success-hover`,
  `fa-check`), **sem confirmação** (SC-003: decidir em < 30 s; aprovar é o caso comum e o efeito, +N
  pontos, está no próprio cartão). Nome: "Aprovar envio de {nome}, +N pontos". Enquanto chama:
  `aria-busy` + Spinner "Aprovando…"; os dois botões da linha ficam `aria-disabled`.
- **Recusar**: Button `outline` com `border-danger text-danger hover:bg-danger-subtle`, `fa-xmark`;
  abre o modal do §32.5.
- **Depois de decidir**: o badge troca, os botões somem, as contagens e o selo da aba atualizam, a
  região `aria-live="polite"` da página anuncia "Envio de Ana Souza aprovado. +5 pontos." /
  "Envio de Ana Souza recusado.". No filtro "Em análise" o item **sai** da lista; o foco vai para o
  "Aprovar" do próximo pendente (ou, sem pendentes, para o painel da aba, `tabIndex=0`, que mostra o
  estado vazio).
- **Erros**: `SUBMISSION_ALREADY_REVIEWED` (409) → toast `info` "Este envio já foi decidido. A lista
  foi atualizada." + recarrega a lista; `SUBMISSION_ENTRY_DELETED` → toast `warning` "A tarefa deste
  envio foi removida. Ele não pode mais ser aprovado." + recarrega; rede → toast `error`
  "Não foi possível salvar a decisão. Tente de novo."
- Campanha encerrada: tudo continua igual (a decisão vale depois do término).

### 32.4 Visualizador do arquivo

- **Imagem** (`fileContentType` `image/*`): Button `outline` "Ver imagem" (`fa-image` + chevron),
  `aria-expanded` + `aria-controls`; abre **na própria linha** um painel
  `rounded-md border border-border bg-transparency-grid p-2` (o xadrez mostra transparência de
  PNG). Ao abrir: `clientService.getSubmissionFile(id)` → Blob → `URL.createObjectURL`; enquanto
  carrega, Skeleton `h-48` + "Carregando imagem…" (`aria-busy` no painel). Imagem
  `mx-auto block max-h-80 w-auto max-w-full object-contain`, `alt="Arquivo enviado por {nome} para
  “{tarefa}”"`. Rodapé `bg-surface` com "Imagem carregada só para você. Não fica pública." e o link
  "Abrir em nova aba" (abre o mesmo Blob URL). O texto do botão vira "Ocultar imagem". Fechar
  (ou desmontar a linha) **revoga** o Blob URL. Um painel aberto por vez não é exigido.
- **PDF** (`application/pdf`): Button `outline` "Abrir PDF" (`fa-file-pdf` +
  `fa-arrow-up-right-from-square`, `sr-only` "de {nome} (abre em nova aba)"). No clique: abre a aba
  **antes** do `await` (`window.open('', '_blank')`, para não ser bloqueada), busca o Blob e troca a
  `location` da aba para o Blob URL; revoga depois de 60 s. Falha: fecha a aba e mostra o erro.
- **Falha ao abrir**: dentro do painel (ou no lugar dele, para PDF),
  `bg-surface-2` com `fa-circle-exclamation text-danger`: "Não foi possível abrir o arquivo. Tente de
  novo em instantes."
- O arquivo nunca vira `<a href>` com URL do provedor nem com a chave (R3).

### 32.5 Modal "Recusar envio"

`Modal size="sm"` (§10; tela cheia abaixo de `sm` não é necessária: o conteúdo cabe).

| Parte | Especificação |
|---|---|
| Título | "Recusar envio de {nome}?" |
| Descrição | "{tarefa} · enviado em {data}. O participante vê o motivo e pode enviar de novo. Nenhum ponto é creditado." |
| Campo | `Textarea rows={3} maxLength={300}` rótulo "Motivo (opcional)", placeholder "Ex.: A foto está ilegível.", dica "Aparece para o participante como “Recusado: motivo”. Até 300 caracteres." + contador `{n}/300` |
| Botões | "Cancelar" (`outline`) e "Recusar envio" (`danger`, `fa-xmark`). Enter no textarea quebra linha; envia pelo botão |
| Foco | inicial no **textarea** (escrever o motivo é o próximo passo provável); ao fechar, volta ao "Recusar" da linha (ou ao próximo pendente, se recusou) |
| Enviando | "Recusar envio" com Spinner + "Recusando…", `aria-disabled`; o modal não fecha por Esc/fora enquanto envia |

O motivo é aparado; vazio vai como `null`.

### 32.6 Estados vazios e de falha

| Caso | Exibição |
|---|---|
| Carregando | 3 Skeletons de cartão (`h-28 rounded-lg`) |
| Filtro sem itens | bloco `rounded-lg border border-dashed border-border bg-surface px-4 py-8 text-center text-sm text-muted-foreground` com `fa-inbox`: Em análise "Nenhum envio em análise. Tudo em dia!"; Aprovados "Nenhum envio aprovado."; Recusados "Nenhum envio recusado." |
| Campanha sem envios | mesmo bloco com `fa-file-arrow-up`: "Nenhum envio ainda. Quando um participante enviar um arquivo ou comprovante, ele aparece aqui." |
| Falha ao carregar | `Alert warning` "Não foi possível carregar os envios." + Button `outline sm` "Tentar de novo" (como §29.1) |

### 32.7 Pesquisa no modal "Respostas" (§29)

- A coluna "Respostas" passa a contar a pesquisa (tipo 46) como **uma** tarefa respondida.
- Grupo da pesquisa: mesmo `<section>` do §29.2, tile `accent` `fa-square-poll-vertical`, subtítulo
  "Pesquisa · {N} perguntas". Dentro da `<figure>`, um `<dl class="flex flex-col gap-3">` com o
  **retrato** (`answers`, R8): `dt` = texto da pergunta **da época** (`text-sm font-semibold`,
  numerado pela ordem do retrato), `dd` = resposta:
  - `text` → texto (`whitespace-pre-wrap break-words [overflow-wrap:anywhere]`);
  - `single` → o texto da opção;
  - `multiple` → `<ul class="ml-5 list-disc">` uma opção por item;
  - pergunta sem resposta (opcional) → `fa-minus` + "Sem resposta" (`text-muted-foreground`).
  - `figcaption` com a data de `completedAt`.
- Tudo como **nó de texto** (nunca `dangerouslySetInnerHTML`): o mockup injeta `<b>Morango</b>` e
  ele aparece literalmente.
- Sem resposta da pesquisa inteira: o "Sem resposta" do §29.2.
- O modal não mostra arquivos nem consentimentos (eles ficam em Envios e no CSV da newsletter).

### 32.8 Checklist de acessibilidade (delta)

| Requisito | Como fica |
|---|---|
| Estado não só por cor (1.4.1) | badges com ícone + texto; pílula marcada com `fa-check` + borda 2 px; contador da aba em texto |
| Nomes (4.1.2, 2.5.3) | "Aprovar envio de {nome}, +N pontos", "Recusar envio de {nome}", "Abrir PDF de {nome} (abre em nova aba)" começam pelo texto visível; "Ver imagem" com `aria-expanded` |
| Anúncios (4.1.3) | decisões em `polite` pela região da página |
| Alvos | botões e pílulas `min-h-11`; link "Abrir em nova aba" `min-h-11` |
| Reflow (1.4.10) | cartões em vez de tabela; e-mail `break-all`; ações quebram linha. Sem rolagem horizontal de 375 a 1280 px; a lista de abas tem `overflow-x-auto` própria (só se a tradução crescer) |
| Contraste | `foreground`/`warning-subtle`, `success`/`success-subtle`, `danger`/`danger-subtle`, `success-foreground`/`success`, `danger-foreground`/`danger` nos dois tons (o mockup prova o modal no escuro); axe 0 violações |

---

## 33. Textos (pt) da feature 009 (D4)

Chaves sugeridas; o `react-developer` traduz `en` e `es` (os CTAs en/es estão no §31.1).

### 33.1 Cartão público

| Chave | Texto |
|---|---|
| `entryActions.<key>.cta` | §31.1 |
| `entryMethod.referral.pointsBadge_one` / `_other` | +{{count}} por indicação |
| `entryMethod.referral.intro_one` / `_other` | Você ganha {{count}} ponto / {{count}} pontos para cada amigo que se inscrever pelo seu link. |
| `entryMethod.referral.linkLabel` | Seu link de indicação |
| `entryMethod.referral.copy` / `copied` | Copiar / Copiado |
| `entryMethod.referral.copyName` | Copiar link de indicação |
| `entryMethod.referral.copiedAnnounce` | Link copiado. |
| `entryMethod.referral.copyFailed` | Não foi possível copiar. O link está selecionado: use Ctrl+C. |
| `entryMethod.referral.share` / `shareName` | Compartilhar / Compartilhar link de indicação |
| `entryMethod.referral.shareWhatsapp` / `shareEmail` | WhatsApp / E-mail |
| `entryMethod.referral.countLimit` | {{count}} de {{limit}} indicações |
| `entryMethod.referral.count_zero` / `_one` / `_other` | Nenhuma indicação ainda / 1 indicação / {{count}} indicações |
| `entryMethod.referral.capped` | Limite atingido |
| `entryMethod.referral.cappedText` | Você já ganhou os pontos de todas as indicações. Seus amigos ainda podem participar pelo link, mas novas indicações não somam pontos. |
| `entryMethod.referral.lockedNote` | As indicações só valem pontos depois que esta tarefa for liberada. Amigos que se inscreverem antes disso não contam. |
| `public.refer_description` (troca) | Compartilhe a campanha com seus amigos. |
| `entryMethod.upload.formLabel` / `purchase.formLabel` | Enviar arquivo: {{title}} / Enviar comprovante: {{title}} |
| `entryMethod.upload.howTo` / `purchase.howTo` | O que enviar / Como comprovar |
| `entryMethod.upload.fileLabel` / `purchase.fileLabel` | Arquivo / Comprovante |
| `entryMethod.upload.hint` | JPG, PNG, WEBP, GIF ou PDF, até 10 MB. Os pontos entram quando o organizador aprovar. |
| `entryMethod.upload.removeFile` | Remover arquivo {{name}} |
| `entryMethod.upload.size` | {{size}} MB |
| `entryMethod.purchase.orderOptional` | {{label}} (opcional) |
| `entryMethod.upload.submit` / `resubmit` | Enviar / Enviar de novo |
| `entryMethod.upload.submitting` | Enviando arquivo… |
| `entryMethod.upload.sentAnnounce` | Arquivo enviado. Os pontos entram quando o organizador aprovar. |
| `entryMethod.state.pending` | Em análise |
| `entryMethod.upload.pendingNote_one` / `_other` | Recebemos seu arquivo em {{date}} às {{time}}. O ponto entra / Os {{count}} pontos entram quando o organizador aprovar. |
| `entryMethod.state.rejected` | Recusado: {{reason}} Você pode enviar de novo. |
| `entryMethod.state.rejectedNoReason` | Recusado. O organizador não informou o motivo. Você pode enviar de novo. |
| `entryMethod.upload.approved` / `purchase.approved` | Arquivo aprovado pelo organizador. / Comprovante aprovado pelo organizador. |
| `entryMethod.survey.formLabel` | Responder pesquisa: {{title}} |
| `entryMethod.survey.required` | (obrigatória) |
| `entryMethod.survey.textPlaceholder` / `textHint` | Sua resposta / Até 300 caracteres. |
| `entryMethod.survey.multipleHint` | Marque quantas quiser. |
| `entryMethod.survey.submit` | Enviar respostas |
| `entryMethod.survey.summary_one` / `_other` | Falta 1 resposta obrigatória: / Faltam {{count}} respostas obrigatórias: |
| `entryMethod.survey.questionLink` | Pergunta {{n}} |
| `entryMethod.survey.done` | Respostas enviadas. Obrigado! |
| `entryMethod.newsletter.formLabel` | Assinar a newsletter: {{title}} |
| `entryMethod.newsletter.emailNote` | Usaremos o e-mail da sua inscrição: {{email}}. Você pode cancelar quando quiser. |
| `entryMethod.newsletter.emailNoteNoValue` | Usaremos o e-mail da sua inscrição. |
| `entryMethod.newsletter.submit` | Assinar |
| `entryMethod.newsletter.done` | Você assinou a newsletter. |
| `entryMethod.loyalty.intro` / `introNoName` | Já participou de outra campanha de {{organizer}}? Resgate seus pontos extras. / Já participou de outra campanha deste organizador? Resgate seus pontos extras. |
| `entryMethod.loyalty.checking` | Verificando… |

### 33.2 Erros (`entryMethod.errors.<code>`)

| Código | Texto | Onde aparece |
|---|---|---|
| `FILE_REQUIRED` | Escolha um arquivo para enviar. | `{id}-msg` do cartão de envio |
| `INVALID_FILE_TYPE` | Tipo de arquivo não aceito. Envie JPG, PNG, WEBP, GIF ou PDF. | idem |
| `FILE_TOO_LARGE` | O arquivo passa de 10 MB. Escolha um arquivo menor. | idem (servidor) |
| `FILE_TOO_LARGE_size` (local) | O arquivo tem {{size}} MB. O limite é 10 MB: escolha um arquivo menor. | idem (checagem local) |
| `SUBMISSION_PENDING` | Seu envio anterior ainda está em análise. Aguarde a resposta do organizador. | toast `error` + cartão vira "Em análise" |
| `REFERRAL_AUTOMATIC` | As indicações contam sozinhas quando um amigo se inscreve pelo seu link. | toast `info` (não deveria acontecer: o cartão não chama o endpoint) |
| `INVALID_SURVEY` | Algumas respostas precisam de ajuste. Confira as perguntas marcadas. | resumo da pesquisa |
| `CONSENT_REQUIRED` | Marque a caixa para confirmar que quer receber a newsletter. | `{id}-msg` da newsletter |
| `EMAIL_REQUIRED` | Esta tarefa precisa de um e-mail na sua inscrição. | apoio do cartão bloqueado (newsletter, fidelidade) |
| `LOYALTY_NOT_ELIGIBLE` | Bônus para quem já participou antes de outras campanhas deste organizador. Continue com as outras tarefas! | `{id}-msg` (`polite`) da fidelidade |
| `network` (já existe) | Não foi possível enviar. Verifique a conexão e tente de novo. | todas |

Validação local da pesquisa (`entryMethod.survey.errors.*`): `textRequired` "Responda esta
pergunta.", `singleRequired` "Escolha uma opção.", `multipleRequired` "Marque pelo menos uma
opção.", `tooLong` "Use até 300 caracteres.", `invalidOption` "Escolha uma das opções da lista."

### 33.3 Moderação e exportação (`participantList.*`)

| Chave | Texto |
|---|---|
| `tabs.participants` | Participantes ({{count}}) |
| `tabs.submissions` | Envios |
| `submissions.pendingBadge` | {{count}} em análise |
| `submissions.title` | Envios de arquivo e comprovante |
| `submissions.pendingSentence_one` / `_other` | **1** envio aguarda sua decisão. / **{{count}}** envios aguardam sua decisão. |
| `submissions.noPending` | Nenhum envio aguardando decisão. |
| `submissions.filterLegend` | Mostrar |
| `submissions.filter.pending` / `approved` / `rejected` / `all` | Em análise ({{count}}) / Aprovados ({{count}}) / Recusados ({{count}}) / Todos ({{count}}) |
| `submissions.listLabel` | Envios |
| `submissions.kind.upload` / `purchase` | Enviar arquivo / Compra manual |
| `submissions.points_one` / `_other` | +1 ponto / +{{count}} pontos |
| `submissions.submittedAt` / `approvedAt` / `rejectedAt` | Enviado em / Aprovado em / Recusado em |
| `submissions.order` | Pedido |
| `submissions.file` / `fileImage` / `filePdf` | Arquivo / Imagem {{ext}} / PDF |
| `submissions.status.pending` / `approved` / `rejected` | Em análise / Aprovado · +{{count}} pontos / Recusado |
| `submissions.reason` / `noReason` | Motivo: / Sem motivo informado. |
| `submissions.viewImage` / `hideImage` | Ver imagem / Ocultar imagem |
| `submissions.imageAlt` | Arquivo enviado por {{name}} para “{{task}}” |
| `submissions.loadingImage` | Carregando imagem… |
| `submissions.privateNote` | Imagem carregada só para você. Não fica pública. |
| `submissions.openNewTab` | Abrir em nova aba |
| `submissions.openPdf` / `openPdfName` | Abrir PDF / Abrir PDF de {{name}} (abre em nova aba) |
| `submissions.fileFailed` | Não foi possível abrir o arquivo. Tente de novo em instantes. |
| `submissions.approve` / `approveName` / `approving` | Aprovar / Aprovar envio de {{name}}, +{{count}} pontos / Aprovando… |
| `submissions.reject` / `rejectName` | Recusar / Recusar envio de {{name}} |
| `submissions.approvedAnnounce` | Envio de {{name}} aprovado. +{{count}} pontos. |
| `submissions.rejectedAnnounce` | Envio de {{name}} recusado. |
| `submissions.rejectTitle` | Recusar envio de {{name}}? |
| `submissions.rejectDescription` | {{task}} · enviado em {{date}}. O participante vê o motivo e pode enviar de novo. Nenhum ponto é creditado. |
| `submissions.rejectReason` / `rejectReasonHint` / `rejectReasonPlaceholder` | Motivo (opcional) / Aparece para o participante como “Recusado: motivo”. Até 300 caracteres. / Ex.: A foto está ilegível. |
| `submissions.rejectConfirm` / `rejecting` / `cancel` | Recusar envio / Recusando… / Cancelar |
| `submissions.emptyPending` / `emptyApproved` / `emptyRejected` | Nenhum envio em análise. Tudo em dia! / Nenhum envio aprovado. / Nenhum envio recusado. |
| `submissions.emptyAll` | Nenhum envio ainda. Quando um participante enviar um arquivo ou comprovante, ele aparece aqui. |
| `submissions.loadFailed` / `retry` | Não foi possível carregar os envios. / Tentar de novo |
| `submissions.errors.SUBMISSION_ALREADY_REVIEWED` | Este envio já foi decidido. A lista foi atualizada. |
| `submissions.errors.SUBMISSION_ENTRY_DELETED` | A tarefa deste envio foi removida. Ele não pode mais ser aprovado. |
| `submissions.errors.network` | Não foi possível salvar a decisão. Tente de novo. |
| `exportNewsletter` / `exportingNewsletter` | Exportar newsletter (CSV) / Exportando… |
| `exportNewsletterFailed` | Não foi possível exportar a lista da newsletter. |
| `exportNewsletterEmpty` | Ninguém assinou a newsletter ainda. |
| `answers.surveyKind_one` / `_other` | Pesquisa · 1 pergunta / Pesquisa · {{count}} perguntas |

---

## 34. Cartões públicos Confirmar e-mail e Convidar amigos por e-mail (feature 010, D2)

> Feature `specs/010-transactional-emails` (T004). Fonte: `spec.md` US1–US3, FR-008 a FR-013,
> `contracts/frontend-ui.md` §"Página pública", `contracts/api.md` e `research.md` R7, R9. Mockup:
> [`mockups/entry-email-cards.html`](./mockups/entry-email-cards.html) (tons claro e escuro, até
> 375 px e até 560 px). Alvo: `Components/EntryMethodCard` (`ConfirmEmailCard.tsx`,
> `EmailInviteCard.tsx`). Sem token novo. **Status: aguardando o gate T011.**

Vale tudo do §27 e do §31: cabeçalho com tile, título, selos e selo de pontos; `aria-disabled` em
vez de `disabled`; região `{id}-msg` sempre presente e esvaziada antes de cada envio; anúncio
"+N pontos!…" pela região `aria-live` da página; foco no botão "Concluída" depois do sucesso;
Preview inerte.

### 34.1 Catálogo: ícone, tile e CTA

| Tipo | `key` | `kind` | Ícone | Tile | CTA pt | CTA en | CTA es | Selo de pontos |
|---|---|---|---|---|---|---|---|---|
| 50 | `confirmEmail` | `confirmEmail` | `faEnvelopeCircleCheck` | `accent` | Confirmar e-mail | Confirm email | Confirmar correo | "+N pontos" |
| 51 | `emailInvite` | `emailInvite` | `faPaperPlane` | `accent` | Convidar amigos | Invite friends | Invitar amigos | "+N por convite" (`entryMethod.emailInvite.pointsBadge`) |

Categoria `engagement` (como já está em `entryActionCatalog.ts`). Os dois são "uma vez só" (sem
`doneToday`); o 51 nunca é obrigatório.

### 34.2 Confirmar e-mail (`confirmEmail`, tipo 50)

| Estado | Quando | Corpo |
|---|---|---|
| **Disponível** (`available`) | inscrito, com e-mail, `myParticipant.emailVerified = false` | frase `text-sm` "Vamos enviar um link para **{email}**. Abra o e-mail e toque no botão para ganhar os pontos." (sem o e-mail no cliente: "…para o e-mail da sua inscrição.") + Button `accent` largura total **Enviar link de confirmação** (`fa-paper-plane`), `aria-describedby` da frase e de `{id}-msg` |
| **Enviando** | `POST send-confirmation` em andamento | botão `aria-disabled` + `aria-busy`, Spinner + "Enviando link…" |
| **Enviado** (`sent`, só na sessão) | resposta de sucesso | nota `bg-success-subtle` `fa-envelope-circle-check text-success`: "**Enviamos um link para {email}.** Abra o e-mail e toque em “Confirmar meu e-mail”. O link vale por 24 horas." + dica `muted` "Não chegou? Confira o spam e a aba Promoções." + Button `outline` largura total **Reenviar link** (`fa-rotate-right`), `aria-disabled` durante a contagem + linha `tabular-nums` "Você poderá reenviar em {n} s." (depois: "Você já pode reenviar o link.") |
| **Já confirmado** | `emailVerified = true` e a tarefa ainda sem linha (tarefa criada depois da confirmação) | `fa-circle-check text-success` + "Seu e-mail já está confirmado." + Button `accent` **Receber os pontos** (`fa-gift`) → `complete-entry` (credita direto, R7) |
| **Sem e-mail** (`noEmail`) | inscrição sem e-mail ou `EMAIL_REQUIRED` | botão bloqueado "Confirmar e-mail" (`fa-at`) + `font-semibold` "Esta tarefa precisa de um e-mail na sua inscrição." |
| **Concluída** (`done`) | existe linha do tipo 50 | card `done` + "Concluída" + "E-mail confirmado." |
| Bloqueada / encerrada / não inscrito | §3.2 | como qualquer tarefa |

- **Contagem de 60 s** (também quando o servidor responde `CONFIRMATION_RATE_LIMITED`: usa
  `retryAfterSeconds`). O número visível **não** fica em região `live`. Uma região
  `sr-only aria-live="polite"` do cartão anuncia só: ao enviar "Enviamos um link para {email}. Você
  poderá reenviar em 60 segundos."; em 30 e 10 s "Você poderá reenviar em {n} segundos."; ao
  liberar "Você já pode reenviar o link.". O foco vai para o botão Reenviar ao entrar no estado
  (ele continua focável com `aria-disabled`). Reenviar com sucesso recomeça a contagem e anuncia
  "Link reenviado para {email}. …".
- O estado `sent` vive só no componente: ao recarregar a página, volta a **Disponível** (o botão
  diz "Reenviar link de confirmação" quando a campanha exige verificação, porque a inscrição já
  mandou o link; frase "Enviamos um link quando você se inscreveu. Não chegou? Peça outro.").
- `EMAIL_ALREADY_CONFIRMED` no envio: recarrega `myParticipant`/`myEntries`; o cartão vai para
  **Já confirmado** ou **Concluída**, sem toast de erro.
- Os pontos do tipo 50 entram na página `/c/:slug/confirm-email` (§35.1), não no cartão. Ao voltar
  para a campanha, `myEntries` recarrega e o cartão aparece **Concluída**.

### 34.3 Convidar amigos por e-mail (`emailInvite`, tipo 51)

Ordem do corpo (inscrito e liberado):

1. Frase `text-sm` "Ganhe **{pontos} pontos** por amigo convidado, até **{limite} convites**."
   (`limite` = `referralLimit` ou 20).
2. Contador `m-support font-semibold` `fa-users` "{n} de {limite} convites" + barra
   `h-1.5` `bg-primary` (`aria-hidden`, o texto já diz).
3. Formulário (`<form novalidate aria-label="Convidar amigos por e-mail: {título}">`):
   - `fieldset` + `legend` "E-mails dos amigos"; `<ol>` de linhas. Cada linha: `<label for>`
     visível "E-mail do amigo {n}" + `Input type="email" inputMode="email" autoComplete="off"
     autoCapitalize="none" spellCheck={false}` placeholder "nome@exemplo.com" + Button `outline`
     ícone `size-12` `fa-xmark` `aria-label="Remover e-mail do amigo {n}"` (escondido quando só há 1
     linha) + `<p id="{campo}-err">` do erro do campo (`aria-describedby`).
   - Button `outline` **Adicionar outro e-mail** (`fa-plus`), alinhado à esquerda; some quando as
     linhas chegam ao máximo. **Máximo de linhas** = `min(5, limite − enviados)`.
   - Dica `muted`: "Até {max} neste envio: faltam {restantes} convites que pontuam." (1: "falta 1
     convite que pontua").
   - Nota `bg-surface-2` `fa-circle-info`: "Cada amigo recebe um e-mail do Viralt com o seu nome e o
     link da campanha. Não dá para escrever uma mensagem, e cada e-mail só recebe um convite por
     campanha."
   - `{id}-msg` (`assertive`) + Button `accent` largura total **Enviar convites** (`fa-paper-plane`).
4. **Resultado do envio** (depois de enviar): `section` `bg-surface-2 rounded-md p-3` com `h4`
   "Resultado do envio" (`tabIndex=-1`, recebe o foco), resumo e `<ul>` com uma linha por e-mail:
   ícone `aria-hidden` + e-mail `font-semibold break-all` + texto do status (§36.2). Cor só no ícone;
   o texto do status é `text-foreground`.
5. **Convites enviados ({n})**: `h4` + `<ul>` em caixa `divide-y` com `maskedEmail` (`font-mono
   break-all`, ex. `an***@gmail.com`) e chip: **Inscreveu-se** (`bg-success-subtle`,
   `fa-user-check text-success`) ou **Convidado em {d/M}** (`bg-muted`, `fa-clock`). Linhas
   `min-h-11`. Fonte: `myInvites(token)`. Mais de 5: mostra os 5 mais recentes + "E mais {n}. Os
   endereços aparecem parcialmente para proteger seus amigos."

**Validação local** (antes de chamar a API, por campo, `aria-invalid` + erro no campo, foco no
primeiro com erro): formato (`INVALID_EMAIL`), o próprio e-mail (`SELF`, se o cliente souber o
e-mail), repetido na lista (`DUPLICATE`). Campos vazios são ignorados; todos vazios →
`{id}-msg` "Digite pelo menos um e-mail." e foco no primeiro campo. O servidor confere tudo de novo.

**Depois da resposta** (`results[]`):
- Linhas com `INVALID_EMAIL` e `SEND_FAILED` **voltam para os campos** (com o erro no campo) para
  corrigir ou tentar de novo; as demais saem do formulário.
- Resumo (`polite` pela região da página; `assertive` se `NO_INVITE_SENT`): "{n} convites enviados:
  +{p} pontos. {m} e-mails não foram enviados." (variações §36.2).
- Contador, barra, máximo de linhas e a lista "Convites enviados" recarregam (`myEntries`,
  `myInvites`).
- `NO_INVITE_SENT` (`sucesso: false`): resultado aparece igual, com o resumo "Nenhum convite foi
  enviado. Confira os e-mails abaixo."

| Estado | Corpo |
|---|---|
| **Enviando** | form `aria-busy`, campos `readOnly`, botão Spinner + "Enviando convites…" |
| **Limite atingido** (enviados ≥ limite) | card `done` + chip `bg-surface text-success` `fa-flag-checkered` "Limite atingido"; contador "{limite} de {limite} convites"; "Você já enviou todos os convites desta tarefa e ganhou **{total} pontos**."; sem formulário; lista continua |
| **Aguardando e-mail** (`waitingEmail`, campanha exige verificação) | sem formulário; botão bloqueado "Convidar amigos" (`fa-envelope-circle-check`) + "Confirme seu e-mail para liberar esta tarefa." |
| Bloqueada / encerrada / não inscrito | §3.2; a lista "Convites enviados" continua se houver |

O participante sem e-mail **pode** convidar (o e-mail próprio só serve para recusar `SELF`).

### 34.4 Estado novo em `entryMethodState.ts`

| Estado | Quando | Prioridade |
|---|---|---|
| `waitingEmail` | campanha com `requireEmailVerification`, participante inscrito com `emailVerified = false`, tarefa **não** é do tipo 50 | logo depois de `closed` e antes de `locked`/`waitingMandatory`. Botão bloqueado com o CTA da tarefa e `fa-envelope-circle-check`; apoio "Confirme seu e-mail para liberar esta tarefa." (`aria-describedby`). Formulários (pergunta, código, arquivo…) não aparecem |
| `inviteCapped` | tipo 51 e enviados ≥ limite | visual `done` + "Limite atingido" |

### 34.5 Preview e widget

- Preview (inerte): tipo 50 em **Disponível** com "…para o e-mail da sua inscrição."; tipo 51 com 1
  campo vazio, "0 de {limite} convites" e sem lista.
- Widget: mesmos cartões; o link de confirmação abre `/c/:slug/confirm-email` (página cheia).

### 34.6 Checklist de acessibilidade (delta)

| Requisito | Como fica |
|---|---|
| Rótulos (1.3.1, 3.3.2) | cada campo de e-mail com `<label for>` visível e numerado; `fieldset/legend` no grupo; "Remover" com nome que diz qual |
| Status não só por cor (1.4.1) | cada resultado tem ícone + texto ("Convite enviado", "Não enviado: …"); chips "Inscreveu-se"/"Convidado em" com texto |
| Anúncios (4.1.3) | contagem do reenvio em `polite` só em 60/30/10 s e ao liberar; resumo do envio `polite` (`assertive` sem nenhum enviado); "Campo do amigo {n} adicionado." / "Campo removido." |
| Foco (2.4.3) | adicionar → campo novo; remover → campo seguinte (ou anterior); erro → primeiro campo inválido; resultado → título "Resultado do envio"; enviar link → botão Reenviar |
| Alvos | botões `min-h-12`, Remover `size-12`, linhas da lista `min-h-11` |
| Reflow (1.4.10) | e-mails com `break-all`; chip quebra para a linha de baixo (`flex-wrap`); nada rola de 375 a 1280 px |
| Contraste | só pares do tema (`foreground` sobre `success-subtle`, `surface-2`, `muted`, `danger-subtle`); axe 0 nos dois tons |

---

## 35. Confirmação de e-mail: páginas e avisos (feature 010, D3 e D4)

> Feature `specs/010-transactional-emails` (T005). Fonte: `spec.md` US1, US2, US4, FR-003 a
> FR-005, FR-008 a FR-010, `contracts/frontend-ui.md` §"Página pública" e §"Painel",
> `research.md` R5–R7. Mockup:
> [`mockups/email-confirmation-pages.html`](./mockups/email-confirmation-pages.html). Sem token
> novo. **Status: aguardando o gate T011.**

### 35.1 Página `/c/:slug/confirm-email?code=…` (participante)

Rota pública, fora do `RequireAuth`, dentro do tema da campanha (`campaignTheme`, `data-tone` do
organizador). Layout: coluna `max-w-md mx-auto px-4 py-10`, um Card `bg-surface p-4 sm:p-6` com
o cabeçalho da campanha (logo/ícone 40 px + título `font-display text-lg truncate`, separador
`border-b`) e o resultado centralizado. Ao montar, chama `POST api/Public/confirm-email { code }`
**uma vez** (guardar contra a dupla execução do StrictMode). Sem `code` → estado **Inválido** sem
chamar a API.

| Estado | Ícone (círculo `size-16`, `aria-hidden`) | Título (`h1`, `font-display text-2xl`, `tabIndex=-1`) | Texto | Ações (empilhadas, largura total) |
|---|---|---|---|---|
| **Carregando** | Spinner 40 px `border-primary` | — | `role="status"`: "Confirmando seu e-mail…" | — |
| **Sucesso com pontos** (`entriesEarned > 0`) | `bg-success-subtle text-success` `fa-circle-check` | E-mail confirmado! | "Você ganhou **+{entriesEarned} pontos**. Agora você tem **{totalEntries} pontos** em {campanha}." | `accent` "Voltar para a campanha" (`fa-arrow-left`) |
| **Sucesso sem pontos** | idem | E-mail confirmado! | "Pronto: sua participação em {campanha} está confirmada." | idem |
| **Vencido** (`CONFIRMATION_LINK_EXPIRED`) | `bg-warning-subtle text-warning` `fa-hourglass-end` | Este link venceu | "Os links de confirmação valem por 24 horas. Peça um novo e use-o em seguida." | `accent` "Pedir novo link" (`fa-paper-plane`) + `outline` "Voltar para a campanha" |
| **Usado** (`CONFIRMATION_LINK_USED`, inclui link substituído) | `bg-muted text-muted-foreground` `fa-link` | Este link já foi usado | "Se você já confirmou seu e-mail, está tudo certo. Se pediu outro link depois deste, use o mais recente." | `accent` "Voltar para a campanha" + `outline` "Pedir novo link" |
| **Inválido** (`INVALID_CONFIRMATION_LINK`) | `bg-danger-subtle text-danger` `fa-link-slash` | Link inválido | "O endereço pode ter sido copiado pela metade. Abra o link direto do e-mail ou peça um novo." | `accent` "Pedir novo link" + `outline` "Voltar para a campanha" |

- Ao sair do carregamento, o foco vai para o `h1` (anunciado pelo leitor de tela) e o título da
  aba vira "{título} | {campanha}". O ícone nunca é o único sinal: o título diz o estado.
- **Voltar para a campanha** → `/c/{slug}` (o `slug` da resposta ou da URL); lá `myEntries` e
  `myParticipant` recarregam.
- **Pedir novo link**: com o `token` do participante desta campanha no aparelho, chama
  `send-confirmation` ali mesmo: botão vira Spinner "Enviando link…" e, no sucesso, nota
  `bg-success-subtle` em região `polite` "**Enviamos um novo link para {email}.** Ele vale por 24
  horas." (botão fica `aria-disabled` com a contagem do §34.2). `CONFIRMATION_RATE_LIMITED` →
  "Aguarde {n} s para pedir outro link." `EMAIL_ALREADY_CONFIRMED` → troca para o estado "Sucesso
  sem pontos". **Sem token no aparelho** (link aberto em outro celular): navega para `/c/{slug}`,
  onde a pessoa entra/inscreve-se e usa o cartão ou o aviso.
- Um 429 da policy `auth` (muitas tentativas por IP) usa o texto `network`/limite do §36.3 com
  "Tentar de novo".

### 35.2 Página `/account/confirm-email?code=…` (organizador)

Rota pública (abre logado ou não), no layout das páginas de conta (`auth.html`): fundo do site
(claro), `max-w-md`, logo `viralt-logo-light` no topo do Card, mesmo bloco de resultado do §35.1
e botões `primary` (padrão do painel). Chama `POST api/auth/confirm-email { code }` uma vez.

| Estado | Título | Texto | Ações |
|---|---|---|---|
| Carregando | — | "Confirmando seu e-mail…" | — |
| Sucesso, logado | E-mail confirmado! | "Sua conta está confirmada. O aviso do painel não aparece mais." | `primary` "Ir para o painel" → `/campaigns`. `AuthContext.emailConfirmed = true` |
| Sucesso, sem sessão | E-mail confirmado! | "Sua conta está confirmada. Entre para continuar." | `primary` "Entrar" → `/account/login` |
| Vencido, logado | Este link venceu | (texto do §35.1) | `primary` "Pedir novo link" (chama `resend-confirmation`, mesmas respostas do aviso §35.3) + `outline` "Ir para o painel" |
| Vencido/inválido, sem sessão | Este link venceu / Link inválido | "…ou entre na sua conta para pedir um novo." | `primary` "Entrar para pedir um novo link" → `/account/login?next=/campaigns` |
| Usado | Este link já foi usado | (texto do §35.1) | `primary` "Ir para o painel" (sem sessão: "Entrar") |
| Inválido, logado | Link inválido | "O endereço pode ter sido copiado pela metade. Abra o link direto do e-mail ou peça um novo." | `primary` "Pedir novo link" + `outline` "Ir para o painel" |

`EMAIL_ALREADY_CONFIRMED` no "Pedir novo link" → estado "Sucesso, logado".

### 35.3 Aviso do painel "Confirme seu e-mail" (D4)

No layout do painel (`Layout.tsx`, área de conteúdo, acima do `h1` da página), enquanto
`emailConfirmed === false`. Não tem "fechar" (some sozinho quando confirma). Container query
própria (`@container/banner`): abaixo de `@lg` o botão fica embaixo do texto; acima, à direita.

```html
<div role="region" aria-labelledby="ec-h" class="flex flex-col gap-3 rounded-lg border border-l-4 border-warning/40 border-l-warning
     bg-warning-subtle p-4 text-foreground @lg/banner:flex-row @lg/banner:items-center">
  <div class="flex min-w-0 flex-1 items-start gap-3">
    <i class="fa-solid fa-envelope-circle-check mt-0.5 text-xl text-warning" aria-hidden="true"></i>
    <div class="min-w-0">
      <p id="ec-h" class="font-semibold">Confirme seu e-mail</p>
      <p id="ec-d" class="text-sm">Enviamos um link para <b class="break-all">{email}</b>. Confirme para garantir que você consiga recuperar o acesso à conta.</p>
      [linha de resultado: sucesso / limite / erro]
    </div>
  </div>
  <div class="flex shrink-0 flex-col gap-1 @lg/banner:items-end">
    <Button variant="outline" aria-describedby="ec-d ec-w" leftIcon="fa-rotate-right">Reenviar e-mail de confirmação</Button>
    <p id="ec-w" class="text-sm text-muted-foreground tabular-nums empty:hidden">{contagem}</p>
  </div>
  <p class="sr-only" aria-live="polite">{anúncios}</p>
</div>
```

| Estado | Botão | Linha de resultado (`text-sm font-semibold`, ícone + texto) |
|---|---|---|
| Padrão | ativo | — |
| Reenviando | `aria-disabled aria-busy`, Spinner + "Reenviando…" | — |
| Reenviado | `aria-disabled` 60 s, "Você poderá reenviar em {n} s." → "Você já pode reenviar o e-mail." | `fa-circle-check text-success` "Enviamos um novo link. Ele vale por 24 horas." |
| Limite (`429 CONFIRMATION_RATE_LIMITED`) | `aria-disabled` até `retryAfterSeconds`; "Disponível em {tempo}." | `fa-clock text-warning` "Você já pediu vários links. Tente de novo em {tempo}." |
| Falha (rede/500) | ativo | `fa-circle-exclamation text-danger` "Não foi possível reenviar. Verifique a conexão e tente de novo." |

- `{tempo}`: < 60 s → "{n} segundos"; < 60 min → "{n} minutos" (arredonda para cima; 1 → "1
  minuto"); a contagem visível em minutos atualiza a cada minuto. Anúncios `polite` como no §34.2
  (início, 30 s, 10 s, liberado; no limite longo: só no início e ao liberar).
- **Editar conta**: salvar com e-mail novo mostra o alerta de sucesso "**Dados salvos.** Enviamos um
  link para o novo e-mail, **{email}**. Confirme por ele; até lá, o aviso “Confirme seu e-mail”
  aparece no painel." e o aviso volta (`emailConfirmed = false`).
- Contas antigas já vêm confirmadas (FR-005): o aviso não aparece para elas.

### 35.4 Aviso público "Confirme seu e-mail para começar a ganhar pontos" (D4)

Na página da campanha com `requireEmailVerification`, participante inscrito e
`emailVerified = false`: aviso fixo **no topo da lista de tarefas** (depois do `h2` "Tarefas"),
mesmo visual do §35.3, nos dois tons.

- Título "Confirme seu e-mail para começar a ganhar pontos"; texto "Esta campanha só conta pontos
  de quem confirmou o e-mail. Enviamos um link para **{email}** quando você se inscreveu. Ele vale
  por 24 horas."
- Button `outline` **Reenviar link** (`min-h-12`, largura total abaixo de `@sm/page`) →
  `send-confirmation`, com a contagem e os anúncios do §34.2 (mensagens "Enviamos um novo link
  para {email}." / limite / falha iguais às do cartão).
- Todas as tarefas, menos a do tipo 50, ficam em `waitingEmail` (§34.4). Se a campanha tem a tarefa
  50, o cartão dela continua normal (é outro caminho para o mesmo link).
- Ao voltar da confirmação (página §35.1 → "Voltar para a campanha"), `myParticipant` recarrega,
  o aviso some e os cartões voltam ao estado normal; a página anuncia "E-mail confirmado. As
  tarefas foram liberadas." (`polite`).
- Inscrição **sem e-mail** numa campanha que exige confirmação (o campo E-mail pode ser opcional no
  passo Login): o aviso **não** aparece e os cartões ficam com o apoio de `EMAIL_REQUIRED`. Por isso o
  construtor liga e trava "E-mail obrigatório" quando "Exigir confirmação de e-mail" está ligada
  (entry-methods.md §11.3).

### 35.5 Checklist de acessibilidade (delta)

| Requisito | Como fica |
|---|---|
| Estado anunciado (4.1.3) | carregamento em `role="status"`; resultado com foco no `h1`; avisos com `role="region"` + `aria-labelledby`; reenvio e limite em `polite` |
| Não só cor (1.4.1) | cada resultado tem título em texto; linhas de resultado com ícone + texto; borda esquerda é reforço |
| Foco (2.4.7) | anel `outline-ring` em botões e no `h1` com `tabIndex=-1`; botões com `aria-disabled` continuam focáveis |
| Alvos | botões `min-h-12` na página e no aviso público, `min-h-11` no aviso do painel |
| Contraste | `foreground` sobre `warning-subtle`/`surface` nos dois tons; ícones `text-warning`/`text-success`/`text-danger` decorativos |
| Reflow | e-mails com `break-all`; o aviso empilha abaixo de `@lg/banner`; sem rolagem horizontal de 375 a 1280 px (axe + medição) |

---

## 36. Textos (pt) da feature 010

Chaves sugeridas; o `react-developer` traduz `en` e `es` (CTAs en/es no §34.1). Os textos dos
e-mails ficam em [`email/`](./email/README.md).

### 36.1 Cartões (`entryMethod.*`)

| Chave | Texto |
|---|---|
| `entryActions.confirmEmail.cta` / `emailInvite.cta` | Confirmar e-mail / Convidar amigos |
| `entryMethod.confirmEmail.intro` / `introNoValue` | Vamos enviar um link para {{email}}. Abra o e-mail e toque no botão para ganhar os pontos. / Vamos enviar um link para o e-mail da sua inscrição. Abra o e-mail e toque no botão para ganhar os pontos. |
| `entryMethod.confirmEmail.send` / `sending` | Enviar link de confirmação / Enviando link… |
| `entryMethod.confirmEmail.resendAfterSignup` / `sentOnSignup` | Reenviar link de confirmação / Enviamos um link quando você se inscreveu. Não chegou? Peça outro. |
| `entryMethod.confirmEmail.sent` | Enviamos um link para {{email}}. Abra o e-mail e toque em “Confirmar meu e-mail”. O link vale por 24 horas. |
| `entryMethod.confirmEmail.notArrived` | Não chegou? Confira o spam e a aba Promoções. |
| `entryMethod.confirmEmail.resend` | Reenviar link |
| `entryMethod.confirmEmail.wait` / `ready` | Você poderá reenviar em {{count}} s. / Você já pode reenviar o link. |
| `entryMethod.confirmEmail.announceSent` / `announceResent` | Enviamos um link para {{email}}. Você poderá reenviar em 60 segundos. / Link reenviado para {{email}}. Você poderá reenviar em 60 segundos. |
| `entryMethod.confirmEmail.announceWait` | Você poderá reenviar em {{count}} segundos. |
| `entryMethod.confirmEmail.alreadyVerified` / `claim` | Seu e-mail já está confirmado. / Receber os pontos |
| `entryMethod.confirmEmail.done` | E-mail confirmado. |
| `entryMethod.state.waitingEmail` | Confirme seu e-mail para liberar esta tarefa. |
| `entryMethod.emailInvite.pointsBadge_one` / `_other` | +{{count}} por convite |
| `entryMethod.emailInvite.intro` | Ganhe {{points}} pontos por amigo convidado, até {{limit}} convites. |
| `entryMethod.emailInvite.count` | {{count}} de {{limit}} convites |
| `entryMethod.emailInvite.formLabel` / `legend` | Convidar amigos por e-mail: {{title}} / E-mails dos amigos |
| `entryMethod.emailInvite.fieldLabel` / `placeholder` | E-mail do amigo {{n}} / nome@exemplo.com |
| `entryMethod.emailInvite.remove` / `add` | Remover e-mail do amigo {{n}} / Adicionar outro e-mail |
| `entryMethod.emailInvite.hint_one` / `_other` | Até {{max}} neste envio: falta 1 convite que pontua. / Até {{max}} neste envio: faltam {{count}} convites que pontuam. |
| `entryMethod.emailInvite.note` | Cada amigo recebe um e-mail do Viralt com o seu nome e o link da campanha. Não dá para escrever uma mensagem, e cada e-mail só recebe um convite por campanha. |
| `entryMethod.emailInvite.submit` / `sending` | Enviar convites / Enviando convites… |
| `entryMethod.emailInvite.empty` | Digite pelo menos um e-mail. |
| `entryMethod.emailInvite.announceAdded` / `announceRemoved` | Campo do amigo {{n}} adicionado. / Campo removido. |
| `entryMethod.emailInvite.resultTitle` | Resultado do envio |
| `entryMethod.emailInvite.summary` | {{sent}} convites enviados: +{{points}} pontos. {{failed}} e-mails não foram enviados. (variações: "1 convite enviado: +2 pontos."; sem falhas, só a primeira frase) |
| `entryMethod.emailInvite.sentListTitle` | Convites enviados ({{count}}) |
| `entryMethod.emailInvite.registered` / `invitedOn` | Inscreveu-se / Convidado em {{date}} |
| `entryMethod.emailInvite.more` | E mais {{count}}. Os endereços aparecem parcialmente para proteger seus amigos. |
| `entryMethod.emailInvite.capped` / `cappedText` | Limite atingido / Você já enviou todos os convites desta tarefa e ganhou {{points}} pontos. |

### 36.2 Status por e-mail do convite (`entryMethod.emailInvite.status.<status>`)

| Status | Ícone (`aria-hidden`) | Texto na lista de resultado | Erro no campo (quando volta ao formulário ou na checagem local) |
|---|---|---|---|
| `sent` | `fa-circle-check text-success` | Convite enviado · +{{points}} pontos | — |
| `INVALID_EMAIL` | `fa-circle-xmark text-danger` | Não enviado: e-mail inválido. Confira o endereço. | E-mail inválido. Confira o endereço. |
| `SELF` | `fa-circle-xmark text-danger` | Não enviado: este é o seu e-mail. | Este é o seu e-mail. Convide outra pessoa. |
| `DUPLICATE` | `fa-circle-xmark text-danger` | Não enviado: repetido nesta lista. | Este e-mail já está na lista. |
| `ALREADY_INVITED` | `fa-circle-info text-muted-foreground` | Não enviado: já recebeu um convite para esta campanha. | — |
| `ALREADY_REGISTERED` | `fa-user-check text-success` | Não enviado: já participa desta campanha. | — |
| `LIMIT_REACHED` | `fa-flag-checkered text-muted-foreground` | Não enviado: você chegou ao limite de convites. | — |
| `SEND_FAILED` | `fa-triangle-exclamation text-warning` | Não foi possível enviar agora. Tente de novo em instantes. | Não foi possível enviar para este e-mail. Tente de novo. |

### 36.3 Erros (`entryMethod.errors.<code>` e `auth.errors.<code>`)

| Código | Texto | Onde aparece |
|---|---|---|
| `EMAIL_NOT_CONFIRMED` | Confirme seu e-mail para liberar esta tarefa. | `{id}-msg` do cartão (e o cartão vai para `waitingEmail` ou, no tipo 50, para Disponível) |
| `EMAIL_ALREADY_CONFIRMED` | Seu e-mail já está confirmado. | sem toast: o cartão/página/aviso passa ao estado confirmado; texto só como fallback |
| `INVALID_CONFIRMATION_LINK` | Link inválido. Abra o link direto do e-mail ou peça um novo. | páginas §35.1/§35.2 (título + texto da tabela) |
| `CONFIRMATION_LINK_EXPIRED` | Este link venceu. Os links de confirmação valem por 24 horas. | idem |
| `CONFIRMATION_LINK_USED` | Este link já foi usado. Se pediu outro depois, use o mais recente. | idem |
| `CONFIRMATION_RATE_LIMITED` | Você já pediu vários links. Tente de novo em {{time}}. | cartão 50, aviso público, aviso do painel, "Pedir novo link" (com `retryAfterSeconds`) |
| `USE_INVITE_FORM` | Use o formulário do cartão para convidar seus amigos. | toast `info` (não deveria acontecer: o cartão 51 não chama `complete-entry`) |
| `NO_INVITE_SENT` | Nenhum convite foi enviado. Confira os e-mails abaixo. | resumo do resultado do cartão 51 (`assertive`) |
| `EMAIL_REQUIRED` (já existe) | Esta tarefa precisa de um e-mail na sua inscrição. | cartão 50 sem e-mail |
| `network` (já existe) | Não foi possível enviar. Verifique a conexão e tente de novo. | todos |

`{{time}}`: "{{count}} segundos" / "1 minuto" / "{{count}} minutos" (`auth.time.*`).

### 36.4 Páginas e avisos (`confirmEmail.*`, `auth.confirmEmail.*`)

| Chave | Texto |
|---|---|
| `confirmEmail.loading` | Confirmando seu e-mail… |
| `confirmEmail.successTitle` | E-mail confirmado! |
| `confirmEmail.successPoints` | Você ganhou +{{earned}} pontos. Agora você tem {{total}} pontos em {{campaign}}. |
| `confirmEmail.successNoPoints` | Pronto: sua participação em {{campaign}} está confirmada. |
| `confirmEmail.expiredTitle` / `expiredText` | Este link venceu / Os links de confirmação valem por 24 horas. Peça um novo e use-o em seguida. |
| `confirmEmail.usedTitle` / `usedText` | Este link já foi usado / Se você já confirmou seu e-mail, está tudo certo. Se pediu outro link depois deste, use o mais recente. |
| `confirmEmail.invalidTitle` / `invalidText` | Link inválido / O endereço pode ter sido copiado pela metade. Abra o link direto do e-mail ou peça um novo. |
| `confirmEmail.requestNew` / `requesting` | Pedir novo link / Enviando link… |
| `confirmEmail.newSent` | Enviamos um novo link para {{email}}. Ele vale por 24 horas. |
| `confirmEmail.waitToRequest` | Aguarde {{count}} s para pedir outro link. |
| `confirmEmail.backToCampaign` | Voltar para a campanha |
| `confirmEmail.unlockedAnnounce` | E-mail confirmado. As tarefas foram liberadas. |
| `confirmEmail.publicBannerTitle` | Confirme seu e-mail para começar a ganhar pontos |
| `confirmEmail.publicBannerText` | Esta campanha só conta pontos de quem confirmou o e-mail. Enviamos um link para {{email}} quando você se inscreveu. Ele vale por 24 horas. |
| `confirmEmail.publicResend` | Reenviar link |
| `auth.confirmEmail.successLogged` / `successGuest` | Sua conta está confirmada. O aviso do painel não aparece mais. / Sua conta está confirmada. Entre para continuar. |
| `auth.confirmEmail.goToPanel` / `login` / `loginToRequest` | Ir para o painel / Entrar / Entrar para pedir um novo link |
| `auth.confirmEmail.invalidGuest` | O endereço pode ter sido copiado pela metade. Abra o link direto do e-mail ou entre na sua conta para pedir um novo. |
| `auth.confirmEmail.bannerTitle` | Confirme seu e-mail |
| `auth.confirmEmail.bannerText` | Enviamos um link para {{email}}. Confirme para garantir que você consiga recuperar o acesso à conta. |
| `auth.confirmEmail.resend` / `resending` | Reenviar e-mail de confirmação / Reenviando… |
| `auth.confirmEmail.resent` | Enviamos um novo link. Ele vale por 24 horas. |
| `auth.confirmEmail.wait` / `ready` | Você poderá reenviar em {{count}} s. / Você já pode reenviar o e-mail. |
| `auth.confirmEmail.availableIn` | Disponível em {{time}}. |
| `auth.confirmEmail.resendFailed` | Não foi possível reenviar. Verifique a conexão e tente de novo. |
| `auth.confirmEmail.emailChanged` | Dados salvos. Enviamos um link para o novo e-mail, {{email}}. Confirme por ele; até lá, o aviso “Confirme seu e-mail” aparece no painel. |

---

## 37. Cartões públicos de Instagram (feature 011, D2)

> Feature `specs/011-instagram-entry-methods` (T003). Fonte: `spec.md` US1–US3, FR-008, FR-013,
> `contracts/frontend-ui.md` §2, `contracts/api.md` e `research.md` R7, R11. Mockup:
> [`mockups/instagram-entry-cards.html`](./mockups/instagram-entry-cards.html) (tons claro e escuro
> da campanha até 375 px; claro até 560 px). Alvo: `Components/EntryMethodCard` (`InstagramCard.tsx`).
> Construtor: [`entry-methods.md` §12](./entry-methods.md#12-instagram-construtor-feature-011-d1).
> Sem token novo. **Status: aguardando o gate T008.**
>
> **Revisão (decisão de produto):** as 7 ações (2, 52–57) usam **um único fluxo**: "O que fazer",
> passo 1 com "Abrir no Instagram", passo 2 com "Já fiz" e pontos na hora, inclusive o 57. Saíram
> o formulário de comprovante, o campo do @ do participante e os estados em análise, recusado e
> aprovado dos cartões de Instagram. **Regra de texto:** nada no cartão fala em verificação,
> confiança, comprovante, moderação ou aprovação do organizador.

Vale tudo do §27 e do §31: cabeçalho com tile, título (`title`), selos Obrigatória/Diária e selo de
pontos; `aria-disabled` em vez de `disabled`; anúncio "+N pontos!…" pela região `aria-live` da
página; foco no botão de estado depois do sucesso; Preview inerte.

### 37.1 Tile e anatomia

- **Tile**: `bg-primary text-primary-foreground` com o glifo da ação e o selo `faInstagram` no canto
  (entry-methods.md §12.1). Nunca a cor da marca Instagram. Na página da campanha, `--color-primary`
  é a cor do organizador (`campaignTheme.ts`), e o `primary-foreground` calculado garante o
  contraste (tokens.md, regra do "maior contraste"). O tile acompanha a campanha.
- **Bloco "O que fazer"** (`{id}-ask`), logo abaixo do cabeçalho:
  `flex flex-col gap-1.5 rounded-md bg-surface-2 px-3 py-2.5`, sobretítulo
  `text-xs font-semibold uppercase tracking-wide text-muted-foreground` "O que fazer" e o texto da
  ação em `text-base` com o alvo em **negrito**. Ele entra no `aria-describedby` do "Já fiz".

| Tipo | Texto da ação (pt) | Extra no bloco |
|---|---|---|
| 2 | Seguir **@marca** | — |
| 52 | Visitar **@marca** | — |
| 53 | Curtir a publicação | — |
| 54 | Comentar na publicação | com palavra: linha "Use a palavra: **{palavra}**" (`font-mono`) + botão **Copiar** |
| 55 | Comentar marcando **{n} amigos** (1: "1 amigo") | — |
| 56 | Compartilhar a publicação | — |
| 57 | Publicar com **{hashtags}** (`font-mono`) + botão **Copiar** | instruções acima (`whitespace-pre-line break-words`); com menção, linha "E marcar **@marca** no post." + botão **Copiar**. Só menção, sem hashtag: "Publicar marcando **@marca**" + **Copiar** |

- **Copiar** (palavra, hashtags e menção): Button `outline` `min-h-11`, `fa-regular fa-copy` +
  "Copiar" e o nome acessível "Copiar a palavra “{palavra}”" / "Copiar as hashtags" / "Copiar a
  marcação @marca". Comportamento do §31.2: o texto vira "Copiado" com `fa-check` por 2 s e a
  região da página anuncia "Copiado.". Em caso de falha, o texto é selecionado e o anúncio é o do
  §31.2. Copiar ajuda quem está no celular a colar a palavra, as hashtags e o @ sem erro de
  digitação. A linha do texto + Copiar quebra (`flex flex-wrap items-center justify-between gap-2`).
- **Alvo (FR-013)**: o botão/link **Abrir no Instagram** é um `<a>` com o visual de botão,
  `href` = `targetUrl` normalizado, `target="_blank" rel="noopener noreferrer"`, `faInstagram` à
  esquerda e `fa-arrow-up-right-from-square` à direita (`aria-hidden`). O nome acessível segue o
  WCAG 2.5.3, começando pelo texto visível: "Abrir no Instagram: @marca (abre em nova aba)" ou
  "Abrir no Instagram: publicação (abre em nova aba)".
  - **57 com perfil a mencionar**: o link abre esse perfil (nome "Abrir no Instagram: @marca (abre
    em nova aba)").
  - **57 sem perfil a mencionar**: o link abre `https://www.instagram.com/` (nome "Abrir no
    Instagram (abre em nova aba)"), para o fluxo ser o mesmo nas 7 ações. **Decisão a confirmar no
    gate T008.**

### 37.2 Selo de pontos e selos

- "+N pontos", como no §27. O selo Diária (`fa-rotate`, `bg-info-subtle text-foreground` + ícone
  `text-info`) aparece em 52, 56 e 57 quando a tarefa é diária. Obrigatória funciona como no §3.1
  (cartão com `border-2 border-primary`).

### 37.3 Fluxo único: Abrir no Instagram, passos e Já fiz

```html
<div class="m-ask" id="{id}-ask">…</div>
<ol class="flex flex-col gap-3">
  <li><p class="flex items-center gap-2 text-sm font-semibold"><span class="(passo) grid size-6 rounded-full bg-secondary text-secondary-foreground text-xs" aria-hidden="true">1</span>{instrução do passo 1}</p>
      <a … class="(Button accent) min-h-12 w-full">faInstagram Abrir no Instagram <span class="sr-only">: @marca (abre em nova aba)</span> ↗</a></li>
  <li><p …><span …>2</span>Volte aqui e confirme.</p>
      <button type="button" aria-describedby="{id}-ask {id}-hint" class="(Button outline) min-h-12 w-full">fa-check Já fiz<span class="sr-only">: {título}, +N pontos</span></button></li>
</ol>
<p id="{id}-hint" class="text-sm text-muted-foreground">Os pontos entram assim que você tocar em “Já fiz”.</p>
```

- **Instrução do passo 1** por tipo:

| Tipo | pt |
|---|---|
| 2 | Abra o perfil e toque em “Seguir”. |
| 52 | Abra o perfil no Instagram. |
| 53 | Abra a publicação e toque no coração. |
| 54 | Abra a publicação e comente. |
| 55 | Abra a publicação e comente marcando {n} amigos. (1: "marcando 1 amigo") |
| 56 | Abra a publicação e compartilhe. |
| 57 | Publique no seu perfil com as hashtags e a marcação. (só hashtags: "Publique no seu perfil com as hashtags."; só menção: "Publique no seu perfil com a marcação.") |

- **Os dois botões ficam sempre ativos.** Não exigimos abrir antes de confirmar: quem já segue o
  perfil não precisa abrir, e no celular o link pode ir direto para o app sem que a página perceba
  o clique. O que muda é o **destaque**: antes de abrir, "Abrir no Instagram" é `accent` e "Já fiz"
  é `outline`; depois do clique em "Abrir", eles trocam. O foco não se move, porque a pessoa está
  em outra aba e volta para o mesmo lugar.
- Os números dos passos são decorativos; a `<ol>` já dá a ordem.
- **Já fiz** chama o `complete-entry` (R7) nas 7 ações. Enquanto registra: Spinner + "Registrando…",
  `aria-busy`. Sucesso: card `done` ("Concluída") ou `doneToday` (§37.5), selo de pontos com
  `motion-safe:animate-pop-in`, anúncio "+N pontos! Você tem T pontos." e foco no botão de estado.
- **Erro do servidor** (`code`): toast `error` com `entryMethod.errors.<code>` (§39.2) e o cartão
  volta ao estado anterior, como no §3.2.

### 37.4 (removido) Formulário de comprovante

O `InstagramProofForm` (campo "Seu @ no Instagram", link **ou** print, "Enviar comprovante") não
existe mais. Nenhum cartão de Instagram pede @, link ou arquivo; o 57 segue o §37.3 como os outros.

### 37.5 Estados

| Estado | Cartão | Botão | Apoio |
|---|---|---|---|
| **Disponível** | normal (obrigatória: `border-2 border-primary`) | "Abrir no Instagram" + "Já fiz" (§37.3) | "Os pontos entram assim que você tocar em “Já fiz”." |
| **Concluída** (`done`) | `done` | "Concluída" | — |
| **Concluída hoje** (`doneToday`, 52/56/57 diárias) | `done` | "Concluída hoje" | `fa-clock`: "Volte amanhã para {visitar @marca de novo / compartilhar de novo / publicar de novo}." |
| Bloqueada, aguardando obrigatória, encerrada, aguardando e-mail (§34.4), não inscrito | §3.2 | CTA bloqueado com o rótulo da ação (§39.1) | §3.2. O bloco "O que fazer" continua visível; "Abrir no Instagram" e "Já fiz" não aparecem |

- **Não inscrito**: o CTA é o rótulo da ação (§39.1, ex.: "Seguir @marca") e chama `onJoinFirst`,
  sem abrir o Instagram, como no §3.2.
- Os estados `pending` e `rejected` do §31.7 continuam existindo só para 5 e 16; nenhum cartão de
  Instagram os usa.

### 37.6 Preview e widget

- **Preview** (inerte): mostra os dois passos. O bloco "O que fazer" reflete o construtor na hora
  (perfil normalizado, palavra, quantidade de amigos, hashtags, menção e instruções). Sem alvo
  válido, o bloco mostra "@perfil" / "a publicação" e o link "Abrir" fica sem `href`.
- **Widget**: mesmo cartão. O link abre em nova aba fora do iframe.
- A tarefa sem alvo válido (dado antigo) segue o §9.3: não aparece na página pública nem no widget.
  O 57 sem menção é válido com hashtags e usa o alvo do §37.1.

### 37.7 Checklist de acessibilidade (delta)

| Requisito | Como fica |
|---|---|
| Estrutura (1.3.1) | passos em `<ol>`; "O que fazer" e o apoio no `aria-describedby` do "Já fiz" |
| Links externos (2.4.4, 3.2.5) | "Abrir no Instagram" com `target="_blank" rel="noopener noreferrer"`, ícone ↗ e `sr-only` "(abre em nova aba)"; nome começa pelo texto visível |
| Mensagens de status (4.1.3) | "+N pontos!…" e "Copiado." pela região `aria-live="polite"` da página |
| Estado não só por cor (1.4.1) | "Concluída hoje" e "Volte amanhã" sempre em texto + ícone; o destaque Abrir/Já fiz é também a ordem numerada |
| Alvos | botões `min-h-12`; Copiar `min-h-11` |
| Reflow (1.4.10) | @, URLs e hashtags com `break-all`/`break-words`; as linhas com Copiar quebram (`flex-wrap`); sem rolagem de 375 a 1280 px (conferido no mockup a 375 e 1280) |
| Contraste | só pares do tema: `primary-foreground`/`primary` no tile; `foreground` sobre `surface-2` e `success-subtle`; `secondary-foreground`/`secondary` nos números dos passos; quadros A e B provam os dois tons |

---

## 38. (removido) Comprovantes de Instagram na moderação (feature 011, D2)

Com o fluxo único do §37.3, tarefas de Instagram não geram envios. A aba **Envios** de
Participantes continua exatamente como no §32 (só 5 e 16): título, estado vazio e modal "Recusar
envio" voltam aos textos do §32/§33.3. Saíram o item de Instagram na lista (@ do participante com
"Ver perfil", "Abrir comprovante", miniatura do print) e o bloco "O que foi pedido".

---

## 39. Textos (pt) da feature 011

Chaves sugeridas; `react-developer` traduz en e es (termos-chave e CTAs en/es abaixo). Construtor:
entry-methods.md §12.10.

### 39.1 Cartão público (`entryActions.<key>.*`, `instagram.*`)

| Chave | pt | en | es |
|---|---|---|---|
| `entryActions.instagramFollow.cta` | Seguir {{handle}} | Follow {{handle}} | Seguir a {{handle}} |
| `entryActions.instagramVisitProfile.cta` | Visitar {{handle}} | Visit {{handle}} | Visitar {{handle}} |
| `entryActions.instagramLike.cta` | Curtir a publicação | Like the post | Dar me gusta a la publicación |
| `entryActions.instagramComment.cta` | Comentar na publicação | Comment on the post | Comentar en la publicación |
| `entryActions.instagramTagFriends.cta_one` / `_other` | Comentar marcando 1 amigo / Comentar marcando {{count}} amigos | Comment tagging 1 friend / … {{count}} friends | Comentar etiquetando a 1 amigo / … a {{count}} amigos |
| `entryActions.instagramShare.cta` | Compartilhar a publicação | Share the post | Compartir la publicación |
| `entryActions.instagramPublishPost.cta` / `ctaMention` | Publicar com {{hashtags}} / Publicar marcando {{handle}} | Post with {{hashtags}} / Post tagging {{handle}} | Publicar con {{hashtags}} / Publicar etiquetando a {{handle}} |
| `instagram.ask` | O que fazer | What to do | Qué hacer |
| `instagram.keyword` | Use a palavra: {{keyword}} | Use the word: {{keyword}} | Usa la palabra: {{keyword}} |
| `instagram.mention` | E marcar {{handle}} no post. | And tag {{handle}} in the post. | Y etiquetar a {{handle}} en el post. |
| `instagram.copy` / `copied` / `copyKeyword` / `copyHashtags` / `copyMention` | Copiar / Copiado / Copiar a palavra “{{keyword}}” / Copiar as hashtags / Copiar a marcação {{handle}} | Copy / Copied / Copy the word “{{keyword}}” / Copy the hashtags / Copy the tag {{handle}} | Copiar / Copiado / Copiar la palabra “{{keyword}}” / Copiar los hashtags / Copiar la etiqueta {{handle}} |
| `instagram.open` / `openTargetProfile` / `openTargetPost` / `openTargetApp` | Abrir no Instagram / {{handle}} (abre em nova aba) / publicação (abre em nova aba) / (abre em nova aba) | Open in Instagram / {{handle}} (opens in a new tab) / post (opens in a new tab) / (opens in a new tab) | Abrir en Instagram / {{handle}} (se abre en una pestaña nueva) / publicación (se abre en una pestaña nueva) / (se abre en una pestaña nueva) |
| `instagram.step1.<key>` | §37.3 (tabela) | | |
| `instagram.step1.instagramPublishPost` / `…HashtagsOnly` / `…MentionOnly` | Publique no seu perfil com as hashtags e a marcação. / Publique no seu perfil com as hashtags. / Publique no seu perfil com a marcação. | Post on your profile with the hashtags and the tag. / Post on your profile with the hashtags. / Post on your profile with the tag. | Publica en tu perfil con los hashtags y la etiqueta. / Publica en tu perfil con los hashtags. / Publica en tu perfil con la etiqueta. |
| `instagram.step2` / `done` / `hint` | Volte aqui e confirme. / Já fiz / Os pontos entram assim que você tocar em “Já fiz”. | Come back and confirm. / I did it / You get the points as soon as you tap “I did it”. | Vuelve y confirma. / Ya lo hice / Los puntos se suman cuando tocas “Ya lo hice”. |
| `instagram.registering` | Registrando… | Saving… | Registrando… |
| `instagram.daily.comeBack.visit` / `share` / `publish` | Volte amanhã para visitar {{handle}} de novo. / Volte amanhã para compartilhar de novo. / Volte amanhã para publicar de novo. | Come back tomorrow to visit {{handle}} again. / Come back tomorrow to share again. / Come back tomorrow to post again. | Vuelve mañana para visitar {{handle}} de nuevo. / Vuelve mañana para compartir de nuevo. / Vuelve mañana para publicar de nuevo. |

Os textos "Concluída" e "Concluída hoje" usam as chaves que já existem (entry-methods.md §3.2).

**Chaves a remover** (não devem existir em nenhum idioma): `instagram.trust.*` (passam a
`instagram.step1.*`, `step2`, `done`, `hint` e `registering`, sem o segmento `trust`),
`instagram.proof.*` (formulário, @, link, print, enviado, em análise, aprovado, `nowRequired`) e
`entryActions.instagramShare.ctaStory`.

### 39.2 Erros (`entryMethod.errors.<code>`)

| `code` | pt |
|---|---|
| `already_completed_today` | Você já fez esta tarefa hoje. Volte amanhã. |
| demais (`MANDATORY_FIRST`, encerrada, e-mail não confirmado…) | (existentes, §30.2, §33.2 e §36.3) |

Saem da feature 011: `HANDLE_REQUIRED`, `INVALID_INSTAGRAM_HANDLE`, `INSTAGRAM_HANDLE_TAKEN`,
`INSTAGRAM_HANDLE_LOCKED`, `PROOF_REQUIRED` e `INVALID_PROOF_URL`, com as traduções en/es.

### 39.3 (removido) Moderação (`participantList.*`)

As chaves `submissions.ig*` e `submissions.igReq.*` saem. `submissions.emptyAll` volta ao texto
do §33.3.

---

## 40. Página da campanha compacta

Spec completa e medições em [`campaign-page-layout.md`](./campaign-page-layout.md); mockup
[`mockups/campaign-page-layout.html`](./mockups/campaign-page-layout.html). Sem token novo.
**Status: implementado em 09/12/2026** (diferenças em relação à proposta e medição real no §16 da
spec). Resumo dos componentes:

| Componente | Mudança | Spec |
|---|---|---|
| `CampaignPageView` | Faixas `compact` (< 56rem) e `split` (`@4xl/page:` 2 colunas, `@5xl/page:` lateral de 24rem); hero com contador; DOM único (hero → inscrição/progresso → tarefas → lateral); seções `gap-3` abaixo de 384 px de contêiner, `gap-4` a partir de `@sm/page:`. Partes em `CampaignHero`, `ProgressCard`, `TaskList`, `ClosedNotice`, `StickyBar`, `WinnerList` e `pageFocus.ts` | §3–§4 |
| `PublicCampaignPage` | `max-w-xl` → `max-w-6xl` no header, `main` e rodapé | §3 |
| `CountdownTimer` | Variantes `blocks` (padrão), **`inline`** (uma linha, cabeçalho do widget; era a antiga `compact`) e **`compact`** (cartão sólido do hero, `p-2.5 @sm/page:p-3`, blocos com número e unidade na mesma linha, "19 DIAS") | §6.2 |
| `EntryMethodCard density="compact"` | Linha ≥ 64 px: tile `size-10`, título + selos `span` de 20 px (os pontos entram na linha de selos); inscrito vê o motivo curto do bloqueio ("Após as obrigatórias", "Falta(m) N ponto(s)"), com a frase inteira no painel; visitante vê só pontos e selos, sem ação e sem painel. Ação de link na própria linha como **`button`** (`window.open` + crédito) com só a primeira palavra do CTA e o resto em `sr-only`; disclosure (`aria-expanded`) com o corpo atual; acordeão de uma aberta por vez. Formulários do painel continuam empilhados (o lado a lado em `@md/task:` ficou para depois) | §6.4 |
| `PrizeListItem` (novo) | Miniatura `size-14`, posição, nome `line-clamp-2`, quantidade; 1º prêmio com `brand-edge` | §6.5 |
| `LeaderboardTable variant="compact"` | Lista `<ol>` de linhas `min-h-11`, 3/5 + "Ver os 10 primeiros" | §6.6 |
| `WinnerList` (novo) | Campanha encerrada com ganhadores, no lugar do ranking: troféu, nome, título do prêmio, 3/5 + "Ver todos os N ganhadores", "(você)"; só campos públicos | §6.6a |
| `CampaignJoinForm` | Campos em 2 colunas a partir de `@lg/join:` | §6.3 |
| Barra fixa do celular | `sticky bottom-0` (nunca `fixed`), `@4xl/page:hidden`, só depois que o cartão de inscrição/progresso sai da tela. "Participar agora" (e o link "inscreva-se para liberar" das tarefas) foca direto o primeiro campo do formulário | §6.8 |

Substitui, na página pública e no preview, as linhas Hero, CountdownTimer, Estado de sucesso,
`EntryMethodCard` e `PrizeCard` do §21 (o widget continua com o §21). No preview, as tarefas são
linhas de visitante, o que supera o "corpo como se inscrito" do §27.8 e do §31.8.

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
