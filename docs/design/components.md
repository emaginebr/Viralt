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
