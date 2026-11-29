# Implementation Plan: Resolver as pendências de transição da constitution

**Branch**: `004-constitution-transition` | **Date**: 2026-11-28 | **Spec**: [spec.md](./spec.md)
**Input**: Feature specification from `/specs/004-constitution-transition/spec.md`

## Summary

Esta feature fecha os três TODOs da seção "Transição" da constitution v4.0.1 e dois desvios
menores:

1. **AUTH-JWT (US1)**: troca o NAuth por autenticação própria conforme a skill `dotnet-auth`.
   - Entidade `User` e reset de senha por e-mail (MailerSend).
   - Limite de tentativas por IP e por conta.
   - Isolamento por dono no REST e no GraphQL admin.
   - FKs de `user_id`.
   - Uma camada única de auth no frontend, com Bearer.
   - Remoção das telas legadas do MonexUp, que dependem do NAuth e de endpoints inexistentes.
2. **Indicação (US2)**: o `?ref=` passa a usar o `referral_token` público. O `token` secreto deixa
   de valer como indicação.
3. **DEPLOY-K8S (US3)**: manifestos e pipeline da skill `k8s-deploy` (GHCR + kubectl), com ajustes
   na API (`/health`, forwarded headers, migrate no startup) e remoção do deploy SSH. O bootstrap no
   cluster só acontece com o ok do usuário.
4. **A11Y (US4)**: auditoria axe com dados reais e roteiro de teclado nas telas do painel que
   restarem.
5. **US5**: remove o francês e renomeia o pacote para `viralt`.

## Technical Context

**Language/Version**: C# / .NET 8, EF Core 9, TypeScript 5 / React 18 (Vite 6), Node 22.
**Primary Dependencies**:
- novas no backend: `Microsoft.AspNetCore.Authentication.JwtBearer` 8.x,
  `System.IdentityModel.Tokens.Jwt` 8.x, `Microsoft.Extensions.Identity.Core` 8.x (PasswordHasher)
  e `Microsoft.Extensions.Diagnostics.HealthChecks.EntityFrameworkCore`;
- removida: `NAuth` 0.5.2;
- o rate limiting usa `Microsoft.AspNetCore.RateLimiting`, nativo do .NET 8.

**Storage**: PostgreSQL, com as tabelas novas `users` e `password_reset_tokens`, FKs de `user_id` e
o índice único em `clients(campaign_id, referral_token)`.
**Testing**: xUnit + Moq (`Viralt.Tests`, pelo `qa-developer`); Vitest + Testing Library (frontend);
axe-core (acessibilidade); `kubectl kustomize` (manifestos).
**Target Platform**: cluster Kubernetes `do-nyc2-emagine-k8s` atrás do Cloudflare Tunnel. Navegadores
modernos.
**Project Type**: web application (`backend/` + `frontend/` + `deploy/k8s/`).
**Performance Goals**:
- cadastro em menos de 2 min (SC-002);
- deploy em até 15 min, rollback em menos de 5 min (SC-006).

**Constraints**:
- o JWT segue a skill (90 dias, secret de 32 bytes ou mais, sem refresh);
- nenhum secret versionado;
- alterações no cluster só com confirmação do usuário;
- o sistema não está em produção (sem migração de contas nem virada).

**Scale/Scope**:
- 7 controllers com `GetUserInSession` (16 usos), o `UserController` e o `ImageController`;
- cerca de 12 telas legadas do MonexUp a remover;
- cerca de 12 telas do painel a auditar;
- 1 pipeline e cerca de 10 manifestos.

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

Constitution v4.0.1.

