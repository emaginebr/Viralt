# Tasks: Identidade visual a partir da logomarca e correção do layout com preview

**Input**: documentos de design em `specs/006-logo-brand-redesign/`.
**Prerequisites**: plan.md, spec.md, research.md (R1–R9), data-model.md,
contracts/design-handoff.md, contracts/frontend-ui.md, quickstart.md.

**Agentes**:

| Agente | Responsável por |
|---|---|
| `ux-designer` | `docs/design/`, nunca `.tsx` |
| `react-developer` | `frontend/`, sem shell; build e teste rodam por um agente auxiliar |
| sessão principal | `specs/`, validação e o script de layout no scratchpad |
| `analyst` | README e `docs/` |

O `CLAUDE.md` fica com a sessão principal.

**Testes**: Vitest para os pontos do contrato (`campaignTheme`, `BrandLogo`, stepper) e validação
automatizada de layout e acessibilidade com puppeteer e axe (quickstart).

**Ordem das histórias**: a US3 (pacote de design) é P2 no spec, mas **bloqueia** a US1 e a US2, que
implementam o que ela especifica. Por isso ela vem antes, na Fase 2.

## Format: `[ID] [P?] [Story] Description`

---

## Phase 1: Setup

- [X] T001 Registrar a linha de base em `specs/006-logo-brand-redesign/validation.md`. A partir da branch `006-logo-brand-redesign`, rodar `npm test` e `npm run build` em `frontend/`, e o script de medição do construtor (`ovf6.cjs` do scratchpad) a 1024, 1280, 1366, 1440, 1536, 1600 e 1920 px. Anotar a altura em linhas dos rótulos dos passos e a largura do formulário a 1366 px.
- [X] T002 [P] Criar o script de validação de layout `layout6.cjs` no scratchpad (`.../scratchpad/axe/`). Ele percorre `/campaigns/new` e `/campaigns/{demo}/edit`, os 7 passos (clique real nas abas), nas larguras 320, 375, 1024, 1280, 1366, 1440, 1536, 1600 e 1920, mais o zoom de 200% (viewport 683 com `deviceScaleFactor` 2). Para cada caso, mede:
  - `scrollWidth > clientWidth` do documento;
  - elementos cujo `right` passa do contêiner pai com `overflow` visível;
  - o número de linhas de cada rótulo de passo (`height / line-height`);
  - a largura do formulário.

  Imprime uma tabela e o total de falhas (quickstart §3).

---

## Phase 2: User Story 3: pacote de design aprovado (Priority: P2, bloqueante) 🎯 pré-requisito

**Goal**: o `ux-designer` entrega D1–D7 (`contracts/design-handoff.md`) em `docs/design/`.

**Independent Test**: os mockups abrem no navegador com a logo e a paleta escura. O construtor a
1366 px não fica espremido. A tabela de contraste não tem nenhum par abaixo de AA.

- [X] T003 [US3] (ux-designer) Arquivar o design antigo. Mover os mockups, `tokens.md`, `theme.css` e `components.md` vigentes para `docs/design/archive/bilhete-premiado/`, mantendo cópias de trabalho que serão reescritas nas tarefas seguintes.
- [X] T004 [US3] (ux-designer) Gerar as variantes da logo com o script reproduzível `docs/design/brand/generate-brand-assets.cjs`, com puppeteer-core e `<canvas>` (research R4). As variantes são:
  - `viralt-logo.png` e `@2x`, para fundo escuro, recortadas e com o halo limpo;
  - `viralt-logo-light.png` e `@2x`, com a escrita escura;
  - `viralt-mark.png` e `@2x`;
  - `favicon.png` (48), `apple-touch-icon.png` (180), `logo192.png` e `logo512.png`.

  As saídas ficam em `docs/design/brand/`. O `README` da pasta traz as regras de uso: respiro, tamanho mínimo e o que não fazer.
