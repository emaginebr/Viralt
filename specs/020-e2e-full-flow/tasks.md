# Tasks: Testes E2E do fluxo completo em homologação

**Input**: `specs/020-e2e-full-flow/` (plan.md, spec.md, research.md, data-model.md, contracts/, quickstart.md)
**Tests**: pedidos pela própria feature (E2E) + unitários das peças novas do backend e do botão.

## Phase 1: Setup

- [X] T001 dotnet-developer: criar `backend/Viralt.DTO/Settings/DeploymentSettings.cs` (`Stage`: Development|Homologation|Production, default Production, valor inválido → Production) e `backend/Viralt.DTO/Settings/TestingSettings.cs` (`ApiKey`, `EmailDomain` default `e2e.viralt.test`), registrar `IOptions` em `backend/Viralt.Application/Startup.cs`
- [X] T002 [P] devops-engineer: `Deployment__Stage` e `Testing__*` em `backend/Viralt.API/appsettings*.json` (Development = Development; Docker e Production sem stage → default Production), `docker-compose.yml` (`Deployment__Stage: Homologation`, `Testing__ApiKey: ${VIRALT_TEST_API_KEY:-}`), `.env.example` (`# VIRALT_TEST_API_KEY=`), `deploy/k8s/viralt/api-configmap.yaml` (`Deployment__Stage: Homologation`, `Testing__EmailDomain: e2e.viralt.test`)

## Phase 2: Foundational

- [X] T003 dotnet-developer: `backend/Viralt.DTO/Environment/EnvironmentInfo.cs` + `EnvironmentController` `GET api/environment` (anônimo) em `backend/Viralt.API/Controllers/EnvironmentController.cs`, `payments` derivado de `Asaas:ApiKey`/`Asaas:Environment` (disabled|sandbox|production) conforme `contracts/api-environment-testing.md`

## Phase 3: US2 — Confirmação de e-mail só para homologação (P1)

**Independent test**: com Stage=Homologation e chave, confirmar um e-mail de teste → 200; com Stage=Production ou sem chave → 404.

- [X] T004 [US2] dotnet-developer: `AuthService.ConfirmEmailForTestingAsync(email)` em `backend/Viralt.Domain/Services/AuthService.cs` (grava `email_confirmed_at` se nulo e invalida o cache de e-mail confirmado) + `TestingController` `POST api/testing/confirm-email` em `backend/Viralt.API/Controllers/TestingController.cs` (404 em produção/sem chave/chave errada com `CryptographicOperations.FixedTimeEquals`, 400 `TEST_EMAIL_DOMAIN`, 404 `USER_NOT_FOUND`, `[EmailRateLimit]`)
- [X] T005 [US2] dotnet-developer: supressão de envio para `@{Testing:EmailDomain}` fora de produção no ponto único de envio (`IEmailNotificationService` / serviço de e-mail em `backend/Viralt.Domain/Services/`), log sem endereço
- [X] T006 [P] [US2] qa-developer: testes em `backend/Viralt.Tests/` para T003–T005 (stage default, payments, 404s, domínio, idempotência, supressão)

## Phase 4: US1 — Fluxo completo E2E (P1)

**Independent test**: `dotnet test backend/Viralt.E2ETests` contra o docker local passa as 7 etapas.

- [X] T007 [US1] dotnet-developer: `CampaignService.End(campaignId, userId)` (acesso Write via `IAccessService`, 409 `CAMPAIGN_ARCHIVED`, idempotente) + `POST api/Campaign/end/{id}` em `backend/Viralt.API/Controllers/CampaignController.cs`
- [X] T008 [US1] dotnet-developer: MCP `campaign_end` em `backend/Viralt.Mcp/Tools/CampaignTools.cs`, `ApiRoutes.CAMPAIGN_END`, `ToolRouteMap` (+ exclusões `api/environment`, `api/testing`), contagem 61 em `backend/Viralt.Mcp.Tests/RouteCoverageTests.cs`
- [X] T009 [P] [US1] qa-developer: testes de `End` em `backend/Viralt.Tests/Domain/Services/` (404/403/409/200/idempotente)
- [X] T010 [US1] react-developer: `campaignService.endCampaign(id)` + botão "Encerrar campanha" com confirmação inline na página de detalhe da campanha (`frontend/src/Pages/` da rota `/campaigns/:id`), textos pt/en/es, teste Vitest em `frontend/src/test/`
- [X] T011 [US1] qa-developer: criar `backend/Viralt.E2ETests` (xUnit + Microsoft.Playwright, adicionado ao `Viralt.sln`, sem rodar no CI de deploy): `E2ESettings`, `TestData` (runId, 15 participantes distintos, logo PNG em memória), `Report` (json+md, screenshots/trace na falha, mascaramento), guarda de ambiente, page objects e `FullFlowTests` com as 7 etapas conforme `contracts/e2e-runner.md`
- [X] T012 [US1] qa-developer: rodar o E2E contra o docker local (WSL) e corrigir até passar; registrar o resultado

## Phase 5: US3 — Ambiente declarado e bloqueio em produção (P2)

- [X] T013 [US3] qa-developer: teste unitário da guarda do E2E (production/payments≠sandbox → falha sem criar nada) em `backend/Viralt.E2ETests/` (teste puro, sem navegador)

## Phase 6: US4 — Disparo pelo GitHub Actions (P3)

- [X] T014 [US4] devops-engineer: `.github/workflows/e2e.yml` (workflow_dispatch, input `base_url` default `https://viralt.site`, secrets `VIRALT_TEST_API_KEY` + `VIRALT_E2E_CARD_*`, instala Chromium, publica `TestResults/e2e` como artefato) e `deploy-prod.yml` gravando `Testing__ApiKey` no Secret do cluster quando `VIRALT_TEST_API_KEY` existir; garantir que `Viralt.E2ETests` não entra nos testes do deploy

## Phase 7: Polish

- [X] T015 [P] analyst: `docs/E2E.pt-BR.md` (como rodar local/cluster, variáveis, relatório, promoção a produção) e atualização de `docs/MCP.pt-BR.md` (`campaign_end`)
- [X] T016 atualizar `CLAUDE.md` (Deployment:Stage, Testing:*, api/environment, api/testing, campaign end, 61 ferramentas, Viralt.E2ETests) e rodar build + testes backend/frontend
- [ ] T017 validação manual no cluster depois do deploy (quickstart: `api/environment`, workflow E2E)

## Dependencies

Setup (T001–T002) → T003 → US2 (T004–T006) → US1 (T007–T012; T011 depende de T004, T007, T010) → US3 (T013) → US4 (T014) → Polish.
Paralelo: T002 com T001; T006 com T007/T008; T009/T010 entre si; T015 com T014.

## MVP

US2 + US1 rodando no docker local.

## Notas da execução (T012)

- Execução local `20261215021030-69qq` (docker compose em portas alternativas): as 7 etapas passam (participações ≈ 2 min).
- Bugs encontrados pelo E2E e corrigidos: o painel de sorteio enviava `selectionMethod` 0/1/2, mas a API usa 1/2/3. Com isso, "Aleatório" dava 500 e "Ranking" sorteava aleatório. A correção está em `frontend/src/Pages/WinnerSelectionPage/index.tsx`, com teste `winnerSelectionMethod.test.tsx`. Também foram corrigidos seletores do próprio teste: o `ConfirmModal` usa `alertdialog`, e "Enviar"/"Já fiz" têm texto `sr-only` no nome acessível.