| Regra | Verificação | Status |
|---|---|---|
| I. Skills Obrigatórias | O auth usa `dotnet-auth`. As entidades `User` e `PasswordResetToken` usam `dotnet-architecture`. O frontend do auth usa `react-architecture`. O deploy usa `k8s-deploy` | ✅ |
| II. Regras Gerais | Docker no WSL2, secrets só em GitHub e Secret do cluster, commits `fix:`, sessão principal sem editar código | ✅ |
| III. Estrutura | Os manifestos ficam em `deploy/k8s/`, a pipeline em `.github/workflows/` e cada componente na sua pasta | ✅ |
| IV. Agentes | `dotnet-developer` (backend), `qa-developer` (testes), `react-developer` (frontend), `ux-designer` (se precisar), `devops-engineer` (deploy, appsettings, compose, `.env.example`), `analyst` (README, docs) | ✅ |
| V. Backend: Autenticação | JWT Bearer HS256, `Jwt:Secret` de 32 bytes ou mais, `PasswordHasher`, `[Authorize]` na classe, `User.GetUserId()`, mensagem genérica de login, sem log de senha nem token | ✅ (é o objetivo) |
| V. Backend: Banco | `snake_case`, PK `{entity}_id`, FK `fk_{parent}_{child}`, Fluent API | ✅ |
| V. Backend: segurança | `/health`, forwarded headers, CORS aberto só em Development | ✅ (R9) |
| V. Backend: integrações | O e-mail de reset usa `IMailerSendAppService`. O upload usa `IImageAppService`, com prefixo `viralt/` | ✅ |
| VI. Frontend | Bearer em `localStorage`, Fetch nos serviços novos, i18n pt/en/es, componentes `ui/` | ✅ |
| VI. Acessibilidade | WCAG 2.1 AA no painel (US4) | ✅ (é o objetivo) |
| VII. Infra/Deploy | Padrão `k8s-deploy`: GHCR, SA por projeto, sem TLS no Ingress, probes e recursos do template | ✅ (é o objetivo) |
| Transição | Cada pendência entregue remove o TODO correspondente (PATCH) | tarefa |

**Resultado do gate**: aprovado, sem violações.

**Re-check pós-design**: aprovado. O contrato `auth-api.md` amplia os endpoints da skill (`PUT me`,
`change-password`, `forgot-password` e `reset-password`), mas sem criar outro esquema de auth, o
que a constitution permite. A remoção das telas legadas (R8) reduz o legado. ✅

## Project Structure

### Documentation (this feature)

```text
specs/004-constitution-transition/
├── plan.md
├── research.md          # R1–R13
├── data-model.md        # users, password_reset_tokens, FKs, referral_token, sessão, config
├── quickstart.md        # validação local, auth, indicação, US5, a11y, deploy offline e no cluster
├── contracts/
│   ├── auth-api.md
│   ├── referral.md
│   └── k8s-deploy.md
├── checklists/requirements.md
└── tasks.md             # /speckit.tasks
```

### Source Code

```text
backend/
├── Viralt.DTO/
│   ├── Settings/JwtSettings.cs                 # NOVO
│   ├── Auth/AuthDtos.cs                        # NOVO: Register/Login/Token/ChangePassword/Forgot/Reset
│   └── Users/UserInfo.cs                       # NOVO
├── Viralt.Domain/
│   ├── Models/User.cs, PasswordResetToken.cs   # NOVOS
│   └── Services/AuthService.cs, UserService.cs # NOVOS; ClientService: GetByReferralToken
├── Viralt.Infra.Interfaces/                    # ITokenService, IPasswordHasher<…>, repositórios genéricos
├── Viralt.Infra/
│   ├── Context/ViraltContext.cs                # users, password_reset_tokens, FKs, índice referral
│   ├── Migrations/<ts>_AddUsersAndReferralIndex.cs
│   ├── Repository/UserRepository.cs, PasswordResetTokenRepository.cs
│   └── AppServices/TokenService.cs             # emissão JWT
├── Viralt.Application/Startup.cs               # JWT, RateLimiter, HealthChecks, ForwardedHeaders; sem NAuth
├── Viralt.API/
│   ├── Controllers/AuthController.cs           # NOVO; UserController REMOVIDO
│   ├── Controllers/{Campaign,CampaignEntry,CampaignField,Prize,Winner,Client,Image}Controller.cs
│   ├── Extensions/ClaimsPrincipalExtensions.cs # GetUserId()
│   ├── Startup.cs                              # /health, UseForwardedHeaders, UseRateLimiter, Migrate opcional
│   └── appsettings*.json                       # Jwt, Frontend, Cors; sem NAuth (devops-engineer)
├── Viralt.GraphQL/Admin/AdminQuery.cs          # filtro por dono
└── Viralt.Tests/                               # AuthService, TokenService, isolamento, indicação

frontend/
├── package.json                                # name: viralt
├── nginx.conf                                  # /healthz, /graphql (devops-engineer)
├── public/locales/fr/                          # REMOVIDO
└── src/
    ├── Services/authService.ts, apiHelpers.ts  # Bearer, chave viralt:auth
    ├── Contexts/AuthContext.tsx, hooks/useAuth.ts
    ├── Contexts/{Auth,Network,Profile,Product,Order,Invoice,Template,User}/  # REMOVIDOS
    ├── Business/, DTO/, Infra/ (camada legada)  # REMOVIDOS no que só servia ao legado
    ├── Pages/{Network*,Product*,Order*,Invoice*,Profile*,UserSearch}Page/   # REMOVIDOS
    ├── Pages/{LoginPage,UserPage,PasswordPage,RecoveryPage,ResetPasswordPage(NOVA)}
    ├── Pages/PublicCampaignPage, Components/CampaignJoinForm  # ?ref= com referralToken
    ├── Pages/HomePage/{NetworkPart,UserPart,Pricing}.tsx      # REMOVIDOS
    ├── i18n.tsx, Components/LanguageSelect/    # pt, en, es
    └── test/                                   # auth, rotas atualizadas

deploy/k8s/                                     # NOVO (devops-engineer, skill k8s-deploy)
├── README.md
├── bootstrap/{namespace.yaml,deployer-rbac.yaml,make-kubeconfig.sh}
└── viralt/{kustomization,api-configmap,api-deployment,api-service,web-deployment,web-service,ingress}.yaml

.github/workflows/deploy-prod.yml               # substituído (GHCR + kubectl)
docker-compose-prod.yml, .env.prod.example      # REMOVIDOS
docker-compose.yml, .env.example                # Jwt__Secret no lugar de NAuth__*
.specify/memory/constitution.md                 # PATCH por pendência fechada
CLAUDE.md, README.md, frontend/README.md        # auth e deploy novos
```