- [X] T005 [US3] (ux-designer) Reescrever `docs/design/tokens.md` (D1) com:
  - a direção visual "Viralt";
  - a paleta amostrada da logo (âmbar, laranja, magenta, violeta) e os fundos e superfícies escuros em degraus;
  - os papéis `primary`, `secondary`, `accent` e os de estado;
  - `--gradient-brand`, `--color-link`, `--color-surface-2` e `--color-on-gradient`;
  - a tipografia (avaliar a troca da display por um pacote `@fontsource-variable` arredondado e geométrico, com o nome exato do pacote);
  - foco visível;
  - a **tabela de contraste** de todos os pares, com os ratios calculados;
  - os conjuntos neutros claro e escuro da campanha (data-model §3).
- [X] T006 [US3] (ux-designer) Reescrever `docs/design/theme.css` (D2): `@theme` do Tailwind 4 com os **mesmos nomes** de token, os tokens novos, `color-scheme: dark`, o `focus-ring` atualizado e `ticket`/`perforation` revistos ou removidos. O valor de cada token deve bater com o `tokens.md`.
- [X] T007 [US3] (ux-designer) Revisar `docs/design/components.md` (D4) para o tema escuro. Componentes: Button (todas as variantes), Input, Select, Textarea, Checkbox, Radio, Card, Badge, Alert, Table, Tabs, Modal, DropdownMenu, Toaster (`theme="dark"`), Skeleton, Pagination, ColorInput, FileInput e o editor rico. Acrescentar as specs de `BrandLogo` (variant/tone) e do **stepper horizontal** do construtor: rolagem interna, passo ativo visível, alvo ≥ 44 px, rótulo de 1 linha e selo "Opcional" compacto.
- [X] T008 [US3] (ux-designer) Criar `docs/design/builder-layout.md` (D5) com as faixas por container query, `wide` ≥ 1400, `medium` 880–1399 e `narrow` < 880 (data-model §4), e a largura mínima do formulário (560 px, confirmar). Para cada um dos 7 passos, dizer como os grids internos se reorganizam: tipo de campanha, Início/Término, prêmios, tarefas, login, cores e revisão.
- [X] T009 [US3] (ux-designer) Refazer os mockups em `docs/design/mockups/` (D6) no tema escuro, com o `@theme` copiado literalmente do `theme.css`. São eles:
  - `home.html`;
  - `auth.html` (login, novo);
  - `admin-list.html`;
  - `builder.html`, a 1366 px `medium`, a 1600 px `wide` e a 375 px `narrow`;
  - `public-campaign.html`, a 375 e a 1280 px, no padrão da marca e com fundo claro do organizador;
  - `widget.html`.

  Remover ou substituir `admin-form.html` e `entry-methods.html`, ou atualizá-los se continuarem referenciados.
- [X] T010 [US3] (ux-designer) Atualizar `docs/design/README.md` (D7): índice novo, "Bilhete Premiado" marcado como substituído e apontando para `archive/`.
- [X] T011 [US3] (sessão principal) Gate de aprovação. Conferir os itens D1–D7 contra `contracts/design-handoff.md`. Recalcular por amostragem 10 pares da tabela de contraste. Abrir `builder.html` a 1366 px com puppeteer e tirar screenshot. Registrar a aprovação, ou os ajustes pedidos ao `ux-designer`, em `specs/006-logo-brand-redesign/validation.md`.

**Checkpoint**: pacote de design aprovado. A US1 e a US2 podem começar.

---

## Phase 3: User Story 1: o site inteiro com a cara da marca (Priority: P1) 🎯 MVP

**Goal**: tema escuro com a paleta da logo e a logo em todas as telas; a personalização da campanha
continua funcionando.

**Independent Test**: quickstart §2. Logo e favicon em todas as telas, nenhum trecho claro herdado,
contraste AA, campanha com cor ou fundo do organizador correta e grep de hex limpo.

### Tests (US1)

- [X] T012 [P] [US1] (react-developer) Escrever `frontend/src/test/brandTheme.test.ts`:
  - `isBrandDefaultBg` (`null`, `''`, `#ffffff`, `#FFFFFF` → true; `#f5f0e6` → false);
  - `campaignThemeStyle` escolhe `--color-primary-foreground` branco ou tinta pelo maior contraste e ignora uma cor sem 4,5:1;
  - fundo claro do organizador → conjunto neutro claro; fundo escuro → conjunto escuro.
