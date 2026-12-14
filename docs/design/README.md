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

## Feature 009: métodos de pontuar do nível 3

Entregas do `ux-designer` para `specs/009-level3-entry-methods` (T003–T005, contrato
`contracts/frontend-ui.md` §Design D1–D4). Sem token novo: usa o `theme.css` atual. **Status:
aguardando o gate T010.**

| # | Artefato | Propósito |
|---|---|---|
| D1 | [`components.md` §31](./components.md#31-cartões-públicos-do-nível-3-feature-009-d1) | Cartões públicos: Indicar amigos (link, Copiar, Compartilhar, contador "N de M", limite atingido, bloqueada), Enviar arquivo e Compra manual (campo de arquivo nativo, tipos e 10 MB, número do pedido, Em análise, Recusado com motivo e reenvio, Concluída), Pesquisa (`fieldset`/`legend`, erros por pergunta, resumo `aria-live`), Newsletter (consentimento, sem e-mail), Bônus de fidelidade (resgate e recusa); estados novos de `entryMethodState.ts` |
| D2 | [`entry-methods.md` §10](./entry-methods.md#10-nível-3-construtor-feature-009-d2) | Campos do construtor das 6 ações, Diária desabilitada (3, 4, 47), editor de pesquisa (adicionar, Subir/Descer, remover perguntas e opções, tipo, obrigatória), validação, anúncios, seletor com "Já adicionada", resumos recolhidos e textos |
| D3 | [`components.md` §32](./components.md#32-envios-e-moderação-na-tela-de-participantes-feature-009-d3) | Aba Envios da tela de participantes: contador de pendentes em texto, filtro por status, lista em cartões, visualizador de imagem inline e PDF em nova aba, Aprovar, Recusar com motivo, Exportar newsletter (CSV), estados vazios; Pesquisa no modal "Respostas" |
| D4 | [`components.md` §33](./components.md#33-textos-pt-da-feature-009-d4) | Textos pt de cartões, estados, moderação, exportação e dos erros `FILE_REQUIRED`, `INVALID_FILE_TYPE`, `FILE_TOO_LARGE`, `SUBMISSION_PENDING`, `REFERRAL_AUTOMATIC`, `INVALID_SURVEY`, `CONSENT_REQUIRED`, `EMAIL_REQUIRED`, `LOYALTY_NOT_ELIGIBLE` (CTAs en/es no §31.1) |
| — | [`mockups/entry-level3-cards.html`](./mockups/entry-level3-cards.html) | Cartões públicos nos tons claro e escuro, até 375 e até 560 px (Copiar, campo de arquivo e validação da pesquisa interativos) |
| — | [`mockups/survey-editor.html`](./mockups/survey-editor.html) | Editor de pesquisa, campos das outras 5 ações (claro e escuro), resumos recolhidos e item "Já adicionada" do seletor (Subir/Descer/Remover interativos) |
| — | [`mockups/participant-submissions.html`](./mockups/participant-submissions.html) | Aba Envios com visualizador, estados vazios e de falha, modal "Recusar envio" (claro e escuro) e modal "Respostas" com a Pesquisa |

Os três mockups usam quadros fluidos (encolhem com a tela) e foram verificados com puppeteer +
axe-core (`wcag2a`, `wcag2aa`, `wcag21a`, `wcag21aa`) a 375 e 1280 px: **0 violações e 0
rolagem horizontal** em todos.

## Feature 010: e-mails transacionais e métodos de pontuar por e-mail

Entregas do `ux-designer` para `specs/010-transactional-emails` (T003–T005, contrato
`contracts/frontend-ui.md` §Design D1–D4). Sem token novo. **Status: aguardando o gate T011.**

| # | Artefato | Propósito |
|---|---|---|
| D1 | [`email/`](./email/README.md) | Layout de e-mail (`_layout.html`/`_layout.txt` por idioma: tabelas, CSS inline, 600 px, claro, logo, botão "bulletproof" + link em texto, rodapé com o motivo do envio) e os 8 modelos finais (`account-welcome`, `account-confirm-email`, `password-reset`, `password-changed` em pt; `participant-confirm-email`, `participant-welcome`, `friend-invite`, `winner-notification` em pt, en e es). O `README.md` traz campos, contrato do motor (blocos `{{#}}`/`{{^}}`, extração de `<title>`/preheader/motivo), regras e dados de exemplo. **Copiar `pt/`, `en/` e `es/` para `backend/Viralt.Infra/EmailTemplates/`** |
| D2 | [`components.md` §34](./components.md#34-cartões-públicos-confirmar-e-mail-e-convidar-amigos-por-e-mail-feature-010-d2) + [`entry-methods.md` §11](./entry-methods.md#11-métodos-de-pontuar-por-e-mail-construtor-feature-010-d2) | Cartões Confirmar e-mail (disponível, enviado com reenvio após 60 s, já confirmado, sem e-mail, concluída) e Convidar amigos por e-mail (até 5 campos, resultado por e-mail, lista mascarada, limite, aguardando e-mail); estado `waitingEmail`; campos do construtor (tipo 51 "Convites que pontuam" 1–20, explicação do tipo 50), Diária/Obrigatória travadas e "E-mail obrigatório" travado quando a campanha exige confirmação |
| D3 + D4 | [`components.md` §35](./components.md#35-confirmação-de-e-mail-páginas-e-avisos-feature-010-d3-e-d4) | Páginas `/c/:slug/confirm-email` e `/account/confirm-email` (carregando, sucesso com e sem pontos, vencido, usado, inválido, pedir novo link), aviso do painel "Confirme seu e-mail" (reenviar, limite com tempo, falha) e aviso público com os cartões aguardando |
| — | [`components.md` §36](./components.md#36-textos-pt-da-feature-010) | Textos pt com chaves i18n sugeridas, status por e-mail do convite e erros `EMAIL_NOT_CONFIRMED`, `EMAIL_ALREADY_CONFIRMED`, `INVALID_CONFIRMATION_LINK`, `CONFIRMATION_LINK_EXPIRED`, `CONFIRMATION_LINK_USED`, `CONFIRMATION_RATE_LIMITED`, `USE_INVITE_FORM`, `NO_INVITE_SENT` |
| — | [`mockups/entry-email-cards.html`](./mockups/entry-email-cards.html) | Cartões 50 e 51 nos tons claro e escuro, até 375 e 560 px (contagem do reenvio, adicionar/remover e validação interativos) |
| — | [`mockups/email-confirmation-pages.html`](./mockups/email-confirmation-pages.html) | Páginas de confirmação (campanha clara e escura, conta), aviso do painel em 5 estados e aviso público com cartões aguardando |

Verificação com puppeteer + axe-core (`wcag2a`, `wcag2aa`, `wcag21a`, `wcag21aa`) a 375 e 1280 px
nos 2 mockups e nos 8 e-mails pt renderizados com os dados de exemplo: **0 violações e 0 rolagem
horizontal**. Os 2 mockups novos já nascem com a cópia atual do `theme.css` (claro).

## Feature 011: métodos de pontuar do Instagram

Entregas do `ux-designer` para `specs/011-instagram-entry-methods` (T002–T003, contrato
`contracts/frontend-ui.md` §1–§3). Sem token novo. **Status: aguardando o gate T008.**

| # | Artefato | Propósito |
|---|---|---|
| D1 | [`entry-methods.md` §12](./entry-methods.md#12-instagram-construtor-feature-011-d1) | Construtor das 7 ações: tile `primary` + selo `faInstagram` (sem cor de marca), campos por ação, "Diária" oculta com a linha "Uma vez por participante" (2, 53–55), validação e normalização do perfil e da publicação, contagem de "concluídos" por tarefa (zeros ocultos), categoria Instagram no seletor e textos. Sem seletor de modo |
| D2 | [`components.md` §37–§39](./components.md#37-cartões-públicos-de-instagram-feature-011-d2) | Cartões públicos com fluxo único nas 7 ações ("O que fazer", passo 1 com "Abrir no Instagram", passo 2 com "Já fiz", pontos na hora; Copiar para palavra, hashtags e menção; concluída e "Volte amanhã") e textos pt com en/es. Sem formulário de comprovante e sem item de Instagram na moderação (§38 removido) |
| — | [`mockups/instagram-entry-builder.html`](./mockups/instagram-entry-builder.html) | Tarefas abertas nos tons claro e escuro, lista recolhida com contagens e seletor (validação no `blur` interativa) |
| — | [`mockups/instagram-entry-cards.html`](./mockups/instagram-entry-cards.html) | Cartões nos tons claro e escuro da campanha até 375 e 560 px (Abrir no Instagram, Já fiz e Copiar interativos) |

**Revisão (decisão de produto):** a escolha "Como conferir" (Confiança ou Comprovante) saiu das 7
ações. Nada na interface fala em verificação, confiança, comprovante ou moderação para tarefas de
Instagram.

Versão anterior verificada com Chrome headless: **0 rolagem horizontal** a 375 e 1280 px nos 2
mockups. A revisão só retirou conteúdo (seletor de modo, formulário de comprovante e moderação) e foi
conferida em captura a 1280 px; a nova medição a 375 px e o axe-core ficam para o gate T008.

## Página da campanha compacta (desktop e celular)

Pedido: menos rolagem vertical na página `/c/:slug`, com aparência própria para desktop e celular.
Sem token novo. **Status: aprovado e implementado em 09/12/2026** (decisões D1–D7 aprovadas com a
proposta, §13 da spec; diferenças da implementação e medição real no §16).

| Artefato | Propósito | Origem |
|---|---|---|
| [`campaign-page-layout.md`](./campaign-page-layout.md) | **Aprovado e implementado em 09/12/2026** (decisões D1–D7 no §13). Medição de antes (até 6,4 telas no celular e 5,6 no desktop), faixas `compact`/`split` pela largura do `@container/page`, grid de DOM único, hero com contador, cartão de tarefa compacto com acordeão, prêmios e ranking em lista, barra fixa do celular, estados (visitante, inscrito, tudo feito, encerrada), conteúdo longo, preview do construtor, metas e critério de aceite, arquivos afetados, textos pt e **§16: diferenças da implementação e medição na aplicação real** | `ui-ux-pro-max` |
| [`components.md` §40](./components.md#40-página-da-campanha-compacta) | Resumo das mudanças por componente, como implementadas (`CampaignPageView`, `EntryMethodCard density="compact"`, `PrizeListItem`, `WinnerList`, `CountdownTimer` `compact`/`inline`, `LeaderboardTable` compacto, `CampaignJoinForm`); §27.8 e §31.8 marcados como superados no preview | `ui-styling` |
| [`mockups/campaign-page-layout.html`](./mockups/campaign-page-layout.html) | Página inteira e fluida (1440 px = 2 colunas, 375 px = celular). Parâmetros `?state=visitor\|registered\|done\|closed`, `tone=light\|dark`, `bg=cover\|tile`, `data=rich\|demo`, `open={id}`; "Ver mais", acordeão, "Ver todos" e barra fixa interativos | `frontend-design` |

Redução medida (mockup × página atual, `scrollHeight`, campanha com 9 tarefas e 5 prêmios):
**375 × 812: 5215 → 2199 px (−58 %)**; **1440 × 900: 5031 → 1425 px (−72 %)**. Verificação com
puppeteer + axe-core (`wcag2a`, `wcag2aa`, `wcag21a`, `wcag21aa`) a 375 e 1440 px em 10 cenários
(4 estados, tons claro e escuro, imagem de fundo Cobrir e Mosaico, dados `demo`), mais a barra fixa
visível: **0 violações e 0 rolagem horizontal** (também a 320, 768, 1024, 1280 e 1920 px). O tema do
mockup foi copiado do `theme.css` atual; o `sync-theme.cjs` o mantém como os outros.

**Medido na aplicação real (09/12/2026)**, `scrollHeight` antes → depois:

| Campanha | 375 × 812 visitante | 375 × 812 inscrito | 1440 × 900 visitante | 1440 × 900 inscrito |
|---|---|---|---|---|
| `layout12` | 5215 → **2149** (−59 %) | 5051 → **2352** (−53 %) | 5031 → **1333** (−74 %) | 4895 → **1468** (−70 %) |
| `demo` | 3325 → **1715** (−48 %) | 3446 → **1788** (−48 %) | 3293 → **1094** (−67 %) | 3414 → **1107** (−68 %) |

A 375 × 812 a base do botão "Participar agora" fica a 800 px (visível sem rolar); axe-core **0
violações** em todos os cenários; **0 rolagem horizontal** de 320 a 1920 px. Diferenças em relação
à proposta: `CountdownTimer` `compact` (hero) e `inline` (widget, antiga `compact`); linhas de tarefa
com motivo curto do bloqueio e ação `button` com só a primeira palavra do CTA; "Participar agora" e
"inscreva-se para liberar" focam o primeiro campo; lista "Ganhadores" na campanha encerrada; preview
com linhas de visitante; formulários dos painéis sem o lado a lado em `@md/task:` (melhoria futura).

## Feature 013: tokens de acesso e "Como usar" (MCP)

Entrega do `ux-designer` para `specs/013-mcp-server` (T001, contrato `contracts/frontend-ui.md`).
Sem token novo: usa o `theme.css` atual. **Status: aguardando revisão** (bloqueia T023/T027).

| Artefato | Propósito | Origem |
|---|---|---|
| [`access-tokens.md`](./access-tokens.md) | Página `/account/access-tokens`: cabeçalho com contador "{n} de 10 ativos", lista em tabela (≥ md) e cartões (< md), selos Ativo/Expira em breve/Expirado/Revogado, "Nunca usado", estados vazio, limite, carregando e falha; modal Criar (nome 1–60, atalhos 7/30/90 dias/1 ano/data personalizada, padrão 90) com erros por `code` e passo "Copie seu token"; Revogar com `useConfirm`; seção "Como usar" (o que é o MCP, endereço, abas Claude Code/Claude Desktop/Cursor e VS Code/Outro cliente com blocos copiáveis, 7 exemplos, 6 cuidados); comportamento do Copiar; acessibilidade; **chaves `access_tokens.*` em pt, en e es** (§12) | `ui-ux-pro-max`, `ui-styling` |
| [`mockups/access-tokens.html`](./mockups/access-tokens.html) | Quadros A (1180 px) e B (375 px) da página completa, C vazio, D limite, E–G modal (passo 1, erros, passo 2 preenchido), H revogar. Abas, Copiar com `aria-live`, expiração e validação interativos | `frontend-design` |
| [`mockups/account-plan.html`](./mockups/account-plan.html) | Redesenho de `/account/plan` ([`account-plan.md`](./account-plan.md)): A ativo cartão (desktop), B ativo PIX + histórico vazio, C troca agendada, D cancelamento agendado, E atraso, F Gratuito + histórico vazio, G celular 375 px, H modal Trocar de plano, I carregando. Seletor de estado e largura interativo | `ui-ux-pro-max` |

Verificação com puppeteer + axe-core (`wcag2a`, `wcag2aa`, `wcag21a`, `wcag21aa`) a 1280 e 375 px:
**0 violações, 0 rolagem horizontal, nenhum alvo < 44 × 44 px**.

## Feature 014: marcas

Entrega do `ux-designer` para `specs/014-brands` (T001). Sem token novo: usa o `theme.css` atual
(incluindo `--color-platform-*`). **Status: aguardando revisão** (bloqueia o frontend de US1 e
T027/T028).

| Artefato | Propósito | Origem |
|---|---|---|
| [`brands.md`](./brands.md) | Item "Marcas" (`faBuilding`) no grupo Campanhas; catálogo das 27 redes + link extra (ícone, token, placeholder); lista `/brands` (cartões, "X de 10 marcas", vazio, limite, exclusão com `BRAND_HAS_CAMPAIGNS`); formulário `/brands/new` e `/brands/:id` (nome, logo, site, e-mail + "mostrar", perfis por menu de redes, links extras até 10, erros por campo, `BRAND_PROFILE_IN_USE`, `BRAND_LIMIT_REACHED`, e-mail não confirmado); construtor (seletor de marca no Básico, logo da marca na Aparência, Revisão, destino da tarefa "Perfil da marca" × "Link de conteúdo"); `BrandCard` na página pública e no widget; mapa de erros por código; checklist WCAG; textos pt + en/es principais | `ui-ux-pro-max`, `ui-styling` |

## Feature 018: wizard de pagamento sem modais e dashboard

Entrega do `ux-designer` para `specs/018-payment-wizard-dashboard` (T001, T002, T003). Sem token novo:
usa o `theme.css` atual e os componentes de `Components/ui/`. **Status: sem etapa de aprovação (FR-020);
o `react-developer` pode implementar.** Substitui `pricing.md` §3.6, §3.7 e §4.1 (checkout de 3 etapas) e os modais
de `account-plan.md` (`ChangePlanModal`, `ChangeCardModal`, `PaymentModal`).

| Artefato | Propósito | Origem |
|---|---|---|
| [`payment-wizard.md`](./payment-wizard.md) | Regra "nenhum modal"; wizard de 5 passos em `/account/plan/checkout` (`CheckoutStepper`, `OrderSummary`, `WizardPanel`, `WizardActions`, passos plan/payer/method/payment/done, cancelar cobrança na própria página, erros por código); páginas `/account/plan/change` (+ confirmação de downgrade), `/card`, `/payer`, `/cancel`; estados, acessibilidade; **chaves `billing.wizard.*` em pt, en e es**; mapa de implementação | `ui-ux-pro-max`, `ui-styling` |
| [`mockups/payment-wizard.html`](./mockups/payment-wizard.html) | Quadros A–I (wizard: passos 1 a 5, pagador sem perfil, cartão novo, PIX, cancelar cobrança, recusa, 375 px) e J–N (trocar plano, confirmar downgrade, trocar cartão, pagador, cancelar assinatura) | `frontend-design` |
| [`dashboard.md`](./dashboard.md) | Novo `DashboardPage` em `/campaigns`: saudação, alerta de cobrança, `PlanSummaryCard`, `PlanLimitsCard` (barras 80%/100%, Ilimitado, recursos incluídos/indisponíveis), estatísticas com seletor 7/30/90, `StatTile` ×6, gráfico diário + tabela, top 5, tabela por tipo de tarefa; estados, responsivo, acessibilidade; **chaves `dashboard.*` em pt, en e es** | `ui-ux-pro-max`, `dataviz` |
| [`mockups/dashboard.html`](./mockups/dashboard.html) | Quadros A–I: Business, Free no limite, limites ≥ 80%, atraso, conta nova, Enterprise, erro nas estatísticas, 375 px, carregando. Período e gráfico/tabela interativos | `frontend-design` |
