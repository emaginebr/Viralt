# Implementation Plan: Upload de imagens em todos os campos de imagem e fundo da campanha

**Branch**: `007-image-upload` | **Date**: 2026-12-06 | **Spec**: [spec.md](./spec.md)
**Input**: Feature specification from `specs/007-image-upload/spec.md`

## Summary

Os campos de imagem do construtor (logo, imagem dos prêmios e, agora, capa e fundo) passam a
aceitar **só envio de arquivo**:

- o arquivo vai pela API para o S3;
- o serviço `ImageAppService` atual evolui conforme a skill `dotnet-s3`;
- o banco guarda a **chave relativa**, e a leitura devolve a URL resolvida (`*Url`);
- links legados continuam exibidos.

A página da campanha ganha **imagem de fundo**:

- modo escolhido pelo organizador: cobrir, mosaico ou fixa;
- camada com 4 intensidades;
- conteúdo sempre sobre superfícies sólidas, para manter o AA.

A **capa** passa a ser editável e alimenta o `og:image`. O upload valida o arquivo pela assinatura,
até 5 MB, nos formatos JPG, PNG, GIF e WEBP. Ao trocar ou remover uma imagem, o arquivo anterior é
apagado do bucket, e o organizador só pode referenciar arquivos próprios.

## Technical Context

**Language/Version**: C# / .NET 8 (backend); TypeScript 5 / React 18 (frontend).
**Primary Dependencies**:
- Backend:
  - `AWSSDK.S3` 3.7 (já instalado), seguindo a skill `dotnet-s3`;
  - EF Core 9 / Npgsql;
  - FluentValidation;
  - HotChocolate (type extensions para os `*Url`).
- Frontend:
  - Vite 6, Tailwind 4, Radix e i18next;
  - `XMLHttpRequest` para o progresso do envio.

**Storage**:
- PostgreSQL: 2 colunas novas em `campaigns` (`bg_image_mode`, `bg_overlay`); as colunas de
  imagem passam a guardar a chave.
- S3: bucket `emagine`, prefixo `viralt/`, subpasta `campaigns/{userId}/`.

**Testing**: xUnit + Moq (`Viralt.Tests`); Vitest; harness axe e layout do scratchpad.
**Target Platform**: API no Linux (container) e SPA em nginx; cluster k8s.
**Project Type**: web (backend + frontend).
**Performance Goals**: envio de 2 MB concluído e exibido em até 5 s em banda larga (SC-003).
**Constraints**:
- 5 MB por imagem;
- WCAG 2.1 AA em qualquer combinação de fundo;
- sem rolagem horizontal de 320 a 1920 px;
- secrets S3 só em `.env` e secrets do cluster;
- i18n pt, en e es.

**Scale/Scope**:
- 4 campos de imagem (logo, capa, fundo e prêmio × N);
- 1 endpoint novo;
- 1 componente `ui` novo;
- 3 telas de exibição: página pública, widget e preview.

Não há NEEDS CLARIFICATION: as três dúvidas foram resolvidas na spec, e as decisões técnicas estão
em `research.md` (R1–R12).

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| Princípio | Verificação | Status |
|---|---|---|
| I. Skills | `dotnet-architecture` (enum, migration, serviços), `dotnet-s3` (pedida: armazenamento), `dotnet-graphql` (type extensions), `dotnet-fluent-validation`, `dotnet-test` (qa); `react-architecture` não se aplica (sem entidade nova; o `imageService` já existe) | ✅ |
| II. Regras gerais | sem secrets versionados; commits `fix:` só quando pedidos; a sessão principal edita só `specs/` e `CLAUDE.md` e delega o resto | ✅ |
| III. Estrutura | backend em `backend/`, frontend em `frontend/`, design em `docs/design/` | ✅ |
| IV. Agentes | `ux-designer` (D1–D5) → gate → `dotnet-developer` (API) e `react-developer` (UI) → `qa-developer` (xUnit) → `analyst` (docs) | ✅ |
| V. Backend | Clean Architecture; `IImageAppService`/`ImageAppService` **mantidos** (nomes da tabela de integrações), evoluídos internamente pela skill; chaves `S3__*` da constitution mantidas; S3 ausente falha no primeiro uso; DB `snake_case` | ✅ |
| VI. Frontend | tokens, sem cor ad hoc, componentes `ui/`, i18n nos 3 idiomas, WCAG AA | ✅ |
| VII. Deploy | sem infra nova; o configmap já tem as chaves S3; os secrets `VIRALT_S3_*` já existem na pipeline | ✅ |
| Transição | não amplia legado; o avatar passa a usar o serviço evoluído | ✅ |

