# Research: Marcas (014-brands)

Fatos do código atual levantados em 2026-12-10 (ver plan.md, "Estado atual").

## R1 — Reaproveitar a tabela `brands`

- **Decision**: ampliar a tabela `brands` existente (criada em `SweepWidgetCore`, FK `fk_user_brand`,
  índice `IX_brands_user_id`) e o `Brand`/`BrandService`/`BrandRepository` já registrados. Novas
  colunas: `website_url`, `contact_email`, `show_contact_email`, `updated_at`. `slug` continua
  obrigatório (gerado do nome, único por usuário, sem uso público nesta feature). `primary_color` e
  `custom_domain` ficam fora do escopo (não expostos). `BrandInsertInfo.UserId`/`CreatedAt` saem do
  contrato de entrada (dono sempre de `User.GetUserId()`).
- **Rationale**: a FK `campaigns.brand_id → brands` e a checagem `EnsureBrandOwned` já existem;
  não há dado em produção usando marcas, então ampliar é barato.
- **Alternatives**: tabela nova `brands_v2` — rejeitada (duplica FK e código).

## R2 — Perfis sociais: tabela filha com enum de rede

- **Decision**: tabela `brand_profiles` (`brand_profile_id`, `brand_id`, `network` int, `url`
  varchar(500), `created_at`), índice único `(brand_id, network)`: um perfil por rede. Enum
  `BrandNetwork` (DTO) com as redes que têm tarefa hoje. Mapeamento rede ↔ tipos de tarefa e domínios
  aceitos fica numa tabela estática `BrandNetworks` (DTO), fonte única para validação e para o
  frontend (exposta em `GET api/Brand/networks`).

  | Rede (`BrandNetwork`) | Tipos de tarefa | Domínios | Link de conteúdo contém o perfil? |
  |---|---|---|---|
  | Instagram (1) | 2, 52–57 | instagram.com | não (posts `/p/`, `/reel/`) |
  | Facebook (2) | 9 | facebook.com, fb.com | não |
  | X (3) | 12 | x.com, twitter.com | sim (`/{user}/status/…`) |
  | TikTok (4) | 11 | tiktok.com | sim (`/@{user}/video/…`) |
  | YouTube (5) | 10 | youtube.com, youtu.be | não |
  | LinkedIn (6) | 19 | linkedin.com | não |
  | Threads (7) | 17 | threads.net, threads.com | sim |
  | Pinterest (8) | 13 | pinterest.com, pin.it | não |
  | Twitch (9) | 18 | twitch.tv | sim |
  | Telegram (10) | 20 | t.me, telegram.me | sim |
  | Discord (11) | 23 | discord.gg, discord.com | não |
  | Spotify (12) | 29 | open.spotify.com | não |
  | SoundCloud (13) | 30 | soundcloud.com | sim |
  | Bluesky (14) | 26 | bsky.app | sim |
  | Kick (15) | 27 | kick.com | sim |
  | Reddit (16) | 28 | reddit.com | sim (`/r/` ou `/user/`) |
  | Snapchat (17) | 38 | snapchat.com | sim |
  | Tumblr (18) | 31 | tumblr.com | sim |
  | Medium (19) | 32 | medium.com | sim |
  | Substack (20) | 42 | substack.com (subdomínio) | sim |
  | Patreon (21) | 36 | patreon.com | sim |
  | Vimeo (22) | 45 | vimeo.com | não |
  | Bandcamp (23) | 41 | bandcamp.com (subdomínio) | sim |
  | Steam (24) | 37 | steampowered.com, steamcommunity.com | não |
  | Etsy (25) | 33 | etsy.com | sim (`/shop/…`) |
  | eBay (26) | 39 | ebay.com | não |
  | Goodreads (27) | 48 | goodreads.com | não |

- **Rationale**: colunas por rede (27+) incham `brands` e cada rede nova exigiria migration; tabela
  filha + enum segue o padrão do projeto (enums inteiros).
- **Alternatives**: `jsonb` com os perfis — rejeitado (sem índice/validação por linha, foge das
  convenções).

## R3 — Tarefas: perfil da marca × link de conteúdo

