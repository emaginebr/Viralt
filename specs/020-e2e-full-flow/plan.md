# Implementation Plan: Testes E2E do fluxo completo em homologação

**Branch**: `020-e2e-full-flow` | **Date**: 2026-12-14 | **Spec**: [spec.md](./spec.md)
**Input**: Feature specification from `/specs/020-e2e-full-flow/spec.md`

## Summary

Criar um teste E2E que usa o navegador, com Playwright para .NET e xUnit, no novo projeto
`backend/Viralt.E2ETests`. Ele percorre as 7 etapas contra o ambiente local (docker compose) ou o cluster
(`https://viralt.site`) e só roda quando o alvo se declara homologação ou desenvolvimento, com pagamentos no
sandbox.

O backend ganha:

- **Declaração do ambiente:** `Deployment:Stage`. Na ausência, vale `Production`.
- **`GET api/environment`:** anônimo; devolve o stage e o modo de pagamentos.
- **`POST api/testing/confirm-email`:** confirma o e-mail de uma conta de teste.
  - Só existe fora de produção e com `Testing:ApiKey` configurada; senão responde 404.
  - Exige a chave no header e só aceita e-mails do domínio `Testing:EmailDomain`.
- **Supressão de e-mails:** os e-mails para o domínio de testes não são enviados fora de produção.
- **`POST api/Campaign/end/{id}`:** encerra a campanha (status 3, Encerrada). Tem a ferramenta MCP `campaign_end`
  e o botão "Encerrar campanha" no painel, porque hoje não existe forma de encerrar uma campanha pela tela.

O cluster passa a se declarar `Homologation`. Um workflow manual (`e2e.yml`) roda o teste contra o cluster.

## Technical Context

**Language/Version**: C# / .NET 8 (API e teste E2E); TypeScript / React 18 (botão de encerrar)  
**Primary Dependencies**: Microsoft.Playwright (pacote novo, só no projeto E2E) + xUnit; o resto já existe  
**Storage**: PostgreSQL. Sem migration: o status 3 (Ended) já existe em `campaigns.status`  
**Testing**:
- xUnit + Moq em `Viralt.Tests`, para o endpoint de ambiente, o atalho de confirmação, a supressão de e-mail e o
  encerramento.
- `Viralt.Mcp.Tests` cobre as rotas.
- Vitest cobre o botão.
- `Viralt.E2ETests` faz o fluxo completo.

**Target Platform**: o teste roda num runner Windows ou Linux com Chromium (Playwright). Os alvos são o docker
compose local e o cluster k8s  
**Project Type**: web (backend + frontend) + projeto de teste E2E  
**Performance Goals**: execução completa ≤ 15 min (SC-002)  
**Constraints**:
- Sem afrouxar os limites de requisições.
- Nenhum segredo no código, no relatório ou no log.
- O endpoint de teste fica inexistente em produção.
- S3 real.

**Scale/Scope**: 1 organizador, 1 marca, 1 campanha, 15 participantes e até 3 prêmios por execução

## Constitution Check

| Regra | Situação |
|---|---|
| III. Estrutura: código de cada componente na sua pasta | ✅ O E2E fica em `backend/Viralt.E2ETests` (projeto de teste do backend), o botão em `frontend/` e o workflow em `.github/workflows/` |
| IV. Agentes | ✅ `dotnet-developer`: endpoints, settings e supressão. `react-developer`: botão. `qa-developer`: testes unitários e o projeto E2E. `devops-engineer`: compose, configmap, appsettings, secrets e workflow. `analyst`: `docs/E2E.pt-BR.md` |
| II. Secrets nunca no Git ou no log | ✅ `Testing__ApiKey` vem de secret (GitHub `VIRALT_TEST_API_KEY`); o teste lê a chave e o cartão de variáveis de ambiente; o relatório mascara tudo |
| I. Skills | ✅ `dotnet-architecture` (settings, service), `k8s-deploy` (configmap e secret), `dotnet-test` (unitários) |
| V. Auth / segurança | ✅ O endpoint de teste é anônimo, mas exige a chave (comparada em tempo constante), um domínio fixo, o stage ≠ Production e o rate limit `email` |
| Regra MCP: todo endpoint novo de organizador tem ferramenta | ✅ `campaign_end`. `api/environment` e `api/testing` entram em `ToolRouteMap.Excluded` (não são do organizador) |
| Memória "um só nome por variável, sem `VIRALT_HOMOLOG_*`" | ✅ O stage é uma declaração do cluster; a chave é `VIRALT_TEST_API_KEY` (nome único) |
| Docker só no WSL | ✅ O alvo local sobe pelo WSL; o teste em si roda no Windows (Playwright nativo) |

