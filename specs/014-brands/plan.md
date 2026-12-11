# Implementation Plan: Marcas (brands)

**Branch**: `014-brands` | **Date**: 2026-12-10 | **Spec**: [spec.md](./spec.md)
**Input**: Feature specification from `/specs/014-brands/spec.md`

## Summary

A marca vira a unidade de identidade e de limite da conta. A tabela `brands` existente (sem uso hoje)
é ampliada com site, e-mail de contato e perfis sociais (`brand_profiles`, um por rede + links
extras). Cada conta pode ter até `Brands:MaxPerUser` marcas (padrão 10); campanhas são ilimitadas,
mas toda campanha nova pertence a uma marca do dono e herda logo, site, e-mail e perfis dela. Tarefas
de rede social usam o perfil da marca (`use_brand_profile`, resolvido na leitura) ou um link de
conteúdo que precisa pertencer à marca. O painel ganha o item "Marcas" (lista + cadastro), o
construtor ganha o seletor de marca e perde o logo; o MCP ganha 5 tools. Uma migration cria a marca de
cada conta com campanhas sem mudar nenhuma página pública.

## Technical Context

**Language/Version**: C# / .NET 8 (API, MCP); TypeScript / React 18 (painel)
**Primary Dependencies**: ASP.NET Core 8, EF Core 9, FluentValidation, HotChocolate,
`ModelContextProtocol.AspNetCore` (existentes); Vite 6, Tailwind 4, Radix, i18next (existentes). Nada novo.
**Storage**: PostgreSQL — `brands` ampliada, nova `brand_profiles`, `campaign_entries.use_brand_profile`;
S3 real (logo da marca, mesmo prefixo `campaigns/{userId}/`)
**Testing**: xUnit + Moq (`Viralt.Tests`, `Viralt.Mcp.Tests`), Vitest
**Target Platform**: containers Linux (WSL2 local; cluster k8s `viralt`)
**Project Type**: web service + MCP + web app
**Performance Goals**: leitura pública com marca em 1 consulta extra no máximo (projeção GraphQL);
sem regressão perceptível na página pública
**Constraints**: nenhuma página pública muda após a migração (SC-004); isolamento por dono em todos os
canais; `RouteCoverageTests` exige tool para cada endpoint novo
**Scale/Scope**: 6 endpoints novos, 6 alterados, 1 tabela nova + 2 alteradas, 5 tools MCP, 2 telas
novas (lista e formulário de marca), alterações no construtor (passos básico, aparência, tarefas) e na
página pública/widget, 4 modelos de e-mail

## Estado atual (levantado no código)

- `Brand`/`BrandService`/`BrandRepository` existem e estão no DI, mas sem controller, tela ou tool;
  o service não confere dono nem valida. `campaigns.brand_id` nullable com FK `fk_brand_campaign`;
  `CampaignService.EnsureBrandOwned` já devolve `BRAND_NOT_FOUND`. Frontend envia `brandId: null`.
- A campanha não tem redes/site/e-mail; as redes vivem no `target_url` de cada tarefa (35 `LinkTypes`,
  Instagram 2/52–57). Logo em `campaigns.logo_image`.
- `CampaignPublicType` provavelmente expõe a navegação `Brand` inteira (userId, customDomain).
- E-mails de participante usam só `campaignTitle`; remetente fixo da configuração; `MailerInfo` sem
  `reply_to`.
- MCP: 42 tools fixadas por `ContractTools`/`RouteCoverageTests`.
- Última migration: `20261209222941_PersonalAccessTokens`.

## Constitution Check

| Princípio | Situação |
|---|---|
| I. Skills obrigatórias | `dotnet-architecture` (Brand ampliada, `BrandProfile`, DTOs, repositórios, migration, DI), `dotnet-fluent-validation` (`BrandValidator`, regras novas em `CampaignEntryValidator`), `react-architecture` (types/service/context/hook/provider de marca), `dotnet-test` via `qa-developer`, `dotnet-mailersend` (reply_to), `dotnet-s3` (logo pelo `IImageAppService` existente). Sem mudança de auth (`dotnet-auth`) nem de deploy além de uma variável opcional. ✅ |
| II. Regras gerais | Sem secrets novos (`Brands__MaxPerUser` é config comum); sessão principal só edita `specs/`/`CLAUDE.md`; commits `fix:`. ✅ |
| III. Estrutura | Backend em `backend/`, telas em `frontend/`, design em `docs/design/`, docs em `docs/`; DTO ↔ types em camelCase iguais. ✅ |
| IV. Agentes | `ux-designer` (`docs/design/brands.md`: lista, formulário, seletor no construtor, campo de tarefa perfil × link, marca na página pública) → `dotnet-developer` (API, GraphQL, MCP, migration, e-mails) → `react-developer` → `qa-developer` → `devops-engineer` (`Brands__MaxPerUser` no configmap/compose/.env.example, deploy) → `analyst` (docs). ✅ |
| V. Backend | snake_case, PK identity, FKs `ClientSetNull`, `timestamp without time zone`; `[Authorize]` no `BrandController`; dono por `User.GetUserId()`; e-mail/S3 pelos AppServices. ✅ |
| VI. Frontend | Vite/Tailwind, componentes de `Components/ui/`, Context API, i18n pt/en/es, WCAG AA (seletor com label, erros com `aria-describedby`). ✅ |
| VII. Deploy | Sem mudança de manifesto além da variável opcional; migration aplicada por `MigrateOnStartup`. ✅ |