- [X] T013 [P] [US1] (react-developer) Escrever `frontend/src/test/brandLogo.test.tsx`: `BrandLogo` renderiza `alt` = nome do projeto, `srcSet` 1x/2x, `width`/`height`, `variant="mark"` e `tone="light-bg"` com os arquivos certos.

### Implementation (US1)

- [X] T014 [US1] (react-developer) Copiar `docs/design/theme.css` literalmente para `frontend/src/styles/theme.css`. Se o T005 mudou a tipografia: trocar o import em `frontend/src/index.tsx`, adicionar o pacote `@fontsource-variable/*` novo e remover o antigo de `frontend/package.json`.
- [X] T015 [P] [US1] (react-developer) Copiar os assets de `docs/design/brand/`. As variantes vão para `frontend/public/assets/brand/`; os favicons substituem `frontend/public/assets/img/favicon.png` e `apple-touch-icon.png`, além de `frontend/public/logo192.png` e `logo512.png`. Atualizar `frontend/public/manifest.json` (`theme_color` e `background_color`) e `frontend/index.html` (`<meta name="theme-color">`).
- [X] T016 [US1] (react-developer) Criar `frontend/src/Components/BrandLogo/index.tsx` seguindo `contracts/frontend-ui.md`, com props `variant`, `tone` e `className`, `alt` = `VITE_PROJECT_NAME || 'Viralt'`, `srcSet` e dimensões explícitas.
- [X] T017 [US1] (react-developer) Trocar o texto "Viralt." pela `BrandLogo`:
  - em `frontend/src/Components/Header.tsx` (público e painel, com o link da home levando `aria-label`);
  - na sidebar do painel, com `variant="mark"` quando estreita;
  - em `frontend/src/Components/Footer.tsx`.
- [X] T018 [US1] (react-developer) Aplicar a logo e o tema escuro nas telas de autenticação e na home: `frontend/src/Pages/LoginPage/`, `RecoveryPage/`, `ResetPasswordPage/`, `PasswordPage/`, `UserPage/` e `HomePage/` (Hero e seções). Tirar fundos ou imagens claros que conflitem com o mockup `auth.html`/`home.html`.
- [X] T019 [US1] (react-developer) Ajustar `frontend/src/Components/ui/*` ao `components.md` revisado. Em especial:
  - variantes do Button;
  - foco em fundo escuro;
  - Table, Tabs e Modal (scrim);
  - `Toaster.tsx` com `theme="dark"`;
  - ColorInput e FileInput;
  - editor rico (toolbar e área).

  Nenhuma cor hex nova.
- [X] T020 [US1] (react-developer) Reescrever `frontend/src/Components/campaignTheme.ts` conforme `contracts/frontend-ui.md`: `isBrandDefaultBg`, `campaignThemeStyle(primary, bg)` com o foreground calculado e o conjunto neutro claro ou escuro pelo tom de maior contraste, ignorando o fundo abaixo de 4,5:1, com `data-tone` (data-model §3).
- [X] T021 [US1] (react-developer) Usar o mesmo `campaignThemeStyle(primary, bg)` na área da campanha de `frontend/src/Pages/PublicCampaignPage/index.tsx`, `frontend/src/Pages/WidgetPage/index.tsx` (substituindo o `--theme-bg` atual) e `frontend/src/Components/CampaignPreview/index.tsx`. No "feito com", usar a `BrandLogo` com o `tone` conforme o fundo da campanha. Renderizar a descrição e o regulamento com contraste garantido no fundo escuro (research R8).
- [X] T022 [US1] (react-developer) Mudar o padrão do fundo no construtor. Em `frontend/src/Pages/CampaignBuilderPage/formState.ts`, `themeBgColor` passa a `''`. Em `steps/AppearanceStep.tsx` entra a opção "Padrão da marca" (limpa a cor). Ao carregar uma campanha em `index.tsx`, `#ffffff` legado vira `''`. Incluir as chaves i18n em `frontend/public/locales/{pt,en,es}/translation.json`.
- [X] T023 [US1] (react-developer) Varrer as páginas restantes para o tema escuro e para cores ad hoc: `DashboardPage`, `CampaignSearchPage`, `CampaignDetailPage`, `ParticipantListPage`, `SubmissionModerationPage`, `WinnerSelectionPage` e `Error404Page`. Garantir que `grep -rnE "#[0-9a-fA-F]{6}" frontend/src --include=*.tsx` só retorna `campaignTheme`, o `ColorInput` e os testes.
- [X] T024 [US1] (agente auxiliar com shell) Rodar `npm test` e `npm run build` em `frontend/` e corrigir as falhas com o `react-developer`, incluindo os testes antigos que dependiam de `#ffffff` ou de texto da marca.

