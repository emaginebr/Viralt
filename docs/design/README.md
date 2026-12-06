# Viralt Design System: "Viralt — noite em ascensão" (tema escuro)

Pacote de design da feature `specs/006-logo-brand-redesign` (tarefas T003–T010, contrato
`contracts/design-handoff.md` D1–D7). É o ponto único de consumo para o `react-developer`.
**Status: aguardando aprovação (T011).**

A identidade nasce da logomarca [`docs/viralt-logo.png`](../viralt-logo.png): fundo noite violeta,
magenta para ação, violeta como contraponto, âmbar para pontos e conquistas, e o gradiente da logo
como assinatura em bordas e destaques. Site inteiro em tema escuro, sem alternância (FR-011).

| # | Artefato | Propósito | Origem |
|---|---|---|---|
| D1 | [`tokens.md`](./tokens.md) | Direção visual, paleta amostrada da logo, papéis, gradientes, tipografia (Fredoka + Figtree), raios, sombras, foco, **tabela de contraste (135 pares, 0 falhas)**, conjuntos neutros claro/escuro da campanha e regra da cor do organizador | `ui-ux-pro-max`, `design-system` |
| D2 | [`theme.css`](./theme.css) | `@theme` do Tailwind 4 com os mesmos nomes de token + `surface-2`, `link`, `on-gradient`, `brand-*`, faixas do construtor, `color-scheme: dark`, utilitários `brand-edge`, `text-gradient-brand`, `bg-brand-gradient(-warm)`, `perforation`, `focus-ring` e os conjuntos `[data-tone]`. Copiar literalmente para `frontend/src/styles/theme.css` | `design-system` |
| D3 | [`brand/`](./brand/README.md) | Variantes da logo (fundo escuro, fundo claro, símbolo), favicon, apple-touch-icon, ícones do manifest, regras de uso e o script reproduzível [`generate-brand-assets.cjs`](./brand/generate-brand-assets.cjs) | `brand`, puppeteer + canvas |
| D4 | [`components.md`](./components.md) | Componentes base revistos para o escuro, `BrandLogo`, stepper do construtor, padrões públicos e o **apêndice A** (migração de classes por arquivo) | `ui-styling` |
| D5 | [`builder-layout.md`](./builder-layout.md) | Faixas `narrow`/`medium`/`wide` por container query, largura mínima do formulário (560 px), medição por viewport e grids internos dos 7 passos | `ui-ux-pro-max` |
| D6 | [`mockups/`](./mockups/) | Telas no tema escuro (abaixo) | `frontend-design` |
| — | [`entry-methods.md`](./entry-methods.md) | Feature 005 (métodos de pontuar, preview, página pública). Comportamento vigente; cores e layout do construtor substituídos por D4/D5 (nota no topo) | 005 |

## Mockups (D6)

Abrem direto no navegador (Tailwind 4 browser, Google Fonts e FontAwesome via CDN). O `@theme` de
cada um é cópia literal de `theme.css`, mantida por
[`mockups/sync-theme.cjs`](./mockups/sync-theme.cjs) (`node docs/design/mockups/sync-theme.cjs`
depois de qualquer mudança no tema). As imagens da marca vêm de `../brand/`.

| Mockup | Conteúdo |
|---|---|
| [`home.html`](./mockups/home.html) | Landing: header com logo, hero com palavra em gradiente e mini-campanha, Como funciona, Recursos, Preços (plano recomendado com `brand-edge`), CTA em `gradient-brand-warm` e footer |
| [`auth.html`](./mockups/auth.html) | Login com logo, alerta de erro, campos recuados e foco visível |
| [`admin-list.html`](./mockups/admin-list.html) | Painel: sidebar `surface` com item ativo âmbar, top bar, alerta, filtros, tabela com badges de status, menu "mais ações" aberto e paginação |
| [`builder.html`](./mockups/builder.html) | Construtor em três quadros: **1366 px `medium`** (stepper horizontal + formulário 721 px + preview 301 px), **1600 px `wide`** (passos verticais + formulário 625 px + preview 399 px, passo Aparência) e **375 px `narrow`** (stepper + formulário + "Ver preview") |
| [`public-campaign.html`](./mockups/public-campaign.html) | Página pública a 1280 e 375 px, no padrão da marca e com **fundo claro do organizador** (`data-tone="light"`, cor `#0A7B83`), inscrição e estado inscrito, "feito com" com a logo clara |
| [`widget.html`](./mockups/widget.html) | Widget dentro de um blog claro de terceiros e a 375 px no estado de sucesso |

Verificação feita com puppeteer + axe-core (WCAG 2.1 A/AA) a 375 e 1280/1366 px: **0 violações e 0
rolagem horizontal** em todos os mockups; no construtor, nenhum elemento fora do quadro e todos os
rótulos de passo em 1 linha.

## Substituído: "Bilhete Premiado" (feature 003)

A direção anterior (framboesa `#C2185B`, uva `#2B2250`, amarelo bilhete `#FFC738`, fundo papel,
Bricolage Grotesque, recorte de bilhete `ticket`) foi **substituída** por esta. Os arquivos ficam
como histórico em [`archive/bilhete-premiado/`](./archive/bilhete-premiado/) (tokens, theme.css,
components, entry-methods e os 6 mockups, incluindo `admin-form.html` e `entry-methods.html`, que
deram lugar a `builder.html`).

## Para o `react-developer`

