# Tasks: Upload de imagens em todos os campos de imagem e fundo da campanha

**Input**: documentos de design em `specs/007-image-upload/` (plan, spec, research R1–R12,
data-model, contracts/image-api.md, contracts/frontend-ui.md, contracts/design-handoff.md,
quickstart).

**Tests**: os contratos pedem testes xUnit (backend) e Vitest (frontend), então eles entram nas
fases.

**Agentes** (constitution IV): cada tarefa traz o agente responsável.

| Marca | Agente | Pode alterar |
|---|---|---|
| `[UX]` | `ux-designer` | `docs/design/` |
| `[DOTNET]` | `dotnet-developer` | `backend/`, `docker-compose.yml` e `.env.example` |
| `[QA]` | `qa-developer` | `backend/Viralt.Tests` |
| `[REACT]` | `react-developer` | `frontend/` |
| `[ANALYST]` | `analyst` | `docs/` e README |
| `[MAIN]` | sessão principal | `specs/` e `CLAUDE.md`; roda npm, dotnet, Docker e as validações |

## Format: `[ID] [P?] [Story] [Agente] Descrição`

---

## Phase 1: Setup

- [X] T001 [DOTNET] Em `docker-compose.yml`, trocar `S3__AccessKey: ${S3_ACCESS_KEY}` por
  `${VIRALT_S3_ACCESS_KEY:-${S3_ACCESS_KEY}}` e `S3__SecretKey` por
  `${VIRALT_S3_SECRET_KEY:-${S3_SECRET_KEY}}`. Em `.env.example`, renomear as variáveis para
  `VIRALT_S3_ACCESS_KEY` e `VIRALT_S3_SECRET_KEY`, com um comentário de que o nome antigo ainda
  funciona (research R10). Não tocar no `.env` real.
- [X] T002 [P] [MAIN] Preparar no scratchpad um S3 de teste: `docker-compose.override.yml` com MinIO
  (`minio/minio`, bucket `emagine` com leitura pública em `viralt/*`) e variáveis exportadas só no
  script de subida. Nada vai para o repositório (quickstart §1).

---

## Phase 2: Foundational (bloqueia todas as histórias)

**Objetivo**: serviço de armazenamento evoluído, regras de chave, URL resolvida na leitura, design
do componente e componente base de envio.

### Design

- [X] T003 [UX] Entregar os itens D1 (especificação do `ImageUpload`) e D5 (textos pt) em
  `docs/design/components.md`:
  - estados vazio, arrastando, enviando, com imagem, erro e desabilitado;
  - proporções por uso;
  - foco visível e alvos de pelo menos 44 px;
  - anúncios `aria-live`;
  - nenhum campo de URL.

  Seguir `contracts/design-handoff.md`.
- [X] T004 [UX] Entregar os itens D2–D4, conforme `contracts/design-handoff.md`:
  - **D2**: opacidades da camada (None, Light, Medium, Strong) nos tons claro e escuro; regras dos
    modos Cover, Tile e Fixed, com a queda para `scroll` no toque; tabela de contraste AA de pior
    caso, com o conteúdo sobre superfície sólida. Fica em `docs/design/tokens.md` e
    `docs/design/components.md`, e em `docs/design/theme.css` se for preciso um token novo.
  - **D3**: passo Aparência com logo, capa, fundo, modo e camada, no mockup
    `docs/design/mockups/builder.html`.
  - **D4**: página pública com fundo (Cover/Strong e Tile/None, tons claro e escuro), no mockup
    `docs/design/mockups/public-campaign.html`.
- [X] T005 [MAIN] Gate de design. Revisar os itens D1–D5:
  - contraste de pior caso;
  - mockups a 1366 e a 375 px;
  - ausência de campo de URL.

  Aprovar ou devolver ao `ux-designer`. Registrar a decisão em `specs/007-image-upload/validation.md`.

### Backend: armazenamento (skill `dotnet-s3`, research R1, R5–R7)

- [X] T006 [P] [DOTNET] Criar os DTOs de armazenamento:
  - `backend/Viralt.DTO/Storage/ImageUploadResult.cs` (`Key`, `ContentType`, `Size`);
  - `backend/Viralt.DTO/Storage/S3StorageException.cs` (`StatusCode`, `ErrorCode`, `IsTransient`);
  - `backend/Viralt.DTO/Storage/InvalidImageException.cs`.

  Em `backend/Viralt.DTO/Settings/S3Setting.cs`, adicionar `Validate()` conforme a skill, sem
  renomear as chaves `Prefix` e `PublicBaseUrl`.
