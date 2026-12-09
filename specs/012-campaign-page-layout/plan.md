# Implementation Plan: Layout compacto da página da campanha (desktop e celular)

**Branch**: `012-campaign-page-layout` | **Date**: 2026-12-09 | **Spec**: [spec.md](./spec.md)
**Input**: Feature specification from `specs/012-campaign-page-layout/spec.md`
**Design**: [`docs/design/campaign-page-layout.md`](../../docs/design/campaign-page-layout.md) + mockup
[`docs/design/mockups/campaign-page-layout.html`](../../docs/design/mockups/campaign-page-layout.html)

## Summary

Reescrever a apresentação da página pública `/c/:slug` (componente compartilhado
`Components/CampaignPageView`) em dois arranjos decididos pela largura do contêiner
(`@container/page`): `compact` (< 896 px, uma coluna) e `split`/`split-wide` (≥ 896 / ≥ 1024 px, duas
colunas, página até 1152 px). Tarefas viram linhas compactas com acordeão (nova densidade do
`EntryMethodCard`), prêmios viram `PrizeListItem`, contador/ranking ganham variante compacta, conteúdo
longo ganha "Ver mais / Ver todos", e o celular ganha uma barra `sticky` de inscrição/progresso. Só
frontend; nenhuma mudança de API, dados ou regras.

## Technical Context

**Language/Version**: TypeScript 5.x, React 18
**Primary Dependencies**: Vite 6, Tailwind CSS 4 (container queries nativas `@container`/`@4xl/page:`),
Radix (Modal já existente em `Components/ui`), i18next 25, FontAwesome
**Storage**: N/A (sem dados novos)
**Testing**: Vitest + Testing Library (`src/test/`); validação visual com puppeteer-core + axe-core na
stack Docker local (scripts no scratchpad)
**Target Platform**: navegadores modernos (container queries, `IntersectionObserver`,
`ResizeObserver`, `line-clamp`), celular e desktop
**Project Type**: web (frontend React; backend sem mudanças)
**Performance Goals**: altura total ≤ 2450 px (375 × 812) e ≤ 1600 px (1440 × 900) para 9 tarefas e
5 prêmios (visitante); `iframe` do YouTube só carrega ao abrir a janela
**Constraints**: WCAG 2.1 AA (axe 0), sem rolagem horizontal de 320 a 1920 px, ordem do DOM igual nos
dois arranjos, só variantes `@…/page` dentro do `CampaignPageView` (o preview do construtor tem 375 px
lógicos), `sticky` só na barra do celular, nenhum token novo
**Scale/Scope**: ~8 componentes alterados/novos, ~25 chaves i18n × 3 idiomas, testes de componente

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| Princípio | Verificação | Status |
|---|---|---|
| I. Skills obrigatórias | Sem entidade nova (não precisa `react-architecture`); i18n segue o padrão existente; modal usa `Components/ui/Modal` (skill `react-modal`) | ✅ |
| II. Regras gerais | Commits `fix:`; sem segredos; Docker só via WSL2 | ✅ |
| III. Estrutura | Arquivos em `frontend/src/Components`, `hooks/`, `Pages/`, `test/`; casing respeitado | ✅ |
| IV. Agentes | `ux-designer` já entregou o design (atualiza o status para aprovado); `react-developer` implementa; sem backend (sem `dotnet-developer`/`qa-developer`); `analyst` só se algum doc citar o layout antigo | ✅ |
| VI. Frontend | Vite + Tailwind, sem lib CSS nova, sem state management novo, Context API inalterada, `interface` para tipos | ✅ |
| VI. Acessibilidade | Disclosure nativo (`button` + `aria-expanded`), alvos ≥ 44 px, ordem lógica, `prefers-reduced-motion`, zoom 200 % (cai no `compact`), `aria-live` mantido, modal prende foco | ✅ |
| VII. Deploy | Sem mudança de infra | ✅ |

Nenhuma violação; Complexity Tracking vazio.

## Project Structure

### Documentation (this feature)

```text
specs/012-campaign-page-layout/
├── plan.md              # este arquivo
├── research.md          # decisões técnicas (R1–R9)
├── data-model.md        # estado de UI (sem dados persistidos)
├── quickstart.md        # roteiro de validação (medidas, axe, fluxos)
├── contracts/
│   └── frontend-ui.md   # props e comportamento dos componentes
├── checklists/requirements.md
└── tasks.md             # /speckit.tasks
```

### Source Code (repository root)

```text
frontend/src/
├── Pages/PublicCampaignPage/index.tsx        # max-w-xl → max-w-6xl, px-4 sm:px-6 (header/main/rodapé)
├── Components/
│   ├── CampaignPageView/
│   │   ├── index.tsx                         # grid @container/page, ordem do DOM, estados, limites "Ver …"
│   │   ├── CampaignHero.tsx                  # NOVO: hero + descrição clamp + teaser + vídeo + contador
│   │   ├── ProgressCard.tsx                  # NOVO: progresso do inscrito / tudo concluído
│   │   ├── TaskList.tsx                      # NOVO: lista, acordeão (openEntryId), 4 + "Ver todas", grupo "Concluídas"
│   │   ├── StickyBar.tsx                     # NOVO: barra do celular (IntersectionObserver)
│   │   └── ClosedNotice.tsx                  # NOVO: encerrada / pausada
│   ├── EntryMethodCard/index.tsx (+cardStyles.ts)  # prop density 'compact' | 'comfortable', expanded/onToggle
│   ├── PrizeListItem/index.tsx               # NOVO
│   ├── CountdownTimer/                       # variant 'compact'
│   ├── LeaderboardTable/                     # variant 'compact' + limite + "(você)"
│   ├── CampaignJoinForm/                     # @container/join, 2 colunas
│   └── ui/                                   # reutiliza Modal, Button, Badge
├── hooks/
│   ├── useContainerWidth.ts                  # + banda da página (compact/split/split-wide)
│   └── useLineClamp.ts                       # NOVO: detecta texto cortado (ResizeObserver)
├── public/locales/{pt,en,es}/translation.json  # chaves do design §15
└── test/
    ├── campaignPageLayout.test.tsx           # NOVO
    ├── entryMethodCardCompact.test.tsx       # NOVO
    └── (ajustes em entryMethodCard.test.tsx e outros que procuram PrizeCard/painel de indicação)
```

**Structure Decision**: aplicação web; só `frontend/`. Os componentes novos do `CampaignPageView`
ficam na mesma pasta para manter o arquivo principal legível (hoje 463 linhas).

## Complexity Tracking

Sem violações.
