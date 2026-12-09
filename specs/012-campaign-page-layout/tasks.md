# Tasks: Layout compacto da página da campanha (desktop e celular)

**Input**: `specs/012-campaign-page-layout/` (plan.md, spec.md, research.md, data-model.md,
contracts/frontend-ui.md, quickstart.md) + design `docs/design/campaign-page-layout.md` e mockup
`docs/design/mockups/campaign-page-layout.html`.

**Tests**: incluídos (Vitest), porque o projeto cobre cada feature com testes de componente e a
spec exige que as tarefas continuem funcionando (SC-007). Medidas e axe são validação manual/script
(quickstart.md).

**Agentes**: código em `frontend/` → `react-developer`; `docs/design/` → `ux-designer`; `docs/` →
`analyst`; validação em Docker/puppeteer → sessão principal. Sem backend.

## Format: `[ID] [P?] [Story] Description`

---

## Phase 1: Setup

- [X] T001 Medir a baseline atual com puppeteer (scrollHeight a 375×812 e 1440×900, visitante e inscrito) para `demo` e para a campanha rica `layout12` (recriar pela API se não existir, ver quickstart.md §1) e registrar em `specs/012-campaign-page-layout/validation.md`
- [X] T002 [P] Marcar o design como aprovado (Status, D1–D7 aprovadas em 2026-12-09, D5 = 1 linha + `title`) em `docs/design/campaign-page-layout.md` e `docs/design/README.md`

---

## Phase 2: Foundational (bloqueia todas as histórias)

- [X] T003 Adicionar `PageBand` (`compact` | `split` | `split-wide`), `PAGE_SPLIT_MIN = 896`, `PAGE_SPLIT_WIDE_MIN = 1024` e `getPageBand(width)` em `frontend/src/hooks/useContainerWidth.ts` (sem mudar o comportamento do construtor)
- [X] T004 [P] Criar `useLineClamp(ref)` (retorna `clamped` via `ResizeObserver`, `scrollHeight > clientHeight`) em `frontend/src/hooks/useLineClamp.ts`
- [X] T005 [P] Adicionar as chaves de texto do §15 do design (e `public.aside_label`, `public.ver_menos`, `entryMethod.state.doneToday`) em pt, en, es em `frontend/public/locales/{pt,en,es}/translation.json` (pt `_one` com `{{count}}`)
- [X] T006 Trocar `max-w-xl px-4` por `max-w-6xl px-4 sm:px-6` no header, `main` e rodapé de `frontend/src/Pages/PublicCampaignPage/index.tsx`
- [X] T007 Reestruturar `frontend/src/Components/CampaignPageView/index.tsx` no grid do §4 do design (`@container/page`, hero `@4xl/page:col-span-2`, coluna principal, `<aside>`, slot da barra; ordem do DOM fixa; `min-w-0`; `gap-4`/`gap-6`/`gap-8`), banda via `useContainerWidth`+`getPageBand` (preview sempre `compact`), mantendo as props atuais e o conteúdo atual dentro dos novos slots
- [X] T008 [P] Testes da banda e da ordem do DOM (hero → inscrição/progresso → tarefas → prêmios → ranking → regulamento) em `frontend/src/test/campaignPageLayout.test.tsx` e de `getPageBand` em `frontend/src/test/useContainerWidth.test.ts`

**Checkpoint**: página em grid de 2 colunas no desktop com o conteúdo antigo; testes atuais passando.

---

## Phase 3: User Story 1 - Visitante entende a campanha e se inscreve sem rolar muito (P1) 🎯 MVP

**Goal**: topo compacto, inscrição visível sem rolar, 4 tarefas para o visitante, barra "Participar agora" no celular.
**Independent Test**: campanha rica como visitante: ≤ 2450 px (375) / ≤ 1600 px (1440 com a lateral ainda antiga, ver US3), botão visível sem rolar.

