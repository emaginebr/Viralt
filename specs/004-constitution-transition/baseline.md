# Baseline — feature 004 (2026-11-28)

## T001 — inventário

### NAuth / GetUserInSession (backend)
```
      8 backend/Viralt.API/Controllers/CampaignController.cs
      7 backend/Viralt.API/Controllers/CampaignEntryController.cs
      6 backend/Viralt.API/Controllers/CampaignFieldController.cs
      4 backend/Viralt.API/Controllers/ImageController.cs
      6 backend/Viralt.API/Controllers/PrizeController.cs
      8 backend/Viralt.API/Controllers/UserController.cs
      1 backend/Viralt.API/Viralt.API.csproj
      1 backend/Viralt.API/appsettings.Docker.json
      1 backend/Viralt.API/appsettings.Production.json
      1 backend/Viralt.API/appsettings.json
      7 backend/Viralt.Application/Startup.cs
      1 backend/Viralt.Application/Viralt.Application.csproj
```

### login-with-metamask / Basic (frontend/src)
```
frontend/src/Business/Impl/AuthBusiness.tsx
frontend/src/Infra/Impl/HttpClient.tsx
frontend/src/Pages/CampaignBuilderPage/index.tsx
frontend/src/Services/apiHelpers.ts
```

### monexup (frontend)
```
frontend/.env
frontend/.env.production
frontend/capacitor.config.json
frontend/package-lock.json
frontend/package.json
frontend/public/locales/en/translation.json
frontend/public/locales/es/translation.json
frontend/public/locales/fr/translation.json
frontend/public/locales/pt/translation.json
```

### Rotas (App.tsx)
```
path="/" path="campaigns" path="new" path=":campaignId" path=":campaignId/edit" path=":campaignId/participants" path=":campaignId/submissions" path=":campaignId/winners" path="network" path="search" path="account" path="login" path="edit-account" path="new-account" path="recovery-password" path="change-password" path="admin" path="dashboard" path="network" path="teams" path="teams" path=":pageNum" path="orders" path="invoices" path="products" path="new" path=":productId" path="team-structure" path="new" path=":profileId" path="c/:slug" path="widget/:slug" path="*" 
```

Observação: `frontend/.env` e `.env.production` (valores reais, não lidos) contêm a string monexup — provavelmente VITE_PROJECT_NAME/VITE_WEBSITE_NAME; ajuste manual pelo usuário.

## T002 — build/testes

| Verificação | Resultado |
|---|---|
| dotnet build Viralt.sln | 0 avisos, 0 erros |
| dotnet test Viralt.Tests | 32 aprovados, 1 ignorado (S3Integration) |
| npm run build | OK |
| npm test | 52 aprovados |

## Phase 2 + US5 (T003–T007, T046–T048)

- 114 arquivos e pastas legados removidos: telas, contexts, services, business e DTOs do MonexUp, o locale `fr` e `flags/fr.svg`.
- `react-quill`, `quill` e `react-moment` foram desinstalados porque ficaram sem uso.
- `npm run build`: OK. `npm test`: 56 aprovados. Inclui as rotas legadas caindo no 404 e o i18n com `fr` caindo em pt.
- `grep -ri monexup frontend`: só `frontend/.env` e `frontend/.env.production`. São arquivos reais que a sessão não lê nem edita, e a troca é manual, pelo usuário.

## T038 — imagens da API e do web, `/health` e `/healthz` (WSL2, Docker 29.0.4)

| Teste | Resultado |
|---|---|
| `docker build backend` | OK, 0 avisos e 0 erros |
| Execução como não root | `uid=1654(app)`, em Production, na porta 8080 |
| Banco vazio com `Database__MigrateOnStartup=true` | 7 migrations aplicadas (até `AddUsers`) e 20 tabelas |
| `GET /health` | 200. Com o banco parado, 503 com o container de pé, e volta a 200 quando o banco volta |
| `POST /api/auth/register` | 200 (`expiresAt` em +90 dias). E-mail repetido dá 409 |
| `GET /api/auth/me` com Bearer / sem token | 200 / 401 |
| `kubectl kustomize deploy/k8s/viralt` | OK |
| `bash -n` e busca de placeholders | OK |
| Imagem web (`docker build --build-arg VITE_API_URL= frontend`) | OK (`vite build` OK). Roda como `uid=101(nginx)` na porta 8080. `GET /healthz` 200 (`ok`); `/` e o deep link `/campaigns/1` 200 com o `index.html`; `/locales/pt/translation.json` 200 (`application/json`). Na stack local (web + API + postgres descartável numa rede comum), `POST /api/auth/register` e `POST /graphql` passam pelo proxy do nginx com 200. Correção feita no caminho: o nginx abortava no startup sem a API (`host not found in upstream "viralt-api"`); agora o upstream é resolvido na requisição (template + `NGINX_ENTRYPOINT_LOCAL_RESOLVERS`), e sem a API só `/api` e `/graphql` dão 502 |

