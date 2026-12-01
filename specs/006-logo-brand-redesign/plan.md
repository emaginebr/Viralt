# Implementation Plan: Identidade visual a partir da logomarca e correção do layout com preview

**Branch**: `006-logo-brand-redesign` | **Date**: 2026-12-01 | **Spec**: [spec.md](./spec.md)
**Input**: Feature specification from `specs/006-logo-brand-redesign/spec.md`

## Summary

O site troca a direção "Bilhete Premiado" por uma identidade derivada da logomarca
(`docs/viralt-logo.png`), em **tema escuro** em todas as telas. A troca tem três partes:

- **Paleta e logo:** paleta âmbar, laranja, magenta e violeta, com gradiente de marca. A logo e as
  variantes substituem o texto "Viralt.", e entram favicons novos.
- **Tokens:** a mudança é feita trocando os **valores** dos tokens semânticos, que já são a única
  fonte de cor dos componentes, mais `color-scheme: dark`.
- **Campanha:** a área da campanha mantém a cor do organizador. Um fundo claro escolhido de propósito
  ganha tokens neutros claros, e o `#ffffff` legado conta como "padrão da marca".

O construtor deixa de usar breakpoints da viewport e passa a usar **container queries**. São três
faixas de largura:

- `wide`: passos verticais, formulário e preview a 375 px;
- `medium`: stepper horizontal, formulário largo e preview a 0,75;
- `narrow`: stepper horizontal e preview pelo botão.

A largura mínima do formulário é 560 px. Com isso some o aperto medido a 1366 px ("Métodos / de /
pontuar" em 3 linhas e cartões espremidos).

## Technical Context

**Language/Version**: TypeScript 5 / React 18 (frontend). Sem mudança no backend.
**Primary Dependencies**:
- Vite 6, Tailwind 4 (com container queries nativas `@container`) e Radix (Tabs/Modal);
- sonner, i18next, FontAwesome e `@fontsource-variable/*`;
- a fonte de display pode ser trocada por outro pacote `@fontsource-variable` (research R3).

**Storage**: N/A.
**Testing**: Vitest (`frontend/src/test`); harness puppeteer-core + axe-core (scratchpad), com o novo
script de layout.
**Target Platform**: SPA em nginx; navegadores modernos, desktop e mobile.
**Project Type**: web (só a parte `frontend/` muda, mais `docs/design/`).
**Performance Goals**:
- logo com `width`/`height` explícitos (sem CLS);
- variante 2x com menos de 60 KB e favicon com menos de 10 KB.

**Constraints**:
- WCAG 2.1 AA no tema escuro;
- sem rolagem horizontal de 320 a 1920 px e com zoom de 200%;
- pt, en e es;
- fontes hospedadas localmente.

**Scale/Scope**:
- cerca de 16 páginas e 23 componentes de `ui/`;
- 7 passos do construtor;
- página pública e widget.

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| Princípio | Verificação | Status |
|---|---|---|
| I. Skills | `ui-ux-pro-max`, `design-system` e `ui-styling` (ux-designer); `frontend-design` (react-developer). Sem nova entidade, então não se aplica `react-architecture` | ✅ |
| II. Regras gerais | sem secrets; commits `fix:` só quando pedido; a sessão principal edita só `specs/` e `CLAUDE.md` e delega o resto | ✅ |
| III. Estrutura | design em `docs/design/`, código em `frontend/` | ✅ |
| IV. Agentes | `ux-designer` (design, nunca `.tsx`) → aprovação → `react-developer` → validação na sessão principal → `analyst` (README/docs) | ✅ |
| VI. Frontend | Tailwind + tokens; sem cor ad hoc; Radix; fontes locais; i18n nos 3 idiomas; WCAG AA | ✅ |
| VII. Deploy | só a imagem do frontend muda; sem infra nova | ✅ |
| Transição | não amplia legado | ✅ |

**Pós-design**: sem violações. A constitution cita "Bilhete Premiado" só no histórico do Sync
Impact Report, então não precisa de emenda.

## Project Structure

### Documentation (this feature)

```text
specs/006-logo-brand-redesign/
├── spec.md · plan.md · research.md (R1–R9) · data-model.md · quickstart.md
├── contracts/design-handoff.md   # D1–D7, entrega do ux-designer
├── contracts/frontend-ui.md      # BrandLogo, campaignTheme, construtor por container query
├── checklists/requirements.md
└── tasks.md                      # /speckit.tasks
```

### Source Code (repository root)

```text
docs/design/
├── tokens.md · theme.css · components.md · README.md      # reescritos (D1, D2, D4, D7)
├── builder-layout.md                                     # novo (D5)
├── brand/ (variantes + generate-brand-assets.cjs)        # novo (D3)
├── mockups/*.html                                        # refeitos no tema escuro (D6)
└── archive/bilhete-premiado/                             # mockups e tokens antigos

frontend/
├── index.html                                            # theme-color, favicons
├── public/assets/brand/*, public/assets/img/favicon.png, apple-touch-icon.png, logo192/512.png
├── public/locales/{pt,en,es}/translation.json            # "Padrão da marca", rótulos do stepper
└── src/
    ├── styles/theme.css                                  # cópia do D2
    ├── index.tsx                                         # fontes
    ├── Components/BrandLogo/index.tsx                    # novo
    ├── Components/Header.tsx, Footer.tsx, ui/*           # logo e ajustes ao tema escuro
    ├── Components/campaignTheme.ts                       # foreground, fundo e conjunto neutro
    ├── Components/CampaignPreview, CampaignPageView      # tema da campanha igual ao real
    ├── Pages/CampaignBuilderPage/index.tsx + steps/*     # container queries, stepper, grids
    ├── Pages/{Home,Login,Recovery,ResetPassword,PublicCampaign,Widget}Page
    └── test/brandTheme.test.ts, builderLayout.test.tsx   # novos
```

**Structure Decision**: web app; só `frontend/` e `docs/design/` mudam.

## Ordem de execução (por agente)

1. **`ux-designer`** entrega os itens D1–D7 do `contracts/design-handoff.md`, incluindo o script que
   gera as variantes da logo.
2. **Sessão principal** revisa a tabela de contraste e os mockups a 1366 px e aprova (gate).
3. **`react-developer`** implementa, em ordem:
   1. tema e fontes;
   2. assets e `BrandLogo`;
   3. componentes `ui/` no tema escuro;
   4. `campaignTheme` e a área da campanha;
   5. construtor por container query, com o stepper e os grids dos passos;
   6. telas restantes;
   7. testes Vitest.

   O build e os testes rodam com o agente auxiliar, porque o `react-developer` não tem shell.
4. **Sessão principal** roda o quickstart: script de layout em 9 larguras × 7 passos × 2 modos, axe e
   grep de cores. Registra o resultado em `specs/006-*/validation.md`.
5. **`analyst`** atualiza o README (identidade/screenshots, se houver) e o `CLAUDE.md` (a seção
   Styling cita "Bilhete Premiado").

## Complexity Tracking

Sem violações da constitution.