**Pós-design**: sem violações. O nome das variáveis locais (`VIRALT_S3_*`, R10) alinha o
`docker-compose` com a pipeline e mantém o fallback, então não precisa de emenda.

## Project Structure

### Documentation (this feature)

```text
specs/007-image-upload/
├── spec.md · plan.md · research.md (R1–R12) · data-model.md · quickstart.md
├── contracts/image-api.md        # endpoint, IImageAppService, regras de chave, campos *Url
├── contracts/frontend-ui.md      # imageService, ImageUpload, construtor, página da campanha
├── contracts/design-handoff.md   # D1–D5 do ux-designer
├── checklists/requirements.md
└── tasks.md                      # /speckit.tasks
```

### Source Code (repository root)

```text
backend/
├── Viralt.DTO/Campaign/{CampaignInfo,PrizeInfo}.cs          # BgImageMode, BgOverlay, *Url
├── Viralt.DTO/Campaign/BgImageMode.cs, BgOverlay.cs           # enums novos
├── Viralt.DTO/Storage/ImageUploadResult.cs, S3StorageException.cs
├── Viralt.DTO/Settings/S3Setting.cs                           # Validate() (skill), sem renomear chaves
├── Viralt.Infra.Interfaces/AppServices/IImageAppService.cs    # UploadAsync, DeleteAsync, GetImageUrl
├── Viralt.Infra/AppServices/ImageAppService.cs                # assinatura, chave, path traversal, checksum
├── Viralt.Infra/Context/ViraltContext.cs + Migrations/*AddCampaignBackgroundOptions*
├── Viralt.Domain/Models/Campaign.cs                           # BgImageMode, BgOverlay
├── Viralt.Domain/Services/{CampaignService,PrizeService}.cs   # regras de imagem e limpeza
├── Viralt.Domain/Services/CampaignImageRules.cs               # novo
├── Viralt.Domain/Validators/*                                 # enums
├── Viralt.API/Controllers/ImageController.cs                  # POST campaign
├── Viralt.GraphQL/Types/*                                     # *Url via type extensions
├── Viralt.Application/Startup.cs                              # checksum WHEN_REQUIRED
└── Viralt.Tests/**                                            # qa-developer
docker-compose.yml, .env.example                               # VIRALT_S3_* com fallback

frontend/
├── src/Services/imageService.ts                               # uploadCampaignImage (XHR)
├── src/Components/ui/ImageUpload.tsx (+ index.ts)             # novo
├── src/Pages/CampaignBuilderPage/{index.tsx,formState.ts}
├── src/Pages/CampaignBuilderPage/steps/{AppearanceStep,PrizesStep,ReviewStep}.tsx
├── src/Components/{CampaignPageView,CampaignPreview,PrizeCard}/…
├── src/Pages/{PublicCampaignPage,WidgetPage}/index.tsx
├── src/Services/{campaignService,publicService,campaignPreviewModel}.ts, src/types/campaign.ts, prize.ts
├── public/locales/{pt,en,es}/translation.json
└── src/test/*                                                 # novos testes

docs/design/components.md, tokens.md, mockups/{builder,public-campaign}.html   # ux-designer
docs/ (doc de imagens, se o analyst julgar necessário) e README                 # analyst
```

**Structure Decision**: web app; mudam `backend/`, `frontend/`, `docs/design/` e o
`docker-compose.yml`/`.env.example` na raiz.

## Ordem de execução (por agente)

1. **`ux-designer`** entrega os itens D1–D5 (`contracts/design-handoff.md`).
2. **Sessão principal** faz o gate: contraste de pior caso do fundo e mockups a 1366 e a 375 px.
3. **`dotnet-developer`** (pode rodar em paralelo ao passo 2):
   1. serviço S3 evoluído e enums;
   2. migration;
   3. regras de imagem e limpeza;
   4. endpoint;
   5. campos `*Url` no REST e no GraphQL;
   6. `docker-compose`.
4. **`qa-developer`** escreve os testes xUnit do contrato `image-api.md`.
5. **`react-developer`** implementa, nesta ordem:
   1. `imageService`;
   2. `ImageUpload`;
   3. construtor;
   4. página da campanha (fundo, capa, `og:image`);
   5. revisão;
   6. i18n;
   7. testes Vitest.

   O `npm` roda na sessão principal.
6. **Sessão principal** roda o quickstart (MinIO local no scratchpad, axe, layout, grep) e registra
   o resultado em `validation.md`.
7. **`analyst`** atualiza o README e o `CLAUDE.md`: a regra de chave versus URL e o endpoint novo.

## Complexity Tracking

Sem violações da constitution.