## US1 + US2 (T008–T032)

- Backend: `dotnet build` com 0 erros. `dotnet test`: 117 aprovados, 1 ignorado (S3).
  - Os testes cobrem auth, token, isolamento por dono e indicação, mais a correção das datas UTC.
  - O `dotnet-developer` fez um teste de ponta a ponta com PostgreSQL descartável: REST/GraphQL com 404 ou lista vazia para outro dono, lockout, reset de uso único e 429 na 11ª requisição.
- Frontend: build OK, `npm test` com 100 aprovados. A camada legada foi removida (Business, DTO, Infra, Contexts Auth/User/Image, ServiceFactory) e `axios` e `moment` foram desinstalados.
- Greps: `NAuth|IUserClient|GetUserInSession` no backend volta vazio. `login-with-metamask|Basic ` no frontend só aparece em `apiHelpers.ts:49`, na remoção da chave legada.
- Constitution 4.0.1 → 4.0.2: TODO(AUTH-JWT) removido.
- Divergências conhecidas e não bloqueantes:
  - a foto do organizador não é persistida, porque `/me` não tem campo de imagem;
  - `ContestUpload` não é usado e chama `api/Submission/upload`, que não existe;
  - `Public/register` responde 200 com `sucesso:false` nos erros, comportamento que já existia;
  - o 429 vem sem corpo.

## Conferência final (T051)

| Critério | Resultado |
|---|---|
| SC-001: toda campanha tem dono próprio | FKs `fk_user_*` criadas. A migration `AddUsers` apaga os registros órfãos antes delas |
| SC-002: cadastro em menos de 2 min e reset em menos de 5 min | Fluxos testados de ponta a ponta (cadastro → painel; forgot → link → reset). O envio real pelo MailerSend não foi testado |
| SC-003: zero NAuth | Greps vazios no backend e no frontend. Sobrou só um comentário e a remoção da chave legada em `apiHelpers.ts` |
| SC-004: o código público não dá acesso | Testes `PublicControllerTests` e `PublicQueryTests` |
| SC-005: isolamento por dono | `OwnershipTests` mais um teste de ponta a ponta REST/GraphQL (404 ou lista vazia) |
| SC-006: deploy em até 15 min e rollback em menos de 5 min | Pipeline e manifestos prontos e validados offline. **Pendente**: o bootstrap no cluster (T039) depende do ok do usuário |
| SC-007: primeiro deploy com banco vazio | Imagens validadas no WSL2: migrations no startup, `/health` 200 e `/healthz` 200 |
| SC-008: painel AA | 0 violações em 16 telas × 2 larguras, e o roteiro de teclado foi concluído (`a11y.md`) |
| SC-009: 3 idiomas e nada de MonexUp | `locales/{pt,en,es}`. MonexUp só aparece em `frontend/.env*` reais, que o usuário ajusta à mão |
| SC-010: TODOs da Transição | AUTH-JWT e A11Y removidos (constitution 4.0.3). DEPLOY-K8S fica até o bootstrap (T039) |

Testes finais: backend com 117 aprovados e 1 ignorado (S3); frontend com 124 aprovados. Os dois builds passam.

### Problemas encontrados e não resolvidos (fora do escopo)

- `Campaign.TotalEntries`/`TotalParticipants` não são atualizados pelos fluxos públicos. A lista de campanhas, `/c/:slug` e o widget mostram contadores desatualizados; o dashboard e o detalhe já usam `campaignAnalytics`. Correção sugerida no backend: manter os contadores no `register`/`complete-entry`/indicação, ou expor números em lote.
- `ExternalController` (`verify-entry`/`bulk-verify`) soma `EntriesEarned` de novo, depois do `complete-entry`, e conta inscrições em dobro. O comportamento já existia antes desta feature.
- `ContestUpload` não é usado e chama `api/Submission/upload`, que não existe.
- A foto do organizador não é persistida, porque `/me` não tem campo de imagem.
- O `.pfx` do MonexUp e a senha dele continuam no histórico do Git. Revogar o certificado, se ainda for válido.