- **Decision**: nova coluna `campaign_entries.use_brand_profile boolean NOT NULL DEFAULT false`.
  - **Perfil da marca** (`use_brand_profile = true`): `target_url` fica nulo no banco e é resolvido na
    leitura a partir do perfil da marca da campanha (rede do tipo) ou do `website_url` da marca (tipo 1
    VisitPage). Obrigatório para Instagram 2 e 52; opcional (padrão no construtor) para os demais tipos
    com rede e para VisitPage. Se a marca não tem o perfil → `BRAND_PROFILE_MISSING` (400) com a rede.
  - **Link de conteúdo** (`use_brand_profile = false`): `target_url` informado precisa pertencer à
    marca, conforme a coluna "contém o perfil?" de R2:
    - rede cujo link contém o perfil → o link precisa começar pelo perfil cadastrado (comparação
      normalizada: host sem `www.`/`m.`, minúsculas, sem barra final);
    - rede cujo link não contém o perfil (Instagram posts 53–56, Facebook, YouTube…) → host da rede
      **e** a marca ter perfil daquela rede;
    - tipos sem rede (1 VisitPage, 21 BlogComment, 24 DownloadApp, 25 LeaveReview, 34 Eventbrite,
      35 Rss, 40 Podcast, 43 Crowdfunding, 44 ProductHunt, 6 CreateYourOwn com URL) → host igual ao do
      `website_url` da marca (ou subdomínio) **ou** o link começar por um dos links extras da marca
      (R4).
    - Fora disso → `URL_NOT_FROM_BRAND` (400).
  - Tipo 57 (publicar post, perfil opcional) e 49/50/51 etc. não usam URL — sem mudança.
- **Rationale**: atende FR-014/FR-015 com regra única e testável; `use_brand_profile` permite que
  mudar o perfil na marca reflita em todas as tarefas (FR-011, SC-005) sem reescrever linhas.
- **Alternatives**: copiar o perfil para `target_url` e reescrever em cascata ao editar a marca —
  rejeitado (escrita em massa, risco de divergência).

## R4 — Links extras da marca (apps, avaliações, lojas)

- **Decision**: `brand_profiles` aceita também a rede `Link` (99), sem unicidade, até 10 por marca,
  com rótulo (`label` varchar(80)). Serve para páginas que não são domínio da marca nem rede social
  (App Store, Google Play, página de avaliação, Eventbrite). Índice único passa a ser parcial:
  `(brand_id, network) WHERE network <> 99`.
- **Rationale**: sem isso as tarefas Baixar app / Deixar avaliação ficariam impossíveis com a regra
  R3 ("websites" no plural do pedido do usuário).
- **Alternatives**: liberar qualquer URL para esses tipos — rejeitado (reabre a brecha que a
  clarificação P3 fechou).

## R5 — Logo: marca com legado na campanha

- **Decision**: logo passa a ser da marca (`brands.logo_image`, mesma regra de chave
  `campaigns/{userId}/…` de `CampaignImageRules`, upload pelo `POST api/image/campaign`).
  `campaigns.logo_image` permanece só como legado: leitura pública usa `campaign.logo ?? brand.logo` (legado tem prioridade); a migration **não** copia logo para a marca (a marca migrada nasce sem logo e o organizador escolhe o logo depois); todas as campanhas mantêm o próprio logo legado, e as que não tinham logo continuam sem (SC-004 — validação local mostrou que copiar o logo mais recente fazia 44 páginas sem logo ganharem um);
  o construtor não edita mais o logo da campanha (mostra o da marca). `CampaignRepository.IsImageReferenced`
  passa a considerar `brands.logo_image`, e trocar/excluir logo de marca usa `CampaignImageCleanupService`.
- **Rationale**: SC-004 (páginas existentes iguais) sem perder logos de contas com campanhas de logos
  diferentes.
- **Alternatives**: mover e apagar a coluna — rejeitado (perde logos na migração).

## R6 — Limite de marcas

- **Decision**: `BrandSettings` (`IOptions`, seção `Brands`, `MaxPerUser` padrão 10), registrado como
  `McpSettings`. Inserir acima do limite → `DomainValidationException` código `BRAND_LIMIT_REACHED`
  (400), como `TOO_MANY_TOKENS`. `GET api/Brand/list` devolve `count` e `max`. Criar marca exige
  e-mail confirmado (`EMAIL_NOT_CONFIRMED`, 403, reaproveita `EnsureEmailConfirmed`).