1. Copiar `theme.css` → `frontend/src/styles/theme.css`; trocar a fonte (`@fontsource-variable/fredoka`
   no lugar de `bricolage-grotesque`).
2. Copiar `brand/*.png` para `frontend/public/assets/brand/` e os ícones para
   `public/assets/img/` e `public/` (brand/README.md §1); `theme-color` `#120B1F`; manifest.
3. Criar `BrandLogo` (components.md §20) e aplicar o apêndice A de `components.md`.
4. Construtor: builder-layout.md (container queries, `useContainerBand`, stepper).
5. `campaignTheme`: tokens.md §8 (normalização do fundo, `data-tone`, cor principal só como
   preenchimento).

## Feature 007: upload de imagens e fundo da campanha

Entregas do `ux-designer` para `specs/007-image-upload` (contrato `contracts/design-handoff.md`).
O padrão do site é **claro**; o chrome do painel é escuro via `data-tone="dark"`.

| # | Artefato | Propósito |
|---|---|---|
| D1 | [`components.md` §23](./components.md#23-imageupload-feature-007-d1) | `ImageUpload`: estados (vazio, arrastando, enviando com progresso e cancelar, com imagem, erro mantendo o valor anterior, desabilitado), proporções por `aspect`, teclado, foco e `aria-live`. Sem campo de URL |
| D2 | [`components.md` §24](./components.md#24-fundo-da-campanha-imagem-modo-e-camada-feature-007-d2) + [`tokens.md` §8.4](./tokens.md#84-imagem-de-fundo-da-campanha-feature-007) | Camadas do fundo, modos Cobrir/Mosaico/Fixa (queda no toque), camadas Nenhuma/Leve/Média/Forte por tom, superfícies sólidas obrigatórias e tabela de contraste AA de pior caso |
| D2 | [`theme.css`](./theme.css) | **Tokens novos** `--overlay-none/light/medium/strong` (claro .35/.55/.75, escuro .45/.65/.80) e **utilitários novos** `campaign-bg-fixed` e `bg-transparency-grid`. Copiar de novo para `frontend/src/styles/theme.css` |
| D3 | [`components.md` §25](./components.md#25-passo-aparência-feature-007-d3) + [`mockups/builder.html`](./mockups/builder.html) quadros D (1366 px), E (375 px) e F (estados do `ImageUpload`) | Passo Aparência com logo, capa e fundo; Modo e Camada só com fundo definido; "Próximo" bloqueado durante envio |
| D4 | [`mockups/public-campaign.html`](./mockups/public-campaign.html) quadros E–H | Página pública com fundo: Cobrir + Forte e Mosaico + Nenhuma, tons claro e escuro, 1280 e 375 px |
| D5 | [`components.md` §26](./components.md#26-textos-pt-da-feature-007-d5) | Textos pt (rótulos, dicas, estados, erros, modos, camadas, anúncios) com chaves i18n sugeridas |

Nota: `builder.html` e `public-campaign.html` foram sincronizados com o `theme.css` atual (claro).
Os outros mockups (`home`, `auth`, `admin-list`, `widget`) ainda têm a cópia antiga (escura) do
tema; rodar `node docs/design/mockups/sync-theme.cjs` os atualiza, mas o chrome deles precisa
receber `data-tone="dark"` antes (fora do escopo da 007).

## Feature 008: ações de link e ações com resposta

Entregas do `ux-designer` para `specs/008-simple-entry-methods` (T003–T005, contrato
`contracts/frontend-ui.md` §Design D1–D4). Sem token novo: usa o `theme.css` atual e as
`--color-platform-*` do seletor. **Status: aguardando o gate T007.**

| # | Artefato | Propósito |
|---|---|---|
| D1 | [`entry-methods.md` §9](./entry-methods.md#9-ações-de-link-feature-008-d1) | CTA (pt, en, es), ícone e par de cor das 40 ações liberadas (+ Visitar página); regras do CTA; cartão de link com tile na cor da plataforma (botão continua `accent`); campo Link do construtor com placeholder por plataforma |
| D2 | [`components.md` §27](./components.md#27-cartão-público-das-ações-com-resposta-feature-008-d2) | Cartão público de pergunta, código secreto e carteira (vazio, enviando, `WRONG_CODE`, `TOO_MANY_ATTEMPTS`, `INVALID_ANSWER`, `INVALID_WALLET`, sucesso, `aria-live`), ação personalizada ("Fiz") e agenda (menu .ics / Google Agenda) |
| D3 | [`components.md` §28](./components.md#28-construtor-campos-das-ações-com-resposta-feature-008-d3) | Campos do passo "Como pontuar" para os tipos 6, 7, 8, 22 e 49, código com Mostrar/Ocultar, resumos recolhidos ("Código definido") |
| D4 | [`components.md` §29](./components.md#29-modal-respostas-da-lista-de-participantes-feature-008-d4) | Coluna e modal "Respostas" (agrupado por tarefa, "Sem resposta", texto puro) |
| — | [`components.md` §30](./components.md#30-textos-pt-da-feature-008) | Textos pt com chaves i18n sugeridas |
| — | [`mockups/entry-answer-cards.html`](./mockups/entry-answer-cards.html) | Cartões públicos (tons claro e escuro, 375 e 560 px) e campos do construtor (claro e escuro) |
| — | [`mockups/participant-answers-modal.html`](./mockups/participant-answers-modal.html) | Tabela com a coluna Respostas e o modal (claro, escuro e tela cheia a 375 px) |