**Checkpoint**: tema e logo aplicados; a US1 pode ser validada sozinha (quickstart §2).

---

## Phase 4: User Story 2: construtor com preview sem layout estourado (Priority: P1)

**Goal**: as faixas `wide`, `medium` e `narrow` por container query, o stepper horizontal e os
grids internos que se adaptam, sem estouro de 320 a 1920 px nem com zoom de 200%.

**Independent Test**: `layout6.cjs` com 0 falhas. A 1366 px, rótulos com ≤ 2 linhas e formulário
com ≥ 560 px.

### Tests (US2)

- [X] T025 [P] [US2] (react-developer) Escrever `frontend/src/test/builderLayout.test.tsx`:
  - o stepper horizontal mantém `role="tablist"`, `aria-orientation="horizontal"`, `aria-selected` e a navegação por setas;
  - trocar de passo chama `scrollIntoView` no ativo;
  - o hook de largura do contêiner escolhe `wide`, `medium` ou `narrow` pelos limites 1280 e 896 (com `ResizeObserver` mockado).

### Implementation (US2)

- [X] T026 [US2] (react-developer) Criar o hook `frontend/src/hooks/useContainerWidth.ts`, que observa a largura de um elemento via `ResizeObserver` e devolve a faixa `wide`, `medium` ou `narrow`. Em `frontend/src/Pages/CampaignBuilderPage/index.tsx`, ele substitui o `useMediaQuery` da viewport na decisão entre preview lateral e botão "Ver preview".
- [X] T027 [US2] (react-developer) Reestruturar o grid de `frontend/src/Pages/CampaignBuilderPage/index.tsx` com `@container/builder`, trocando `xl:`/`2xl:` por variantes de container:
  - `wide` (≥ 1280): passos verticais em 13rem, formulário com ≥ 560 px e preview de 375 px;
  - `medium` (896–1279): stepper no topo, formulário e preview com zoom 0,75;
  - `narrow` (< 896): stepper e formulário em largura total, preview pelo botão.

  Ajustar `frontend/src/Components/CampaignPreview/index.tsx` para receber a faixa (zoom ou largura) em vez de `xl:[zoom:0.75]`.
- [X] T028 [US2] (react-developer) Implementar o stepper horizontal conforme `components.md` e `builder-layout.md`. Se for preciso, estender `frontend/src/Components/ui/Tabs.tsx` com a variante horizontal compacta:
  - rolagem interna `overflow-x-auto` sem rolar a página;
  - rótulo `whitespace-nowrap` de 1 linha;
  - número ou check;
  - selo "Opcional" compacto;
  - alvo ≥ 44 px;
  - passo ativo visível.
- [X] T029 [P] [US2] (react-developer) Tornar os grids internos dos passos adaptáveis por container query (`@container` no formulário), seguindo o `builder-layout.md`. Arquivos em `frontend/src/Pages/CampaignBuilderPage/steps/`:
  - `BasicStep.tsx`: cartões de tipo de campanha e Início/Término;
  - `EntriesStep.tsx`: campos da tarefa e botões de reordenar;
  - `PrizesStep.tsx`: tabela ou lista de prêmios;
  - `LoginStep.tsx`;
  - `AppearanceStep.tsx`: cores, imagens e fontes;
  - `SettingsStep.tsx`;
  - `ReviewStep.tsx`: linhas de revisão.