Sem violações → Complexity Tracking vazio. Re-check pós-design: ✅ (data-model e contratos seguem as
convenções; a única exceção de banco — índice único parcial — é suportada pelo PostgreSQL e pela
Fluent API com `HasFilter`).

## Project Structure

### Documentation (this feature)

```text
specs/014-brands/
├── plan.md
├── research.md          # R1–R11
├── data-model.md
├── quickstart.md
├── contracts/
│   ├── api-brands.md
│   ├── graphql-public.md
│   └── mcp-tools.md
└── tasks.md             # /speckit.tasks
```

### Source Code (repository root)

```text
backend/
├── Viralt.DTO/Brand/                 # BrandInfo, BrandSaveInfo, BrandProfileInfo, BrandListResult,
│                                     # BrandNetwork, BrandNetworks, BrandCodes (mover BrandInfo de Campaign/)
├── Viralt.DTO/Settings/BrandSettings.cs
├── Viralt.Domain/Models/Brand.cs, BrandProfile.cs
├── Viralt.Domain/Services/BrandService.cs           # dono, limite, perfis, exclusão protegida
├── Viralt.Domain/Services/BrandUrlRules.cs          # pertence-à-marca (R3), normalização
├── Viralt.Domain/Validators/BrandValidator.cs, CampaignEntryValidator.cs
├── Viralt.Domain/Services/CampaignService.cs        # BRAND_REQUIRED, troca de marca
├── Viralt.Domain/Services/CampaignEntryService.cs   # use_brand_profile, resolução de targetUrl
├── Viralt.Domain/Services/EmailNotificationService.cs  # brandName, from name, reply_to
├── Viralt.Infra/Context/ViraltContext.cs + Migrations/<ts>_Brands.cs
├── Viralt.Infra/Repository/BrandRepository.cs, BrandProfileRepository.cs, CampaignRepository.cs (IsImageReferenced)
├── Viralt.Infra/AppServices/MailerSendAppService.cs # reply_to
├── Viralt.Infra/EmailTemplates/{pt,en,es}/participant-*.html|txt, friend-invite, winner-notification
├── Viralt.API/Controllers/BrandController.cs
├── Viralt.GraphQL/Public/Types/BrandPublicType.cs, CampaignPublicType.cs, entry targetUrl
├── Viralt.Mcp/Tools/BrandTools.cs, ToolRouteMap.cs, ToolInputs.cs, Api/ApiRoutes.cs, CampaignTools/EntryTools
└── Viralt.Tests/, Viralt.Mcp.Tests/

frontend/src/
├── types/brand.ts, Services/brandService.ts, Contexts/BrandContext.tsx, hooks/useBrand.ts
├── Pages/BrandListPage/, Pages/BrandFormPage/          # /brands, /brands/new, /brands/:id
├── Components/Header.tsx (PANEL_NAV "Marcas"), App.tsx (rotas + BrandProvider)
├── Pages/CampaignBuilderPage/steps/BasicStep (seletor), AppearanceStep (logo da marca), EntryKindFields/InstagramFields (perfil × link)
├── Services/campaignPreviewModel.ts, entryActionCatalog.ts, entryMethodValidation.ts
├── Components/CampaignPageView/ (marca: logo, site, perfis), WidgetPage
└── public/locales/{pt,en,es}/translation.json

docs/design/brands.md (ux-designer) · docs/MARCAS.pt-BR.md, docs/MCP.pt-BR.md, docs/EMAILS.pt-BR.md,
docs/METODOS_DE_PONTUAR.pt-BR.md, README.md (analyst) · CLAUDE.md (sessão principal)
deploy/k8s/viralt/configmap (Brands__MaxPerUser), docker-compose.yml, .env.example (devops-engineer)
```

**Structure Decision**: componentes existentes `backend/` + `frontend/`; nenhum projeto novo.

## Ordem de entrega

1. Design (`ux-designer`) em paralelo com o backend de dados (migration, Brand CRUD, limite).
2. Backend: campanha ↔ marca, regras de tarefa, leitura pública, e-mails, MCP.
3. Frontend: marcas (menu, lista, formulário) → construtor → página pública/widget.
4. Testes (`qa-developer`), docs (`analyst`), config/deploy (`devops-engineer`).

## Complexity Tracking

Sem violações.
