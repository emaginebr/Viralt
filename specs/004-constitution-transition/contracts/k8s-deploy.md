# Contrato: deploy no cluster Kubernetes (`viralt`)

O deploy segue a skill `k8s-deploy`. Valores usados: `APP=viralt`, `PREFIX=VIRALT`,
`OWNER=emaginebr`, `BACKEND=backend`, `FRONTEND=frontend` e `DOMAIN=viralt.emagine.com.br`. O domínio
é provisório e configurável.

## Recursos (`deploy/k8s/viralt/`)

| Recurso | Nome | Notas |
|---|---|---|
| Namespace | `viralt` | bootstrap, feito uma vez pelo admin |
| ServiceAccount | `viralt-deployer` | Role restrito ao namespace |
| Deployment API | `viralt-api` | imagem `ghcr.io/emaginebr/viralt-api:sha-<commit>`, porta 8080, `runAsUser: 1654` |
| Deployment web | `viralt-web` | imagem `ghcr.io/emaginebr/viralt-web:sha-<commit>`, nginx, porta 80 (ou a porta não root da imagem) |
| Service | `viralt-api`, `viralt-web` | ClusterIP, porta `http` |
| ConfigMap | `viralt-api-env` | configuração não secreta (data-model §6) |
| Secret | `viralt-api-secrets` | criado pela pipeline a partir dos secrets `VIRALT_*` do GitHub. Nunca versionado |
| Ingress | `viralt` | host `__DOMAIN__`: `/api` e `/graphql` → `viralt-api`; `/` → `viralt-web`. Sem TLS, `ssl-redirect: "false"` |

## Probes

| Serviço | startup | readiness | liveness |
|---|---|---|---|
| API | TCP 8080, 5 s × 60 (cobre `Migrate()`) | HTTP `/health` (inclui o banco) | TCP 8080 |
| web | — | HTTP `/healthz` | HTTP `/healthz` |

## Pipeline (`.github/workflows/deploy-prod.yml`, substituída)

Gatilho: push em `main`.

| Job | O que faz |
|---|---|
| `test` | `dotnet test backend/Viralt.Tests` e `npm ci && npm test` em `frontend/` |
| `build` | Build e push das duas imagens no GHCR, com as tags `sha-<commit>` e `latest`. A imagem web é construída com `VITE_API_URL=""`, ou seja, mesma origem |
| `deploy` | Environment `production`: cria ou atualiza o Secret `viralt-api-secrets`, aplica `kubectl apply -k` com a imagem trocada e roda `kubectl rollout status`. Se o rollout falhar, faz `kubectl rollout undo` e imprime o diagnóstico (describe e logs) |

## Secrets do GitHub (environment `production`)

| Secret | Vira |
|---|---|
| `VIRALT_CONNECTION_STRING` | `ConnectionStrings__ViraltContext` |
| `VIRALT_JWT_SECRET` | `Jwt__Secret` |
| `VIRALT_MAILERSEND_API_TOKEN` | `MailerSend__ApiToken` |
| `VIRALT_S3_ACCESS_KEY` / `VIRALT_S3_SECRET_KEY` | `S3__AccessKey` / `S3__SecretKey` |
| `KUBECONFIG` | kubeconfig da SA `viralt-deployer`, nunca o de admin |
| `GHCR_PULL_USER` (variable) e `GHCR_PULL_TOKEN` | Secret `ghcr-pull` do namespace |

## Removidos do repositório

- O workflow SSH antigo.
- `docker-compose-prod.yml` e `.env.prod.example`.
- `nginx/`, se for exclusivo do compose de produção. Isso é verificado na implementação.

## Validação offline (sem tocar no cluster)

- `kubectl kustomize deploy/k8s/viralt` não dá erro.
- `bash -n deploy/k8s/bootstrap/make-kubeconfig.sh` não dá erro.
- `grep '__[A-Z_]*__'` não encontra nenhum placeholder restante.
- `actionlint`, se disponível, não aponta erro no workflow.