- [X] T030 [US2] (react-developer) Conferir as demais telas de várias colunas (FR-008): `CampaignDetailPage`, `ParticipantListPage`, `WinnerSelectionPage` e `SubmissionModerationPage`. Corrigir os grids da viewport que estourem com a sidebar aberta, usando container query ou `min-w-0`.
- [X] T031 [US2] (agente auxiliar com shell) Rodar `npm test` e `npm run build` em `frontend/` e corrigir as falhas.

**Checkpoint**: construtor sem estouro; a US2 pode ser validada sozinha (quickstart §3).

---

## Phase 5: Polish e validação

- [X] T032 (sessão principal) Reconstruir a imagem do frontend: `docker compose up -d --build viralt-app` via WSL2. Rodar `layout6.cjs` (T002) e registrar a tabela em `specs/006-logo-brand-redesign/validation.md`. A meta é 0 falhas e, a 1366 px, rótulos com ≤ 2 linhas e formulário com ≥ 560 px (SC-004 e SC-005). Devolver as falhas ao `react-developer` até zerar.
- [X] T033 (sessão principal) Rodar o axe (`run5.cjs`, ampliado com home, login, widget e uma campanha de fundo claro) a 375 e a 1280 px. Registrar o resultado em `validation.md`. A meta é 0 violações A/AA (SC-003).
- [X] T034 [P] (sessão principal) Fazer screenshots de home, login, `/campaigns`, construtor (1366 e 375) e `/c/demo` (375) no scratchpad. Conferir visualmente contra os mockups do T009 e checar o SC-001 (logo em 100% das telas) e o SC-007 (sem trecho claro herdado).
- [X] T035 [P] (sessão principal) Rodar o grep de cores hex (SC-002) e registrar o resultado em `validation.md`.
- [X] T036 [P] (analyst) Atualizar o `README.md`: a seção de identidade visual aponta para `docs/design/` e o "Bilhete Premiado" é substituído. Atualizar também qualquer menção em `docs/*.md`.
- [X] T037 (sessão principal) Atualizar a seção **Styling** do `CLAUDE.md`. Ela passa a citar o design system "Viralt" em tema escuro, os tokens, a `BrandLogo` e `campaignTheme`, e o construtor por container query (faixas `wide`, `medium` e `narrow`).
- [X] T038 (sessão principal) Fazer a conferência final: `npm test`, `npm run build` e `dotnet test` (sem mudança). Registrar os números antes e depois em `validation.md` e marcar as tarefas.

---

## Dependencies & Execution Order

```text
Phase 1 (T001, T002)
   └─► Phase 2 / US3: T003 → T004 → T005 → T006 → T007 ∥ T008 → T009 → T010 → T011 (gate)
          ├─► Phase 3 / US1: T012 ∥ T013 → T014 → T015 ∥ T016 → T017 → T018 → T019 → T020 → T021 → T022 → T023 → T024
          └─► Phase 4 / US2: T025 → T026 → T027 → T028 → T029 → T030 → T031
                (US2 depende só do T014: tokens no código. Pode rodar depois de T014–T019 para
                 evitar conflito em index.tsx e Tabs.tsx com a US1)
                      └─► Phase 5: T032 → T033; T034 ∥ T035 ∥ T036; T037 → T038
```

- A US1 e a US2 mexem no mesmo `CampaignBuilderPage/index.tsx` (T022 e T026–T027). Como o
  `react-developer` é um agente só, essas tarefas rodam em sequência: primeiro T014–T024, depois
  T025–T031.
- O `ux-designer` produz tudo da Fase 2 em uma ou duas rodadas. O T011 pode devolver ajustes.

## Parallel Example

```text
# Depois do gate T011:
react-developer: T012 + T013 (testes US1) e T015 + T016 (assets + BrandLogo)
sessão principal: T002 pronto para medir

# Na Fase 5:
T034 (screenshots) ∥ T035 (grep) ∥ T036 (analyst)
```

## Implementation Strategy

1. **Design primeiro** (US3): nada vai ao código antes do gate T011.
2. **MVP = US1**: tema escuro, logo e campanha correta. Já entrega a "cara da marca".
3. **Depois a US2**: a correção do layout do construtor, validada com o `layout6.cjs`.
4. **Polish**: axe, screenshots, grep e docs.

O commit só acontece quando o usuário pedir, com o prefixo `fix:`.
