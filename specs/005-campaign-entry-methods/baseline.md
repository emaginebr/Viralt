# Baseline e validação: feature 005

## T001: linha de base (2026-12-01, branch `005-campaign-entry-methods` a partir de `main` fda3981)

| Verificação | Resultado |
|---|---|
| `dotnet build backend/Viralt.sln` | 0 erros |
| `dotnet test backend/Viralt.Tests` | 117 aprovados, 1 ignorado (S3), 0 falhas |
| `npm run build` (frontend) | OK |
| `npm test` (frontend) | 7 arquivos, 124 testes aprovados |
| Checklist `requirements.md` | 16/16 ✓ PASS |

## T051: conferência final de build e testes

| Verificação | Antes (T001) | Depois |
|---|---|---|
| `dotnet build` | 0 erros | 0 erros |
| `dotnet test` | 117 aprovados / 1 ignorado | **209** aprovados / 1 ignorado (S3) / 0 falhas |
| `npm run build` | OK | OK |
| `npm test` | 7 arquivos / 124 testes | **13** arquivos / **186** testes |

## T052: quickstart com Docker (WSL2)

A stack foi subida com `docker compose up -d --build`, com `JWT_SECRET` efêmero e `DB_MIGRATE_ON_STARTUP=true`. As
migrations `AddUnlockAfterPoints` e `ClientEntriesOneToMany` foram aplicadas sobre o banco existente.
O seed rodou com `docker compose run --rm -e ASPNETCORE_ENVIRONMENT=Development viralt-api --seed-only`.
`/health` respondeu 200 e `/c/demo` respondeu 200.

**Participante** (campanha `demo`: T1 obrigatória 2 pts, T2 diária 1 pt, T3 liberar após 4 com 5 pts):

| Chamada | Resultado |
|---|---|
| T2 antes da obrigatória | `mandatory_pending` ✓ |
| T1 | sucesso, +2, total 2 ✓ |
| T1 de novo | `already_completed` ✓ |
| T2 | sucesso, total 3 ✓ |
| T2 de novo no mesmo dia | `already_completed_today` ✓ |
| T3 com 3 pts | `locked`, `pointsMissing: 1` ✓ |
| tarefa de outra campanha | `entry_not_found` ✓ |
| token inválido | `client_not_found` ✓ |
| corpo vazio | `invalid_request` ✓ |
| 2º participante em T1 | sucesso (sem violação de PK) ✓ |
| GraphQL público `externalEntryId` | campo inexistente no schema ✓ |

**Organizador** (JWT da conta demo):

| Chamada | Resultado |
|---|---|
| `Campaign/insert` com `isPublished: true` | 400 "precisa de ao menos um método de pontuar" ✓ |
| `Campaign/update` publicando sem tarefas | 400 ✓ |
| `CampaignEntry/insert` com `entryType: 2` | 400 "tipo de ação indisponível" ✓ |
| VisitPage sem URL | 400 "informe a URL da página" ✓ |
| obrigatória com desbloqueio | 400 ✓ |
| tarefa válida e publicar | 200, `icon: visit-page` ✓ |

A virada da diária à meia-noite local não foi testada aqui. Ela está coberta pelos testes unitários
(`EntryCompletionServiceTests` e `entryMethodState.test.ts`).
