# Contrato: frontend (`react-developer`)

## Tema

- `frontend/src/styles/theme.css` vira uma cópia literal de `docs/design/theme.css`.
- As fontes são trocadas em `src/index.tsx`, se o D1 mudar a tipografia (`@fontsource-variable/*`),
  e o pacote antigo é removido do `package.json`.
- `<meta name="theme-color">` passa à cor de fundo. Os favicons e o `manifest.json` passam a ser os
  do D3.
- O `Toaster` usa `theme="dark"`.
- Fica proibido usar cor hex no `.tsx`, exceto em `campaignTheme.ts`, no `ColorInput` e nos testes
  (SC-002, conferido por grep).

## `Components/BrandLogo`

```ts
interface BrandLogoProps {
  variant?: 'full' | 'mark';      // default 'full'
  tone?: 'dark-bg' | 'light-bg';  // default 'dark-bg'
  className?: string;             // controla a altura
}
```

- Renderiza `<img>` com `srcSet` 1x/2x, `alt={VITE_PROJECT_NAME || 'Viralt'}`, `width` e `height`
  explícitos (sem layout shift) e `decoding="async"`.
- Os usos são:
  - `Header` (público e painel);
  - sidebar do painel;
  - `Footer`;
  - login, cadastro, recuperação e redefinição de senha;
  - Home (hero);
  - "feito com" da página pública e do widget (`tone` conforme o fundo da campanha).

## `campaignTheme`

```ts
campaignThemeStyle(primary?: string | null, bg?: string | null): CSSProperties | undefined
isBrandDefaultBg(bg?: string | null): boolean   // null, '' e '#ffffff' (qualquer caixa) → true
```

- A cor principal é aplicada quando `max(contrast(primary, branco), contrast(primary, tinta)) ≥
  4,5`. O `--color-primary-foreground` vem desse cálculo.
- O fundo do organizador é aplicado quando `!isBrandDefaultBg(bg)`. Nesse caso o conjunto neutro é
  claro ou escuro, pelo tom de maior contraste; abaixo de 4,5:1 o fundo é ignorado (data-model §3). O contêiner recebe `data-tone`.
- O conjunto é usado igual em `PublicCampaignPage`, `WidgetPage` e `CampaignPreview`, para o preview
  bater com a página real.
- O construtor passa a ter `themeBgColor` padrão `''`, com a opção "Padrão da marca" no
  `AppearanceStep`, e sem campo vazio inválido.

## Construtor (`Pages/CampaignBuilderPage`)

- A raiz do construtor recebe `@container/builder`. As faixas `wide`, `medium` e `narrow` são
  aplicadas por container query, não por `xl:`/`2xl:`.
- O `useMediaQuery` que decide entre preview lateral e botão passa a observar a largura do contêiner
  (`ResizeObserver`), não a viewport.
- **Stepper horizontal** (`medium` e `narrow`):
  - continua com `role="tablist"` / `aria-orientation="horizontal"` das Tabs;
  - rolagem horizontal **interna** (a página não rola);
  - o passo ativo fica sempre visível (`scrollIntoView` ao trocar);
  - alvo ≥ 44 px, rótulo de 1 linha, número/check e selo "Opcional" compacto.
- Grids internos por container query no formulário:
  - tipo de campanha;
  - Início e Término;
  - prêmios;
  - cores;
  - campos de login;
  - campos das tarefas.
- Testes Vitest:
  - `isBrandDefaultBg`;
  - `campaignThemeStyle` (foreground escolhido e conjunto neutro);
  - `BrandLogo` (alt e srcSet);
  - o stepper mantém aria e foco.