- [X] T009 [P] [US1] `CountdownTimer variant="compact"` (§6.2: "Termina em"/"Começa em"/"Encerrada em", participantes, blocos `grid-cols-4`, texto `sr-only` igual ao atual) em `frontend/src/Components/CountdownTimer/`
- [X] T010 [US1] Criar `frontend/src/Components/CampaignPageView/CampaignHero.tsx` (§6.1): hero mais baixo, `h1`, descrição `line-clamp-3 whitespace-pre-line` + "Ver mais/Ver menos" com `useLineClamp`, teaser "1º prêmio" (`#prizes`, só `compact`, foco em `#prizes`), botão "Assistir ao vídeo" com `Components/ui` Modal e `iframe` montado só aberto, contador compacto; usar em `CampaignPageView/index.tsx`
- [X] T011 [P] [US1] `CampaignJoinForm` com `@container/join`, campos `grid @lg/join:grid-cols-2`, cabeçalho em uma linha e rodapé botão + aviso de privacidade (§6.3), mesmos campos/regras, em `frontend/src/Components/CampaignJoinForm/`
- [X] T012 [US1] Densidade compacta no `EntryMethodCard`: props `density`, `expanded`, `onToggle`, `onRequestOpen` (contrato §6); linha com tile `size-10`, título `line-clamp-2`, selos e estado na linha, bordas por estado; modo visitante sem disclosure nem ação; `comfortable` inalterado, em `frontend/src/Components/EntryMethodCard/index.tsx` e `cardStyles.ts`
- [X] T013 [US1] Criar `frontend/src/Components/CampaignPageView/TaskList.tsx` (cabeçalho "Ganhe mais pontos" + resumo com link `#join`; visitante: 4 + "Ver todas as N tarefas"/"Ver menos" com foco no botão) e usar no `CampaignPageView`
- [X] T014 [US1] Criar `frontend/src/Components/CampaignPageView/StickyBar.tsx` (estado visitante): `sticky bottom-0 z-10 @4xl/page:hidden`, `IntersectionObserver` no cartão de inscrição, `hidden` quando visível/abaixo, "Participar agora" foca o primeiro campo; não renderiza em preview nem fora de campanha aberta
- [X] T015 [P] [US1] Testes: descrição "Ver mais" só quando cortada, teaser e foco em `#prizes`, vídeo em modal (iframe só aberto, `Esc` fecha), visitante vê 4 tarefas + "Ver todas", barra visitante, preview sem barra, em `frontend/src/test/campaignPageLayout.test.tsx`

**Checkpoint**: MVP do visitante.

---

## Phase 4: User Story 2 - Participante inscrito cumpre as tarefas numa lista compacta (P1)

**Goal**: progresso compacto, acordeão, ação de link na linha, grupo de concluídas, "Próxima tarefa".
**Independent Test**: inscrever-se, altura com linhas fechadas ≤ 2450 / ≤ 1650, cumprir tarefa de link pela linha e pergunta pelo painel.

- [X] T016 [US2] Criar `frontend/src/Components/CampaignPageView/ProgressCard.tsx` (§6.3: `h2` com `tabindex="-1"`, pontos, "N de M tarefas concluídas", barra `aria-hidden`, Copiar link/WhatsApp/E-mail sem tarefa de indicação; estado "Você concluiu todas as tarefas!" + linha da diária) substituindo o painel atual em `CampaignPageView/index.tsx`
- [X] T017 [US2] Acordeão no `TaskList` (`openEntryId`, uma aberta, corpo sempre montado com `hidden`, abre em erro via `onRequestOpen`), ação de link na linha para inscritos (`inlineAction`, nome completo `sr-only`, "(abre em nova aba)"), e `openNext()` exposto por ref (obrigatória primeiro, abre, rola com `behavior` respeitando `prefers-reduced-motion`, foca o cabeçalho) em `frontend/src/Components/CampaignPageView/TaskList.tsx` e `EntryMethodCard/index.tsx`
- [X] T018 [US2] Grupo recolhido "Concluídas (N)" (concluídas não diárias ≥ 3, no fim) e lista inteira atrás de "Ver tarefas concluídas (N)" quando tudo concluído, em `frontend/src/Components/CampaignPageView/TaskList.tsx`
- [X] T019 [US2] Estado inscrito do `StickyBar` (`role="region"` "Seu progresso", "{points} pt · {done} de {total} tarefas", barra decorativa, "Próxima tarefa" → `openNext()`; ausente quando tudo concluído) em `frontend/src/Components/CampaignPageView/StickyBar.tsx`
- [X] T020 [P] [US2] Testes do modo compacto: disclosure (`aria-expanded`/`aria-controls`), texto digitado preservado ao trocar de tarefa, erro abre a tarefa, ação de link credita como antes, nenhuma aberta no carregamento, em `frontend/src/test/entryMethodCardCompact.test.tsx`
- [X] T021 [P] [US2] Testes de progresso, grupo "Concluídas", tudo concluído, "Próxima tarefa" (obrigatória primeiro + foco) e barra do inscrito em `frontend/src/test/campaignPageLayout.test.tsx`
- [X] T022 [US2] Ajustar testes existentes que dependiam do painel "Indique amigos" ou do cartão antigo na página (ex.: `frontend/src/test/entryMethodCard.test.tsx` continua no `comfortable`) para o novo layout

**Checkpoint**: participante inscrito completo.

---

## Phase 5: User Story 3 - Prêmios, ranking e regulamento compactos (P2)

**Goal**: lateral compacta com limites por banda.
**Independent Test**: 5 prêmios e ranking 10: 3/3 no celular, 5/5 no desktop, "Ver todos"; desktop ≤ 1600 px.