- [X] T007 [DOTNET] Evoluir `backend/Viralt.Infra.Interfaces/AppServices/IImageAppService.cs` para o
  contrato de `contracts/image-api.md`:
  - `UploadAsync(Stream, subFolder, ct)`;
  - `DeleteAsync(key, ct)`;
  - `GetImageUrl(keyOrLegacyUrl)`;
  - `UploadFile`, legado do avatar.
- [X] T008 [DOTNET] Reimplementar `backend/Viralt.Infra/AppServices/ImageAppService.cs`, depende da
  T006 e da T007:
  - **Detecção do tipo** pela assinatura: JPEG, PNG, GIF87a/89a e RIFF/WEBP. Qualquer outro tipo
    lança `InvalidImageException`.
  - **Chave**: `{subFolder}/{guid:N}.{ext}`, com a extensão do tipo detectado. Recusar `..`, `\` e
    barra inicial, e conferir que `Prefix + key` continua no prefixo.
  - **Gravação**: `PutObject` com o `Content-Type` detectado.
  - **Exclusão**: `DeleteAsync` idempotente.
  - **URL**: `GetImageUrl` com chave → URL; `http(s)` → o próprio valor; vazio → `""`.
  - **Erros**: os do SDK viram `S3StorageException`.
  - **Avatar**: o `UploadFile` passa a usar o `UploadAsync`, com a subpasta `users/{...}` ou a atual.
- [X] T009 [DOTNET] Em `backend/Viralt.Application/Startup.cs` (`CreateS3Client`), configurar
  `RequestChecksumCalculation` e `ResponseChecksumValidation` como `WHEN_REQUIRED`, se a versão do
  SDK suportar, para compatibilidade com MinIO e Spaces. Chamar `S3Setting.Validate()` no primeiro
  uso, com mensagem clara, e não na subida.
- [X] T010 [DOTNET] Criar `backend/Viralt.Domain/Services/CampaignImageRules.cs`, com
  `IsPlatformKey`, `IsOwnedBy(value, userId)` e `ValidateIncoming(newValue, currentValue, userId)`.
  Deve cobrir todas as linhas do data-model §4, com o formato de chave
  `campaigns/{userId}/{32 hex}.{jpg|png|gif|webp}`.

### Backend: URL resolvida na leitura (research R3)

- [X] T011 [DOTNET] Adicionar os campos calculados:
  - `LogoImageUrl`, `TopImageUrl` e `BgImageUrl` em `backend/Viralt.DTO/Campaign/CampaignInfo.cs`;
  - `ImageUrl` em `PrizeInfo` (`backend/Viralt.DTO/Campaign/PrizeInfo.cs`).

  Preencher esses campos nos `MapToDto` de `CampaignService` e `PrizeService` e nas respostas do
  `PublicController`, usando `IImageAppService.GetImageUrl`.
- [X] T012 [DOTNET] Expor no GraphQL, via type extensions (skill `dotnet-graphql`), os campos
  `logoImageUrl`, `topImageUrl` e `bgImageUrl` da campanha e o `imageUrl` do prêmio, nos schemas
  Admin e Public:
  - `backend/Viralt.GraphQL/Public/Types/CampaignPublicType.cs`;
  - `backend/Viralt.GraphQL/Public/Types/PrizePublicType.cs`;
  - type extension equivalente em `backend/Viralt.GraphQL/Admin/Types/`, criando o arquivo se não
    existir;
  - `backend/Viralt.GraphQL/Types/PrizeType.cs`.

### Testes do backend (base)

- [X] T013 [P] [QA] Testes de `ImageAppService` em
  `backend/Viralt.Tests/Infra/AppServices/ImageAppServiceTests.cs`, com o `IAmazonS3` em mock:
  - os 4 formatos aceitos;
  - recusa de SVG, PDF e de um `.png` falso;
  - montagem da chave e da URL (com e sem `PublicBaseUrl`);
  - legado `http(s)` passando inalterado;
  - path traversal recusado;
  - `DeleteAsync` idempotente;
  - erro do SDK virando `S3StorageException`.
- [X] T014 [P] [QA] Testes de `CampaignImageRules` em
  `backend/Viralt.Tests/Domain/Services/CampaignImageRulesTests.cs`, cobrindo cada linha do
  data-model §4.
- [X] T015 [MAIN] Rodar `dotnet build Viralt.sln` e `dotnet test Viralt.Tests` (em `backend/`).
  Corrigir com o agente dono, se falhar.

### Frontend: base

- [X] T016 [REACT] Em `frontend/src/Services/imageService.ts`, criar
  `uploadCampaignImage(file, { onProgress, signal })`:
  - usa `XMLHttpRequest`, com o `Authorization` de `getHeaders(true)`;
  - um 401 segue o fluxo de sessão expirada;
  - a `mensagem` da API vira o erro;
  - valida no cliente o tamanho (até 5 MB) e o tipo.

  Atualizar `frontend/src/types/image.ts` com `{ key, url }`. Segue `contracts/frontend-ui.md`.
- [X] T017 [REACT] Criar `frontend/src/Components/ui/ImageUpload.tsx` e exportar em
  `frontend/src/Components/ui/index.ts`, conforme o D1 aprovado na T005. Usa o `FileInput`
  existente e cobre:
  - estados, progresso com `role="progressbar"` e cancelamento;
  - miniatura com o nome do arquivo e as ações "Trocar" e "Remover";
  - `Alert` de erro, mantendo o valor anterior;
  - `aria-live`;
  - prop `aspect`;
  - sem campo de URL.

  As chaves `imageUpload.*` vão para `frontend/public/locales/{pt,en,es}/translation.json`.
- [X] T018 [P] [REACT] Testes em `frontend/src/test/imageService.test.ts` (progresso, erro da API,
  401 e validação no cliente) e em `frontend/src/test/imageUpload.test.tsx`:
  - estados;
  - teclado;
  - `aria-live`;
  - remover;
  - ausência de `input[type=url]`.
- [X] T019 [MAIN] Rodar `cd frontend && npx tsc --noEmit && npm test`.

**Checkpoint**: o serviço, as regras, os `*Url` e o componente estão prontos, e as histórias podem
começar.

---

## Phase 3: User Story 1: Enviar imagens em vez de colar links (P1) 🎯 MVP

**Goal**: o logo e as imagens dos prêmios são definidos por envio de arquivo e salvos como chave. O
legado continua exibido, e trocar ou remover apaga o arquivo anterior.

**Independent Test**: enviar o logo e a imagem de um prêmio, publicar e abrir `/c/<slug>`; as
imagens aparecem e a chave antiga some do bucket após a troca (quickstart §2).

### Backend

- [X] T020 [US1] [DOTNET] Em `backend/Viralt.API/Controllers/ImageController.cs`, adicionar
  `POST /api/image/campaign`:
  - `[Authorize]` e `RequestSizeLimit` de 5 MB + 64 KB;
  - `UploadAsync(stream, $"campaigns/{userId}")`;
  - retorno `{ sucesso, key, url }`;
  - 400 com as 3 mensagens do contrato;
  - 502 genérico para `S3StorageException`.

  Ajustar o `UploadImageUser` para a validação por assinatura. Criar o DTO
  `backend/Viralt.DTO/Storage/ImageUploadResponse.cs` (`StatusResult` + `Key` + `Url`).
- [X] T021 [US1] [DOTNET] Em `backend/Viralt.Domain/Services/CampaignService.cs`, nas operações de
  inserir e atualizar:
  - validar `LogoImage`, `TopImage` e `BgImage` com `CampaignImageRules.ValidateIncoming`, com 400 e
    a mensagem `"Imagem inválida: envie um arquivo"`;
  - depois do `SaveChanges`, chamar `DeleteAsync` (best-effort, com log) para as chaves da
    plataforma substituídas ou removidas;
  - ao excluir a campanha, apagar as chaves dela.
- [X] T022 [US1] [DOTNET] Em `backend/Viralt.Domain/Services/PrizeService.cs`, aplicar as mesmas
  regras ao `Image` (inserir, atualizar e excluir, apagando a chave do prêmio removido). Confirmar
  que o caminho em lote de prêmios, se existir, segue a mesma regra.
- [X] T023 [P] [US1] [QA] Testes em `backend/Viralt.Tests/API/Controllers/ImageControllerTests.cs`:
  200, os 3 casos de 400 e o 502 quando o serviço lança `S3StorageException`. A 401 é coberta pelo
  atributo.
- [X] T024 [P] [US1] [QA] Testes em `backend/Viralt.Tests/Domain/Services/CampaignImageCleanupTests.cs`:
  - troca de logo apaga a chave antiga;
  - remoção apaga;
  - legado `http` nunca é apagado;
  - chave de outro usuário dá 400;
  - link novo dá 400;
  - prêmio removido apaga a imagem dele.
- [X] T025 [US1] [MAIN] Rodar `dotnet test Viralt.Tests`.

### Frontend

- [X] T026 [US1] [REACT] Atualizar `frontend/src/types/campaign.ts`, `frontend/src/types/prize.ts`,
  `frontend/src/Services/campaignService.ts` e `frontend/src/Services/publicService.ts` com os
  campos `*Url`, nas consultas GraphQL e nos tipos. Em
  `frontend/src/Pages/CampaignBuilderPage/formState.ts` e `frontend/src/types/campaignBuilder.ts`,
  as imagens passam a ser `{ key, url } | null`:
  - ao carregar: `key` vem do campo bruto e `url` do `*Url`;
  - ao salvar (`frontend/src/Pages/CampaignBuilderPage/index.tsx`): envia só a `key`, ou `''`.
- [X] T027 [US1] [REACT] Em `frontend/src/Pages/CampaignBuilderPage/steps/AppearanceStep.tsx`, trocar
  o input `type="url"` do logo por `ImageUpload` com `aspect="logo"`. Em
  `frontend/src/Pages/CampaignBuilderPage/steps/PrizesStep.tsx`, trocar o input da imagem do prêmio
  por `ImageUpload` com `aspect="square"`.
- [X] T028 [US1] [REACT] Em `frontend/src/Pages/CampaignBuilderPage/index.tsx`, contar os envios em
  andamento (via `onUploadingChange`) e desabilitar "Salvar", "Publicar" e o avanço para a revisão
  enquanto o contador for maior que zero, com uma dica traduzida (FR-014).
- [X] T029 [US1] [REACT] Em `frontend/src/Pages/CampaignBuilderPage/steps/ReviewStep.tsx`, mostrar
  miniaturas do logo e dos prêmios em vez do texto do link (FR-011).
- [X] T030 [US1] [REACT] Usar `logoImageUrl` e `imageUrl` na exibição:
  - `frontend/src/Services/campaignPreviewModel.ts` (com a `url` do formulário);
  - `frontend/src/Components/PrizeCard/index.tsx`;
  - `frontend/src/Components/CampaignPreview/index.tsx`;
  - `frontend/src/Pages/PublicCampaignPage/index.tsx`;
  - `frontend/src/Pages/WidgetPage/index.tsx`.

  O legado `http` continua exibido.
- [X] T031 [P] [US1] [REACT] Atualizar ou criar testes:
  - `frontend/src/test/campaignBuilderSteps.test.tsx`: sem `input[type=url]` de imagem no
    Aparência e no Prêmios;
  - `frontend/src/test/campaignPreview.test.tsx`: usa `*Url`;
  - teste novo do bloqueio de salvar durante o envio;
  - ajustes nos testes de serviço.
- [X] T032 [US1] [MAIN] Rodar `npx tsc --noEmit && npm test && npm run build`.

**Checkpoint**: a US1 funciona de ponta a ponta, e este é o MVP.

---

## Phase 4: User Story 2: Imagem de fundo da página da campanha (P1)

**Goal**: o organizador envia o fundo e escolhe o modo e a camada. A página pública, o widget e o
preview exibem o fundo mantendo o AA e sem rolagem horizontal.

**Independent Test**: enviar um fundo, combinar Cover/Tile/Fixed com None/Strong, publicar e abrir
`/c/<slug>` a 375 e a 1280 px. O preview é igual à página, os textos ficam legíveis e não há
rolagem horizontal (quickstart §3).

### Backend

- [X] T033 [US2] [DOTNET] Criar os enums:
  - `backend/Viralt.DTO/Campaign/BgImageMode.cs` (Cover = 1, Tile = 2, Fixed = 3);
  - `backend/Viralt.DTO/Campaign/BgOverlay.cs` (None = 0, Light = 1, Medium = 2, Strong = 3).

  Adicionar `BgImageMode` e `BgOverlay` em `backend/Viralt.Domain/Models/Campaign.cs` e em
  `CampaignInfo` (leitura e escrita), com padrão Cover/Medium. Mapear em
  `backend/Viralt.Infra/Context/ViraltContext.cs`:
  - `bg_image_mode` smallint, não nulo, padrão 1;
  - `bg_overlay` smallint, não nulo, padrão 2.
- [X] T034 [US2] [DOTNET] Criar a migration EF Core `AddCampaignBackgroundOptions`, com
  `dotnet ef migrations add AddCampaignBackgroundOptions --project Viralt.Infra --startup-project
  Viralt.API --output-dir Migrations` em `backend/`, e conferir o snapshot.
- [X] T035 [US2] [DOTNET] Validar os enums no validator da campanha, em
  `backend/Viralt.Domain/Validators/` (valor fora do enum dá 400). Mapear os campos em
  `CampaignService` (inserir, atualizar e `MapToDto`), no `PublicController` e no GraphQL (Admin e
  Public, campos `bgImageMode`, `bgOverlay` e `bgImageUrl`).
- [X] T036 [P] [US2] [QA] Testes em `backend/Viralt.Tests/Domain/Services/CampaignBackgroundTests.cs`:
  - padrões ao criar;
  - persistência de modo e camada;
  - enum inválido recusado;
  - `BgImageUrl` resolvido.
- [X] T037 [US2] [MAIN] Aplicar a migration no Docker (WSL2) e rodar `dotnet test`.

### Frontend

- [X] T038 [US2] [REACT] Adicionar os enums `BgImageMode` e `BgOverlay` em
  `frontend/src/types/campaign.ts`, e os campos `bgImage`, `bgImageMode` e `bgOverlay` em
  `formState` e no salvar.
- [X] T039 [US2] [REACT] Em `frontend/src/Pages/CampaignBuilderPage/steps/AppearanceStep.tsx`,
  adicionar `ImageUpload` com `aspect="background"` para o fundo. Com fundo definido, mostrar
  `RadioGroup`s para o modo ("Cobrir", "Repetir em mosaico", "Fixa ao rolar") e para a camada
  ("Nenhuma", "Leve", "Média", "Forte"), conforme o D3 aprovado.
- [X] T040 [US2] [REACT] Em `frontend/src/Components/CampaignPageView/index.tsx`, adicionar a camada
  de fundo atrás do conteúdo da campanha, conforme o D2 aprovado:
  - imagem com `bgImageUrl`;
  - modo Cover (`bg-cover`), Tile (`repeat`) ou Fixed (`fixed`, com queda para `scroll` em
    `(hover: none)`);
  - camada com a opacidade de cada nível e a cor de fundo do tom;
  - cor de fundo por baixo;
  - conteúdo sobre superfícies sólidas;
  - sem rolagem horizontal.

  Em `frontend/src/Pages/WidgetPage/index.tsx` e no preview (`campaignPreviewModel` e
  `CampaignPreview`), aplicar o mesmo, para o preview ficar igual à página.
- [X] T041 [P] [US2] [REACT] Adicionar as chaves i18n do fundo, dos modos e das camadas em
  `frontend/public/locales/{pt,en,es}/translation.json`, e mostrar o fundo com modo e camada no
  `ReviewStep`.
- [X] T042 [P] [US2] [REACT] Testes em `frontend/src/test/campaignBackground.test.tsx`:
  - classes e estilos por modo e camada;
  - opções de modo e camada ocultas sem fundo;
  - preview igual à página;
  - legado `http` exibido.
- [X] T043 [US2] [MAIN] Rodar `npx tsc --noEmit && npm test && npm run build`.

**Checkpoint**: US1 e US2 funcionam de forma independente.

---

## Phase 5: User Story 3: Imagem de capa editável (P2)

**Goal**: a capa passa a ser enviada no passo Aparência, aparece no topo da página pública, do
widget e do preview, e vira o `og:image`.

**Independent Test**: enviar a capa e publicar. Ela aparece no topo de `/c/<slug>` e do widget, e a
meta `og:image` aponta para a URL dela.

- [X] T044 [US3] [REACT] Em `frontend/src/Pages/CampaignBuilderPage/steps/AppearanceStep.tsx`,
  adicionar `ImageUpload` com `aspect="cover"` para a capa. Em `formState` e no salvar, `topImage`
  passa a ser editável: hoje o construtor mantém o valor da base, e agora usa o valor do formulário.
- [X] T045 [US3] [REACT] Exibir a capa pelo `topImageUrl` em `frontend/src/Components/CampaignPageView/index.tsx`,
  `frontend/src/Pages/WidgetPage/index.tsx` e no preview. Preencher a meta `og:image` com o
  `topImageUrl` na página pública e no widget. Mostrar a miniatura no `ReviewStep`.
- [X] T046 [P] [US3] [REACT] Testes em `frontend/src/test/campaignCover.test.tsx`: capa no preview e
  na página, e `og:image` preenchido.
- [X] T047 [US3] [MAIN] Rodar `npx tsc --noEmit && npm test && npm run build`.

**Checkpoint**: as três histórias estão completas.

---

## Phase 6: Polish e validação

- [X] T048 [MAIN] Subir a stack com o MinIO da T002 (`docker compose up -d --build`, via WSL2) e
  rodar o quickstart §2 e §3:
  - envio, recusa, bloqueio de salvar;
  - troca que apaga do bucket;
  - legado;
  - `curl` com chave alheia e com link novo, que devem dar 400;
  - modos e camadas;
  - capa e `og:image`.

  Registrar em `specs/007-image-upload/validation.md`.
- [X] T049 [MAIN] Script de layout (`layout6.cjs` adaptado) em `/c/<slug>` com fundo, nos modos e
  camadas, de 320 a 1920 px e com zoom de 200%: sem rolagem horizontal (SC-005). Registrar em
  `validation.md`.
- [X] T050 [MAIN] Harness axe (`run6.cjs`) no construtor (passo Aparência com imagens, Prêmios) e em
  `/c/<slug>` com fundo (Cover/Strong e Tile/None, tons claro e escuro), a 375 e a 1280 px: 0
  violações (SC-004). Se houver violação, devolver ao `react-developer` ou ao `ux-designer`.
- [X] T051 [P] [MAIN] Grep: nenhum `type="url"` de imagem em
  `frontend/src/Pages/CampaignBuilderPage/steps`, nenhuma cor hex nova em `.tsx` e nenhuma chave S3
  em arquivo versionado (`git grep -nE "S3_(ACCESS|SECRET)_KEY=.+"` só em `.env.example`, vazio).
- [X] T052 [P] [ANALYST] Atualizar o `README.md` (upload de imagens e variáveis `VIRALT_S3_*`) e
  criar `docs/IMAGENS.pt-BR.md`, com:
  - chave versus URL;
  - endpoint;
  - regras de dono;
  - modos e camadas;
  - limpeza.
- [X] T053 [MAIN] Em `CLAUDE.md` (Architecture), registrar:
  - imagens guardadas como chave relativa;
  - campos `*Url` na leitura;
  - `POST /api/image/campaign`;
  - `VIRALT_S3_*` com fallback.
- [X] T054 [MAIN] Rodar a validação final:
  - `dotnet test` (backend);
  - `npm test && npm run build` (frontend);
  - rebuild do Docker.

  Consolidar os números em `validation.md` e marcar as tarefas.

---

## Dependencies & Execution Order

- **Setup**: T001 e T002 são independentes.
- **Foundational**:
  - Design: T003 e T004 → T005 (gate).
  - Backend: T006 → T007 → T008 → T009, depois T010–T012, T013–T014 e T015. O backend pode correr
    em paralelo ao design.
  - Frontend: T016 → T017 (depende da T005) → T018 → T019.
- **US1** (depende da fase 2): T020–T022 → T023–T025; T026 → T027 → T028–T030 → T031 → T032.
- **US2** (depende da fase 2; independente da US1 no backend, mas compartilha o `AppearanceStep` e o
  `formState` com ela): T033 → T034 → T035 → T036 → T037; T038 → T039 → T040 → T041–T042 → T043.
- **US3** (depende da fase 2 e, na prática, do `formState` da US1): T044 → T045 → T046 → T047.
- **Polish**: depende das histórias entregues.

## Parallel Opportunities

- O design (T003 e T004) corre ao mesmo tempo que o backend (T006–T015).
- Os testes do QA (T013, T014, T023, T024 e T036) são escritos em paralelo à implementação, porque
  ficam em arquivos próprios.
- Na US1, o backend (T020–T025) e o frontend (T026–T032) correm em paralelo, desde que a T011 e a
  T012 estejam prontas.
- No polish, a T051 e a T052 correm em paralelo.

**Exemplo na US1:**

```text
dotnet-developer: T020, T021, T022   |   react-developer: T026 → T027 → T028 → T029 → T030
qa-developer:     T023, T024         |   (sessão principal roda T025 e T032)
```

## Implementation Strategy

1. **MVP**: Setup, Foundational e US1. Envio de logo e de prêmios com chave, limpeza e legado. Já
   elimina os campos de link.
2. **Incremento**: US2 (fundo com modo e camada), seguida da validação de AA e layout.
3. **Incremento**: US3 (capa e `og:image`).
4. **Polish**: quickstart completo com MinIO, axe, layout, grep, documentação e números finais.