**Structure Decision**: o projeto mantém o layout `backend/` + `frontend/` + `deploy/k8s/` da
constitution (III). Cada parte é editada pelo agente dono da pasta (IV).

## Ordem de execução (PRs, conforme R13)

1. **PR 1, US5 + R8** (`react-developer`): fr, nome do pacote, remoção das telas legadas, da
   Pricing e dos providers. É rápido e reduz o que precisa migrar no PR 3.
2. **PR 2, US2** (`dotnet-developer`, depois `qa-developer`, depois `react-developer`):
   `GetByReferralToken`, migration do índice, testes e link no frontend.
3. **PR 3, US1 + R9**:
   1. `dotnet-developer`: entidades, migration, auth, isolamento, GraphQL, `/health`, forwarded
      headers e migrate.
   2. `qa-developer`: testes.
   3. `devops-engineer`: appsettings, compose e `.env.example`.
   4. `react-developer`: camada de auth, telas de conta e `ResetPasswordPage`.
   5. Sessão principal: remove o TODO(AUTH-JWT).
4. **PR 4, US3** (`devops-engineer`): `deploy/k8s`, pipeline, nginx e remoção do prod SSH. A
   validação é offline. O bootstrap no cluster só acontece com o ok do usuário. Depois, a sessão
   principal remove o TODO(DEPLOY-K8S).
5. **PR 5, US4** (`react-developer`, com o `ux-designer` se precisar): seed, axe, roteiro de
   teclado, correções e `a11y.md`. Depois, a sessão principal remove o TODO(A11Y).
6. **Docs** (`analyst`): README raiz e frontend. A sessão principal cuida do CLAUDE.md, que deixa
   de falar em NAuth, Basic e deploy SSH.

## Riscos

| Risco | Mitigação |
|---|---|
| A migration apaga campanhas de teste órfãs | Quickstart §1.3 com o SQL de reatribuição. O sistema não está em produção |
| Endpoint autenticado esquecido sem checar dono | Teste de isolamento por controller e query GraphQL (SC-005). Grep por `GetUserInSession` vazio |
| Frontend com chamadas legadas restantes, como axios `HttpClient` com Basic | Remover a camada legada inteira no PR 1 e no PR 3. Grep por `Basic ` e `login-with-metamask` vazio |
| Bootstrap mexe no cluster compartilhado | Só com o ok explícito do usuário, com a SA restrita ao namespace (skill §5) |
| Banco do cluster não provisionado | Pré-requisito operacional no quickstart §7. A pipeline falha cedo em `/health` |
| e-mail de reset em dev sem MailerSend configurado | O serviço lança exceção clara (feature 002). Nos testes, o `IMailerSendAppService` é mockado |

## Complexity Tracking

Nenhuma violação da constitution a justificar.