- **Rationale**: clarificação P1 (valor fixo 10, configurável no servidor). Variável `Brands__MaxPerUser`
  opcional (configmap), sem secret.

## R7 — Campanha ↔ marca

- **Decision**:
  - `brand_id` continua nullable no banco (legado/migração), mas `Insert` exige `brandId` do próprio
    dono (`BRAND_REQUIRED` 400; marca alheia → `BRAND_NOT_FOUND` 404, já existente).
  - `Update`: trocar `brandId` só se a campanha nunca foi publicada e não tem participantes; senão
    `BRAND_CHANGE_NOT_ALLOWED` (409). Ao trocar, tarefas com `use_brand_profile` são revalidadas contra
    a nova marca (perfil ausente → `BRAND_PROFILE_MISSING`).
  - `Duplicate` mantém a marca (já copia `BrandId`).
  - Excluir marca com qualquer campanha → `BRAND_HAS_CAMPAIGNS` (409).
  - Remover perfil/link usado por tarefa (`use_brand_profile` ou link de conteúdo que dependa dele) →
    `BRAND_PROFILE_IN_USE` (409) listando as campanhas (`campaignIds` + títulos).
  - Editar nome, site e tudo mais é livre (clarificação P2).
- **Rationale**: FR-008, FR-010, FR-016; "nunca publicada" usa o mesmo critério já usado na publicação.

## R8 — Leitura pública

- **Decision**: GraphQL público ganha `brand` na campanha com um tipo público explícito
  (`BrandPublicType`: `name`, `logoImageUrl`, `websiteUrl`, `contactEmail` só se `show_contact_email`,
  `profiles { network url label }`), e **ignora** `userId`, `slug`, `customDomain`, `primaryColor`,
  `createdAt`. Corrige a exposição atual da navegação `Brand` pelo `CampaignPublicType`. `targetUrl` das
  tarefas públicas sai resolvido (R3). `logoImageUrl` da campanha passa a ser `brand ?? legado`.
  Widget e pré-visualização usam os mesmos dados.

## R9 — E-mails aos participantes

- **Decision**: e-mails de participante (`participant-confirm-email`, `participant-welcome`,
  `friend-invite`, `winner-notification`) recebem `brandName`; o remetente vira
  `"{brandName} via Viralt" <noreply@viralt.site>` e, quando a marca tem `contact_email`, `reply_to`
  = esse e-mail (campo novo em `MailerInfo`, suportado pela MailerSend). Textos citam a marca junto do
  título da campanha. E-mails do organizador não mudam.
- **Rationale**: FR-013 sem perder a verificação do domínio remetente (`noreply@viralt.site`).

## R10 — Migração dos dados existentes

- **Decision**: migration EF `Brands` com SQL:
  1. Para cada usuário com campanhas e sem marca: cria marca com `name = users.name` (fallback
     `"Minha marca"`), `slug` do nome, sem logo.
  2. Perfil Instagram da marca = `target_url` da tarefa 2/52 mais recente das campanhas do usuário.
  3. `campaigns.brand_id` = essa marca para todas as campanhas sem marca do usuário.
  4. Tarefas 2/52 cujo `target_url` é igual ao perfil gravado → `use_brand_profile = true`,
     `target_url = NULL`; as demais tarefas ficam como estão (`use_brand_profile = false`, legado —
     só são validadas por R3 quando editadas). Páginas públicas não mudam (SC-004).
- **Rationale**: FR-017 sem perda de dados; validação nova só para criação/edição.
- **Alternatives**: forçar o usuário a criar marca no primeiro acesso — rejeitado (campanhas no ar
  ficariam sem marca).

## R11 — MCP

- **Decision**: 5 tools novas — `brand_list`, `brand_get`, `brand_create`, `brand_update`,
  `brand_delete` (destrutiva) — e `brand_networks` não (o catálogo de redes entra na descrição de
  `brand_create` e na resposta de `brand_list`). Total 42 → 47 (`ContractTools`, `ToolRouteMap`,
  `RouteCoverageTests`). `campaign_create` passa a exigir `brandId`; `campaign_update` aceita `brandId`;
  `entry_create`/`entry_update` aceitam `useBrandProfile`. `GET api/Brand/networks` (catálogo estático)
  fica em `ToolRouteMap.Excluded` com justificativa (dado de referência incluído nas descrições).