- [X] T023 [P] [US3] Criar `frontend/src/Components/PrizeListItem/index.tsx` (contrato §7: miniatura `size-14` `alt=""` ou troféu, "Nº prêmio", `h3` `line-clamp-2`, detalhe `line-clamp-1` com quantidade e descrição ou pontos mínimos, `title` com a descrição completa, destaque do 1º com `brand-edge`)
- [X] T024 [US3] Seção de prêmios no `CampaignPageView` (`id="prizes" tabindex="-1"`, resumo "{prizes} prêmios · {units} unidades", limite 3 `compact` / 5 split + "Ver todos os N prêmios"/"Ver menos") em `frontend/src/Components/CampaignPageView/index.tsx`
- [X] T025 [P] [US3] `LeaderboardTable variant="compact"` (lista `<ol>`, limite 3/5 por prop, "Ver os N primeiros", participante atual com "(você)" e linha extra após "…" `aria-hidden` quando fora do recorte) em `frontend/src/Components/LeaderboardTable/`
- [X] T026 [US3] Regulamento em uma linha (§6.7) no `<aside>` de `frontend/src/Components/CampaignPageView/index.tsx`
- [X] T027 [P] [US3] Testes de `PrizeListItem`, limites 3/5 por banda, "Ver todos", ranking compacto com "(você)" em `frontend/src/test/campaignPageLayout.test.tsx`

---

## Phase 6: User Story 4 - Campanha encerrada, pausada ou agendada (P3)

- [X] T028 [US4] Criar `frontend/src/Components/CampaignPageView/ClosedNotice.tsx` ("Inscrições encerradas" + data e aviso de ganhadores; pausada: "A participação está pausada no momento."; inscrito vê pontos finais) e aplicar os estados do §7 do design no `CampaignPageView` (sem tarefas para visitante, tarefas recolhidas para inscrito, ganhadores no lugar do ranking quando houver, agendada com inscrição desabilitada como hoje, sem barra)
- [X] T029 [P] [US4] Testes dos estados encerrada, pausada e agendada em `frontend/src/test/campaignPageLayout.test.tsx`

---

## Phase 7: User Story 5 - Preview do construtor continua igual ao celular (P3)

- [X] T030 [US5] Garantir no `CampaignPageView` em `mode="preview"`: banda `compact`, sem barra, sem observers/rolagem, sem rolagem horizontal no painel e no modal do preview; ajustar `frontend/src/Components/CampaignPreview/index.tsx` só se necessário
- [X] T031 [P] [US5] Teste do preview (banda compacta, sem barra, sem `iframe`) em `frontend/src/test/campaignPageLayout.test.tsx`

---

## Phase 8: Polish & Cross-Cutting

- [X] T032 `npm test` e `npm run build` em `frontend/` verdes
- [X] T033 Reconstruir `viralt-app` no Docker (WSL2) e validar com puppeteer o quickstart.md §2–§6 (alturas, acima da dobra, rolagem horizontal em 320–1920 e no preview, fluxos 1–10), registrando em `specs/012-campaign-page-layout/validation.md`
- [X] T034 axe A/AA 0 violações a 375 e 1440 nos estados visitante, inscrito, tudo concluído e encerrada, tons claro e escuro, fundo Cobrir e Mosaico; registrar em `validation.md`
- [X] T035 [P] Atualizar referências ao layout antigo em `docs/design/entry-methods.md` §6 e `docs/design/components.md` (ux-designer) e em `README.md`/`docs/` se citarem a página pública (analyst)
- [X] T036 Atualizar `CLAUDE.md` (frase sobre a página pública: duas colunas ≥ 896 px de contêiner, tarefas compactas com `density`, barra `sticky` só no celular)

---

## Dependencies & Execution Order

- Setup (T001–T002) → Foundational (T003–T008) → histórias.
- US1 (T009–T015) é o MVP. US2 depende de T012/T013 (densidade compacta e `TaskList`). US3 depende só
  do Foundational (pode ir em paralelo com US1/US2). US4 depende de US2 (estado inscrito). US5 depende
  de US1.
- Polish depois de todas as histórias.

### Parallel Opportunities

- T002 ∥ T001; T004 ∥ T005 ∥ T003; T009 ∥ T011 ∥ T023 ∥ T025 (arquivos diferentes).
- Testes marcados [P] por história podem ser escritos junto da implementação da mesma história.

## Implementation Strategy

1. Foundational: grid novo com o conteúdo antigo (sem regressão).
2. MVP: US1 (visitante) → medir.
3. US2 (inscrito) e US3 (lateral) → medir de novo contra SC-001/SC-002/SC-003.
4. US4, US5, polimento, axe, docs.