Não há violações. A Complexity Tracking fica vazia.

## Project Structure

### Documentation (this feature)

```text
specs/020-e2e-full-flow/
├── plan.md, research.md, data-model.md, quickstart.md
├── contracts/
│   ├── api-environment-testing.md   # GET api/environment, POST api/testing/confirm-email
│   ├── api-campaign-end.md          # POST api/Campaign/end/{id} + MCP campaign_end
│   └── e2e-runner.md                # variáveis, etapas, relatório, guarda de ambiente
└── tasks.md
```

### Source Code

```text
backend/
├── Viralt.DTO/Settings/DeploymentSettings.cs        # Stage (Development|Homologation|Production, default Production)
├── Viralt.DTO/Settings/TestingSettings.cs           # ApiKey, EmailDomain (default e2e.viralt.test)
├── Viralt.DTO/Environment/EnvironmentInfo.cs        # { stage, payments }
├── Viralt.API/Controllers/EnvironmentController.cs  # GET api/environment
├── Viralt.API/Controllers/TestingController.cs      # POST api/testing/confirm-email
├── Viralt.Domain/Services/AuthService.cs            # + ConfirmEmailForTestingAsync(email)
├── Viralt.Domain/Services/(e-mail notification)     # supressão para o domínio de testes fora de produção
├── Viralt.Domain/Services/CampaignService.cs        # + End(campaignId, userId)
├── Viralt.API/Controllers/CampaignController.cs     # + POST end/{id}
├── Viralt.Mcp/Tools/CampaignTools.cs, ToolRouteMap.cs, Api/ApiRoutes.cs   # campaign_end + exclusões
├── Viralt.Tests/...                                 # unitários novos
└── Viralt.E2ETests/                                 # NOVO: xUnit + Microsoft.Playwright
    ├── E2ESettings.cs        # lê E2E__* do ambiente; Skip quando E2E__BaseUrl não existe
    ├── EnvironmentGuard.cs   # GET api/environment → recusa production / pagamentos não-sandbox
    ├── StepRunner.cs         # status, duração, captura e trace na falha, relatório JSON + Markdown
    ├── Pages/                # page objects: Auth, Checkout, Brand, CampaignBuilder, PublicCampaign, Winners, CampaignDetail
    ├── TestData.cs           # runId, 15 participantes distintos, combinações de tarefas
    └── FullFlowTests.cs      # [Fact] único com as 7 etapas em ordem
frontend/src/Pages/CampaignDetailPage (ou equivalente)/  # botão "Encerrar campanha" + confirmação na página
deploy/k8s/viralt/api-configmap.yaml                     # Deployment__Stage: Homologation, Testing__EmailDomain
.github/workflows/deploy-prod.yml                        # grava Testing__ApiKey no Secret se VIRALT_TEST_API_KEY existir
.github/workflows/e2e.yml                                # NOVO, workflow_dispatch contra o cluster; artefato com o relatório
docker-compose.yml, appsettings.*.json, .env.example     # Stage, Testing__*
docs/E2E.pt-BR.md                                        # NOVO
```

**Structure Decision**: projeto web existente (`backend/` + `frontend/`). O E2E é um projeto de teste do backend,
seguindo a constitution (testes em `backend/`, `qa-developer`). Ele entra no `Viralt.sln`, para compilar junto, mas
o pipeline de deploy não o executa, porque roda só `Viralt.Tests` e `Viralt.Mcp.Tests`. Sem `E2E__BaseUrl`, o teste
fica Skipped.

## Complexity Tracking

Nenhuma violação.
