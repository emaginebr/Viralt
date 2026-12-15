# Data Model: Testes E2E do fluxo completo

Sem tabelas nem migrations novas.

## Configuração (novas seções)

| Chave | Tipo | Default | Onde |
|---|---|---|---|
| `Deployment:Stage` | `Development` \| `Homologation` \| `Production` | `Production` (ausente/inválido) | `appsettings.Development.json` = Development; docker compose e configmap do cluster = Homologation |
| `Testing:ApiKey` | string (segredo, ≥ 32 chars) | vazio = atalho desligado | `.env` local, Secret do cluster (`VIRALT_TEST_API_KEY`) |
| `Testing:EmailDomain` | string | `e2e.viralt.test` | appsettings/configmap |

## EnvironmentInfo (resposta de `GET api/environment`)

| Campo | Valores |
|---|---|
| `stage` | `development` \| `homologation` \| `production` |
| `payments` | `disabled` (sem chave), `sandbox` (Asaas Sandbox), `production` (Asaas real) |

## Campanha: status Encerrada

O status existente é `campaigns.status = 3` (Ended). `POST api/Campaign/end/{id}` faz as seguintes transições:

- `0` Draft, `1` Scheduled, `2` Active e `4` Paused passam para `3` Ended.
- `3` Ended é idempotente: continua `3` e responde 200.
- `5` Archived é recusado com 409 `CAMPAIGN_ARCHIVED`.

Com o status 3, `EntryCompletionService.IsOpen` já devolve false, então novas participações e tarefas são recusadas
com `CAMPAIGN_CLOSED`. A página pública mostra os ganhadores.

## Execução E2E (arquivos, não banco)

- `runId`: `yyyyMMddHHmmss-xxxx`.
- **Organizador:** `org-{runId}@{EmailDomain}`.
- **Participantes:** `p{01..15}-{runId}@{EmailDomain}`.
- **Marca:** `E2E Marca {runId}`.
- **Slug da campanha:** `e2e-{runId}`.
- **Etapa:** `{ number, name, status: passed|failed|skipped, durationMs, message }`.
