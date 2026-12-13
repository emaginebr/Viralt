# Marcas

> O que é a marca no Viralt, o limite de marcas e de campanhas do plano da conta, os dados e perfis da marca, acesso do time, como as tarefas usam os perfis da marca, troca e exclusão, página pública, e-mails, migração dos dados existentes, endpoints, códigos de erro e ferramentas MCP.

**Created:** 2026-12-10
**Last Updated:** 2026-12-13

---

## Sumário

1. [Conceito](#conceito)
2. [Limite de marcas](#limite-de-marcas)
3. [Dados da marca](#dados-da-marca)
4. [Marca e time](#marca-e-time)
5. [Perfis por rede e links extras](#perfis-por-rede-e-links-extras)
6. [Tarefas: perfil da marca × link de conteúdo](#tarefas-perfil-da-marca--link-de-conteúdo)
7. [Campanha e marca](#campanha-e-marca)
8. [Exclusão e perfil em uso](#exclusão-e-perfil-em-uso)
9. [Página pública, widget e preview](#página-pública-widget-e-preview)
10. [Logo](#logo)
11. [E-mails aos participantes](#e-mails-aos-participantes)
12. [Painel](#painel)
13. [Migração dos dados existentes](#migração-dos-dados-existentes)
14. [Endpoints](#endpoints)
15. [Códigos de erro](#códigos-de-erro)
16. [MCP](#mcp)
17. [Configuração](#configuração)
18. [Referência para desenvolvimento](#referência-para-desenvolvimento)

---

## Conceito

Desde a feature 014, a **marca** é a identidade de uma empresa ou produto do organizador: nome, logo, site, e-mail de contato e os perfis nas redes sociais. Ela é ao mesmo tempo a **unidade de identidade** e a **unidade de limite**:

- toda campanha pertence a **exatamente uma marca** do mesmo organizador e usa os dados dela;
- desde a feature 017, o **plano** da conta define o número máximo de marcas e de campanhas (veja [Limite de marcas](#limite-de-marcas) e [`PLANOS.pt-BR.md`](PLANOS.pt-BR.md#limites));
- como os links de redes e do site saem da marca, e não mais da campanha, uma marca não serve para promover empresas diferentes: tarefas de perfil apontam para os perfis da marca e links de conteúdo precisam ser do site ou dos perfis dela.

Alterar a marca (nome, logo, site, perfis) vale **na hora para todas as campanhas** dela, inclusive as publicadas, sem editar campanha nenhuma. Não há trava contra renomear a marca: como a mudança vale para todas as campanhas ao mesmo tempo, campanhas de duas empresas diferentes não convivem na mesma marca.

A campanha continua com a **aparência própria** (capa, fundo, cores, textos) e os pixels de rastreamento. O que passou para a marca: logo, site, e-mail de contato e perfis sociais.

```mermaid
erDiagram
    users ||--o{ brands : "tem (até o limite do plano)"
    brands ||--o{ brand_profiles : "perfis e links extras"
    brands ||--o{ campaigns : "campanhas (limite do plano, por conta)"
    campaigns ||--o{ campaign_entries : "tarefas"
    campaign_entries }o..o| brand_profiles : "use_brand_profile (resolvido na leitura)"
```

---

## Limite de marcas

| Regra | Valor |
|---|---|
| Máximo de marcas por conta | Vem do **plano efetivo** do dono (feature 017): Gratuito **1**, Basic **3**, Business **10**, Enterprise **ilimitadas**. A antiga configuração `Brands__MaxPerUser` (`BrandSettings`) foi removida |
| Acima do limite | `POST api/Brand/insert` → `403` `PLAN_LIMIT_REACHED` com `limit: "brands"`, `current`, `max`, `requiredPlan` e a mensagem "Seu plano permite {max} marca(s). Faça upgrade para criar mais." (substitui o antigo `400` `BRAND_LIMIT_REACHED`) |
| Campanhas | Também limitadas pelo plano, contadas **por conta** (todas as marcas do dono): Gratuito 1, Basic 10, Business e Enterprise ilimitadas. Criar ou duplicar acima disso → `403` `PLAN_LIMIT_REACHED` (`limit: "campaigns"`), contra o plano do **dono da marca** |
| O que conta | Marcas existentes, não campanhas. Campanhas encerradas continuam na marca (e a impedem de ser excluída) |
| Excluir uma marca | Libera a vaga |
| Conta acima do limite (troca para plano menor ou volta ao Gratuito) | Nada é apagado nem despublicado: as marcas e campanhas existentes continuam funcionando e podem ser editadas; só a criação de novas fica bloqueada |
| Criar marca | Só na própria conta (membros de um time não criam marcas para o time). Desde a feature 016, conta sem e-mail confirmado não usa nenhuma rota do painel (`403` `EMAIL_NOT_CONFIRMED`; veja [`TIMES.pt-BR.md`](TIMES.pt-BR.md#e-mail-confirmado-obrigatório)) |
| Membros de time | Não consomem nem ampliam o limite: ele é sempre do dono da marca |

`GET api/Brand/list` devolve `count` (marcas próprias em uso) e `max` (limite do plano; `null` = ilimitado). O painel mostra "3 de 10 marcas" a partir desses dois valores, nunca de um número fixo no frontend, e oferece o upgrade quando a conta está no limite. Marcas de times de que o usuário é membro aparecem na lista, mas não entram em `count`.

---

## Dados da marca

Tabela `brands` (já existia no banco, sem uso pela interface, e foi ampliada) e `BrandInfo` na API:

| Campo na API | Coluna | Regra |
|---|---|---|
| `brandId` | `brand_id` | Identidade |
| `name` | `name` | **Obrigatório**, 1 a 120 caracteres (após `Trim`) |
| `slug` | `slug` | Gerado do nome, único por organizador (`-2`, `-3`… quando repetido; sem letras nem números → `marca`). Muda quando o nome muda. Sem uso público nesta feature |
| `logoImage` / `logoImageUrl` | `logo_image` | Opcional. Chave de imagem enviada por `POST api/image/campaign` (veja [Logo](#logo)) |
| `websiteUrl` | `website_url` | Opcional, `http`/`https` absoluto, até 500 caracteres |
| `contactEmail` | `contact_email` | Opcional, e-mail válido, até 260 caracteres. Vira o **reply-to** dos e-mails aos participantes |
| `showContactEmail` | `show_contact_email` | Padrão `false`. Com `true`, o e-mail aparece na página pública das campanhas |
| `profiles` | `brand_profiles` | Perfis por rede e links extras (veja abaixo) |
| `campaignCount` | — | Número de campanhas da marca (calculado) |
| `createdAt`, `updatedAt` | `created_at`, `updated_at` | — |
| `owner` | — | `{ userId, name }` do dono da marca (feature 016) |
| `access` | — | `{ role: "owner" \| "writer" \| "reader", canWrite, canViewPersonalData }` do usuário atual (feature 016) |

- Ao criar, o dono é sempre o usuário autenticado (`User.GetUserId()`), nunca um campo do corpo. Marca de outro organizador fora dos times do usuário responde como inexistente (`404` `BRAND_NOT_FOUND`) em leitura, edição, exclusão e vínculo com campanha.
- `primary_color` e `custom_domain` existem na tabela, mas ficam fora do escopo e não são expostos.
- A marca é salva sempre **inteira**: o `update` recebe todos os campos e a lista completa de perfis (a lista enviada substitui a anterior).

---

## Marca e time

Desde a feature 016, as marcas são compartilhadas com o **time do dono** (veja [`TIMES.pt-BR.md`](TIMES.pt-BR.md)):

| Ação na marca | Dono | Membro com gravação | Membro só leitura | Fora do time |
|---|---|---|---|---|
| Ver (list, get) e as campanhas dela | Sim | Sim | Sim | `404` |
| Editar (nome, logo, site, e-mail, perfis) | Sim | Sim | `403` `ACCESS_WRITE_REQUIRED` | `404` |
| Criar e editar campanhas na marca | Sim | Sim | `403` `ACCESS_WRITE_REQUIRED` | `404` |
| Excluir a marca | Sim | `403` `ACCESS_OWNER_REQUIRED` | `403` `ACCESS_OWNER_REQUIRED` | `404` |

- Toda marca tem **um único dono**. A gravação é dada pelo dono, por membro e por marca (`PUT api/Team/member/{id}/permissions`), e vale na hora.
- Campanhas criadas por membros pertencem ao **dono da marca** (`campaigns.user_id`); `created_by_user_id` registra quem criou.
- **Trocar a marca de uma campanha** exige gravação na marca de origem e na de destino, e as duas precisam ser do mesmo dono (além das regras de [Campanha e marca](#campanha-e-marca)).
- Logo enviado por membro: `POST api/image/campaign` com `brandId` grava em `campaigns/{dono}/`.
- No painel, marcas de outros donos levam o selo **"Time de {dono}"**; sem gravação, o formulário fica só leitura, e "Excluir" nunca aparece para membros.

---

## Perfis por rede e links extras

Tabela `brand_profiles` (`brand_profile_id`, `brand_id`, `network`, `url`, `label`, `created_at`):

- **Um perfil por rede** (índice único parcial `ux_brand_profiles_brand_network (brand_id, network) WHERE network <> 99`). Duplicado → "Informe no máximo um perfil por rede ({rede})."
- O endereço precisa ser `http`/`https` e do **domínio da rede** (o host ou um subdomínio dele, sem `www.`, `m.` ou `mobile.`). Fora disso → `400` `INVALID_BRAND_PROFILE`.
- **Instagram** é normalizado como nas tarefas: `@marca`, `marca` ou o link viram `https://www.instagram.com/marca/` (`InstagramUrl.TryNormalizeProfile`). As demais redes são gravadas como enviadas (aparadas).
- **Links extras** (`network = 99`): até **10 por marca**, com rótulo obrigatório (`label`, 1 a 80 caracteres) e qualquer host `http`/`https`. Servem para páginas que não são do site da marca nem de rede social: App Store, Google Play, página de avaliação, Eventbrite.
- A API devolve os perfis ordenados por rede (links extras por último).

### Catálogo de redes

Fonte única: `BrandNetworks` (`backend/Viralt.DTO/Brand/BrandNetworks.cs`), exposta em `GET api/Brand/networks` para o frontend. Enum `BrandNetwork` (`Viralt.DTO`).

| `network` | Rede | Tipos de tarefa | Domínios aceitos | Link de conteúdo contém o perfil? |
|---|---|---|---|---|
| 1 | Instagram | 2, 52, 53, 54, 55, 56, 57 | `instagram.com` | Não (posts `/p/`, `/reel/`) |
| 2 | Facebook | 9 | `facebook.com`, `fb.com` | Não |
| 3 | X | 12 | `x.com`, `twitter.com` | Sim (`/{usuario}/status/…`) |
| 4 | TikTok | 11 | `tiktok.com` | Sim (`/@{usuario}/video/…`) |
| 5 | YouTube | 10 | `youtube.com`, `youtu.be` | Não |
| 6 | LinkedIn | 19 | `linkedin.com` | Não |
| 7 | Threads | 17 | `threads.net`, `threads.com` | Sim |
| 8 | Pinterest | 13 | `pinterest.com`, `pin.it` | Não |
| 9 | Twitch | 18 | `twitch.tv` | Sim |
| 10 | Telegram | 20 | `t.me`, `telegram.me` | Sim |
| 11 | Discord | 23 | `discord.gg`, `discord.com` | Não |
| 12 | Spotify | 29 | `open.spotify.com` | Não |
| 13 | SoundCloud | 30 | `soundcloud.com` | Sim |
| 14 | Bluesky | 26 | `bsky.app` | Sim |
| 15 | Kick | 27 | `kick.com` | Sim |
| 16 | Reddit | 28 | `reddit.com` | Sim (`/r/…` ou `/user/…`) |
| 17 | Snapchat | 38 | `snapchat.com` | Sim |
| 18 | Tumblr | 31 | `tumblr.com` | Sim |
| 19 | Medium | 32 | `medium.com` | Sim |
| 20 | Substack | 42 | `substack.com` (subdomínio) | Sim |
| 21 | Patreon | 36 | `patreon.com` | Sim |
| 22 | Vimeo | 45 | `vimeo.com` | Não |
| 23 | Bandcamp | 41 | `bandcamp.com` (subdomínio) | Sim |
| 24 | Steam | 37 | `steampowered.com`, `steamcommunity.com` | Não |
| 25 | Etsy | 33 | `etsy.com` | Sim (`/shop/…`) |
| 26 | eBay | 39 | `ebay.com` | Não |
| 27 | Goodreads | 48 | `goodreads.com` | Não |
| 99 | Link extra | 1, 6, 21, 24, 25, 34, 35, 40, 43, 44 (tipos sem rede) | Qualquer host `http`/`https` | — (o link da tarefa precisa começar pelo link extra) |

**Hosts equivalentes.** `twitter.com` é tratado como `x.com` e `threads.net` como `threads.com` (também nos subdomínios). Um perfil cadastrado em `twitter.com` aceita um post em `x.com` e vice-versa; o mesmo vale para Threads.

---

## Tarefas: perfil da marca × link de conteúdo

Numa campanha com marca, toda tarefa que aponta para um endereço segue uma de duas formas. A coluna nova `campaign_entries.use_brand_profile` (`useBrandProfile` na API, padrão `false`) diz qual.

### Perfil da marca (`useBrandProfile = true`)

- A tarefa **não guarda endereço**: `target_url` fica nulo no banco e é **resolvido na leitura** a partir da marca da campanha: o perfil da rede do tipo ou, no tipo 1 (Visitar página), o `websiteUrl` da marca.
- Mudar o perfil (ou o site) na marca muda o destino de **todas** as tarefas que o usam, em todas as campanhas da marca, sem reescrever tarefa nenhuma.
- **Obrigatório** em Instagram Seguir perfil (2) e Visitar perfil (52): o servidor força `useBrandProfile = true` e ignora o `targetUrl` enviado.
- **Opcional** (padrão do construtor) nos demais tipos com rede, exceto os posts do Instagram (53–56), e em Visitar página (1).
- Ignorado (`false`) nos tipos que não podem usar perfil: posts do Instagram 53–56, tipos sem rede além do 1, e tipos sem URL.
- A marca não tem o perfil da rede (ou o site, no tipo 1) → `400` `BRAND_PROFILE_MISSING`, com `network` (nulo quando falta o site). Mensagens: "A marca da campanha não tem perfil de {rede}. Cadastre o perfil na marca para usar esta tarefa." / "A marca da campanha não tem site cadastrado. Cadastre o site na marca para usar esta tarefa."

### Link de conteúdo (`useBrandProfile = false`)

O organizador informa o `targetUrl` (um post, vídeo, página de avaliação, app). Ele é aceito só se **pertencer à marca** (`BrandUrlRules.BelongsToBrand`). As URLs são comparadas normalizadas: minúsculas, host sem `www.`/`m.`/`mobile.` e no nome canônico (`twitter.com` → `x.com`, `threads.net` → `threads.com`), sem querystring, fragmento nem barra final.

| Tipo da tarefa | O link precisa… |
|---|---|
| Rede cujo link **contém o perfil** (X, TikTok, Threads, Twitch, Telegram, SoundCloud, Bluesky, Kick, Reddit, Snapchat, Tumblr, Medium, Substack, Patreon, Bandcamp, Etsy) | ser do domínio da rede **e** começar pelo perfil cadastrado, no limite de um segmento do caminho (`x.com/marca/status/1` vale para o perfil `x.com/marca`; `x.com/marcaoutra` não) |
| Rede cujo link **não contém o perfil** (posts do Instagram 53–57, Facebook, YouTube, LinkedIn, Pinterest, Discord, Spotify, Vimeo, Steam, eBay, Goodreads) | ser do domínio da rede **e** a marca ter o perfil daquela rede cadastrado |
| Instagram 2 e 52 | ser o próprio perfil da marca (na prática essas tarefas sempre usam o perfil da marca) |
| Tipos sem rede: 1 Visitar página, 6 Ação personalizada (com link), 21 Comentar no blog, 24 Baixar o app, 25 Deixar avaliação, 34 Eventbrite, 35 Feed RSS, 40 Podcast, 43 Financiamento coletivo, 44 Product Hunt | ter o host igual ao do site da marca (ou um subdomínio dele) **ou** começar por um dos links extras da marca |

Fora dessas regras → `400` `URL_NOT_FROM_BRAND` ("O link precisa ser do site ou de um perfil/link cadastrado na marca da campanha."), com `erros: ["targetUrl: o link não pertence à marca da campanha"]`.

Tipos sem endereço (código secreto, pergunta, pesquisa, e-mail, indicação etc.) não mudam. No tipo 57 (Publicar post), o perfil a mencionar continua opcional; se informado, precisa ser do Instagram e a marca precisa ter Instagram.

```mermaid
flowchart TD
    A["Salvar tarefa (insert/update)"] --> B{Campanha tem marca?}
    B -- Não, legado --> L["Regras antigas (sem checagem de marca)"]
    B -- Sim --> C{"Tipo 2 ou 52?"}
    C -- Sim --> P["useBrandProfile = true"]
    C -- Não --> D{"useBrandProfile e tipo pode usar perfil?"}
    D -- Sim --> P
    D -- Não --> U["Link de conteúdo"]
    P --> E{"Marca tem o perfil da rede<br/>(ou o site, tipo 1)?"}
    E -- Não --> M["400 BRAND_PROFILE_MISSING (network)"]
    E -- Sim --> OK["Salva com target_url nulo<br/>(resolvido na leitura)"]
    U --> F{"targetUrl pertence à marca?"}
    F -- Não --> N["400 URL_NOT_FROM_BRAND"]
    F -- Sim --> OK2["Salva com o targetUrl"]
```

### Leitura

- `GET api/CampaignEntry/list/{campaignId}`, o GraphQL (admin e público) e o MCP devolvem o `targetUrl` **já resolvido** e o `useBrandProfile`.
- Campanhas legadas sem marca mantêm as regras anteriores (`useBrandProfile` sempre `false`).
- Tarefas antigas (`useBrandProfile = false`, convertidas ou não pela migração) continuam funcionando com o link salvo e só passam pela regra da marca quando são editadas.

Regras de cada tipo de tarefa: [`METODOS_DE_PONTUAR.pt-BR.md`](METODOS_DE_PONTUAR.pt-BR.md).

---

## Campanha e marca

| Situação | Regra |
|---|---|
| Criar campanha (`POST api/Campaign/insert`, painel, MCP) | `brandId` **obrigatório** → sem ele, `400` `BRAND_REQUIRED` ("Escolha a marca da campanha."). Marca de outro organizador ou inexistente → `404` `BRAND_NOT_FOUND` |
| Trocar a marca (`POST api/Campaign/update` com outro `brandId`) | Permitido só enquanto a campanha **não está publicada e não tem participantes**. Uma campanha despublicada e sem participantes pode trocar. Caso contrário → `409` `BRAND_CHANGE_NOT_ALLOWED` ("A marca não pode ser trocada: a campanha já foi publicada ou já tem participantes.") |
| Tarefas ao trocar de marca | Revalidadas contra a nova marca: tarefa de perfil sem o perfil na nova marca → `400` `BRAND_PROFILE_MISSING`; link de conteúdo que pertencia à marca antiga e não pertence à nova → `400` `URL_NOT_FROM_BRAND` |
| `update` sem `brandId` | Mantém a marca atual |
| Campanha legada sem marca | Pode receber uma marca a qualquer momento |
| Duplicar (`POST api/Campaign/duplicate/{id}`) | A cópia fica na mesma marca |
| Leitura (`GET api/Campaign/get/{id}`) | Inclui `brand` (`brandId`, `name`, `logoImageUrl`) e `canChangeBrand` (se a troca ainda é permitida) |
| GraphQL admin | Campanhas do dono trazem `brandId` e `brand { brandId name logoImageUrl }` |

```mermaid
stateDiagram-v2
    [*] --> Livre: campanha criada (rascunho, sem participantes)
    Livre: Marca pode ser trocada
    Fixa: Marca fixa (409 BRAND_CHANGE_NOT_ALLOWED)
    Livre --> Fixa: publicada ou primeiro participante
    Fixa --> Livre: despublicada e sem participantes
```

---

## Exclusão e perfil em uso

- **Excluir marca** (`DELETE api/Brand/delete/{id}`): só sem campanhas. Qualquer campanha, inclusive encerrada ou rascunho, bloqueia → `409` `BRAND_HAS_CAMPAIGNS` ("Esta marca tem campanhas vinculadas e não pode ser excluída."). A exclusão apaga a marca, os perfis e o logo (se nenhuma outra campanha ou marca usa a mesma chave) e libera a vaga do limite.
- **Remover ou trocar um perfil, link extra ou o site** (`POST api/Brand/update`): recusado enquanto alguma tarefa de campanha da marca depende dele → `409` `BRAND_PROFILE_IN_USE`. Conta como dependência:
  - tarefa com `useBrandProfile` cujo perfil (ou site, no tipo 1) existe hoje e deixaria de existir;
  - link de conteúdo que pertence à marca hoje e deixaria de pertencer (por exemplo, trocar o site para outro domínio com tarefas "Visitar página" apontando para o domínio antigo, ou remover o link extra da App Store usado por "Baixar o app").
- Tarefas legadas que já não pertenciam à marca antes da alteração não bloqueiam nada.
- A resposta do `409` lista as campanhas afetadas, para o organizador ajustar as tarefas antes:

```json
{
  "sucesso": false,
  "mensagem": "Este perfil, link ou site é usado por tarefas de campanhas desta marca. Altere essas tarefas antes de removê-lo.",
  "erros": ["12: Campanha de Natal"],
  "code": "BRAND_PROFILE_IN_USE",
  "campaigns": [ { "campaignId": 12, "title": "Campanha de Natal" } ]
}
```

As campanhas também vão como texto em `erros`, para clientes que só leem `erros` (como o MCP). No painel, o formulário mantém a edição, mostra as campanhas com link para o construtor e oferece "Desfazer remoção".

---

## Página pública, widget e preview

A página pública (`/c/:slug`), o widget (`/widget/:slug`) e o preview do construtor mostram os **dados atuais** da marca da campanha:

- **Header**: logo resolvido (veja [Logo](#logo)) e, abaixo do título, "por {marca}".
- **Cartão "Quem promove"**: na coluna lateral, depois de Ranking/Ganhadores e antes do Regulamento, com site (host sem `www.`), e-mail (só se `showContactEmail`), ícones das redes (neutros, com `aria-label` "{Rede} de {marca} (abre em nova aba)") e links extras com rótulo. Não aparece quando a marca não tem site, e-mail público nem perfis.
- **Widget**: faixa compacta "por {marca}" com site, e-mail público e redes, antes do rodapé; links extras ficam só na página.
- **Tarefas**: o `targetUrl` já vem resolvido pela marca.

GraphQL público (`CampaignPublicType`), com um tipo explícito que expõe só dados públicos:

```graphql
type Campaign {
  logoImageUrl: String        # logo da marca (null se a marca não tem logo)
  brand: BrandPublic          # null só em campanhas legadas sem marca
}

type BrandPublic {
  name: String!
  logoImageUrl: String
  websiteUrl: String
  contactEmail: String        # só quando show_contact_email = true
  profiles: [BrandProfilePublic!]!
}

type BrandProfilePublic { network: Int!  url: String!  label: String }
```

Ficam de fora da leitura pública: `userId`, `slug`, `customDomain`, `primaryColor`, `createdAt`, `updatedAt` e as campanhas da marca. A navegação `Brand` que antes vazava pelo tipo público da campanha foi fechada.

---

## Logo

- O logo é **sempre o da marca** (`brands.logo_image`). Upload pelo mesmo `POST api/image/campaign` (JPG, PNG, GIF ou WEBP até 5 MB), com a mesma regra de chave das imagens de campanha (`campaigns/{userId}/{guid}.{ext}`, validada por `CampaignImageRules`).
- Leitura (feature 015): `logoImageUrl` da campanha = **logo da marca**, ou `null` quando a marca não tem logo. Vale em REST (`GET api/Campaign/get/{id}` e respostas de `insert`/`update`/`duplicate`), no GraphQL admin e público, na página pública, no widget, na prévia e na confirmação de e-mail. O `logoImage` da campanha sai sempre `null`.
- **Logo legado descartado**: a migration `20261211075742_DiscardCampaignLegacyLogo` zerou `campaigns.logo_image` (coluna mantida só por compatibilidade). Campanhas que tinham logo próprio, inclusive as publicadas, passaram a mostrar o logo da marca na hora. O legado **não** foi copiado para a marca.
- Escrita: `insert`, `update` e `duplicate` (painel e MCP) ignoram o `logoImage` da entrada e gravam `logo_image = null`.
- **Logo da marca continua opcional**: marca sem logo pode ser salva e usada; a campanha fica sem logo (o header mostra o nome da marca) e nenhum logo próprio da campanha é usado no lugar. Trocar o logo da marca muda todas as campanhas dela, sem editar nenhuma.
- **Arquivos dos logos legados**: a migration não apaga nada no S3. Se uma campanha ainda tivesse logo legado ao ser salva, o `update` o descarta e o `CampaignImageCleanupService` libera o arquivo quando nenhuma outra campanha, prêmio ou marca usa a mesma chave.
- Trocar ou remover o logo da marca e excluir a marca apagam a chave antiga se nada mais a usa (`CampaignImageCleanupService`; `IsImageReferenced` considera `brands.logo_image`).

Detalhes de upload e armazenamento em [`IMAGENS.pt-BR.md`](IMAGENS.pt-BR.md).

---

## E-mails aos participantes

Os quatro e-mails de participante (`participant-confirm-email`, `participant-welcome`, `friend-invite` e `winner-notification`) de uma campanha com marca:

| Item | Valor |
|---|---|
| Remetente | **`"{marca} via Viralt" <noreply@viralt.site>`**: só o nome muda; o endereço continua `MailerSend__FromEmail` (domínio verificado) |
| Reply-to | O `contactEmail` da marca, quando preenchido (nome = nome da marca). Sem e-mail de contato, sem reply-to |
| Campo `brandName` | Enviado aos modelos. Os textos citam a marca junto da campanha ("…em Kit Verão & Praia, de Loja Sol & Mar"), "Mensagem de {marca}" nas boas-vindas e "A equipe de {marca}" no aviso ao ganhador |

Campanhas legadas sem marca mantêm o remetente padrão (`MailerSend__FromName`) e `brandName` vazio (os modelos usam o texto neutro). E-mails do organizador não mudam. Detalhes em [`EMAILS.pt-BR.md`](EMAILS.pt-BR.md#remetente-e-marca).

---

## Painel

- **Menu "Marcas"** no grupo Campanhas do menu lateral (antes de "Campanhas"), rota `/brands`, protegida por `RequireAuth`.
- **Lista** (`Pages/BrandListPage`): cartões com logo, nome, site, número de campanhas, redes e o indicador "X de {max} marcas". No limite, "Nova marca" continua focável com a explicação. Menu de cada cartão: "Nova campanha com esta marca" (`/campaigns/new?brandId={id}`) e "Excluir marca" (com campanhas, abre um aviso informativo em vez da confirmação).
- **Formulário** (`Pages/BrandFormPage`, `/brands/new` e `/brands/:brandId`): Identidade (nome e logo), Site e contato (site, e-mail e "Mostrar o e-mail na página pública"), Perfis nas redes sociais (menu "Adicionar perfil" com as redes ainda não usadas, validação por domínio, Instagram normalizado) e Links extras (até 10). Sem e-mail confirmado, `/brands/new` mostra o mesmo aviso do construtor. `?add={network}` abre já com a linha da rede; `?from=builder` mantém a aba aberta depois de salvar.
- **Construtor** (`Pages/CampaignBuilderPage`):
  - passo Básico: seletor de marca (primeiro campo, cartões com logo); sem marcas, atalho "Cadastrar marca"; marca fixa (somente leitura, com o motivo) quando a campanha está publicada ou tem participantes; os atalhos para marcas abrem em nova aba e a lista é recarregada ao voltar;
  - passo Como pontuar: "Destino da tarefa" com "Perfil da marca" / "Site da marca" (padrão) × "Link de conteúdo", URL resolvida somente leitura, aviso de perfil ausente com atalho "Adicionar perfil de {rede} na marca" e a regra do link na dica;
  - passo Aparência: o upload de logo saiu; no lugar, o logo da marca somente leitura com "Editar marca";
  - passo Revisão: linha "Marca" (obrigatória para publicar).
- **Lista de campanhas** (feature 015): filtro "Marca" ("Todas as marcas" + marcas da conta), combinado com a busca e o status e guardado na URL (`?brand=`); aplicado no servidor. Veja [`DESEMPENHO.pt-BR.md`](DESEMPENHO.pt-BR.md#filtro-por-marca-na-lista).

Especificação visual completa em [`design/brands.md`](design/brands.md).

---

## Migração dos dados existentes

Migration EF **`20261211011449_Brands`** (`backend/Viralt.Infra/Migrations/`):

1. **Esquema**: colunas novas em `brands` (`website_url`, `contact_email`, `show_contact_email`, `updated_at`), tabela `brand_profiles`, `campaign_entries.use_brand_profile` (padrão `false`), índice único `ux_brands_user_slug (user_id, slug)` (slugs repetidos ganham `-{brand_id}` antes) e índice único parcial `ux_brand_profiles_brand_network`.
2. **Uma marca por conta** que tem campanhas sem marca e nenhuma marca: nome = nome do usuário (vazio → "Minha marca"), slug do nome (sem letras → `marca`), **sem logo** (o organizador escolhe depois). Contas sem campanhas começam sem marca.
3. **Campanhas vinculadas**: toda campanha sem marca vai para a marca do dono (a mais antiga, se ele já tinha marcas). Resultado: 100% das campanhas com marca.
4. **Perfil do Instagram** da marca = alvo da tarefa Seguir perfil (2) ou Visitar perfil (52) mais recente das campanhas dela.
5. **Tarefas convertidas**: tarefas 2/52 com o alvo igual a esse perfil passam a `use_brand_profile = true` e `target_url = NULL`. As demais tarefas ficam como estão (`use_brand_profile = false`, validadas pela regra da marca só quando forem editadas).
6. **Logo**: a migration da feature 014 não alterou `campaigns.logo_image` e a marca não recebeu logo. Depois, a feature 015 (`DiscardCampaignLegacyLogo`) descartou o logo legado de todas as campanhas: o logo exibido passou a ser só o da marca (veja [Logo](#logo)).

Todos os passos são idempotentes. As páginas públicas existentes continuaram mostrando os mesmos links e perfis. Contas que já tinham campanhas de empresas diferentes não perdem nada: todas ficam na marca migrada e a regra nova vale para o que for criado ou editado a partir daí.

O `Down` devolve o `target_url` às tarefas convertidas antes de remover as colunas; as marcas criadas e `campaigns.brand_id` ficam (são válidos no esquema anterior).

**Seed de desenvolvimento**: o `--seed` usa a marca da campanha `demo` (por exemplo, a criada pela migração) ou cria a marca "Demo", completando o site e o perfil de Instagram quando faltam, e vincula a campanha `demo` a ela; a tarefa "Visite nosso site" usa o site da marca (`useBrandProfile`).

---

## Endpoints

Todos com `[Authorize]` (JWT do painel ou token pessoal `vrt_pat_…`) e e-mail confirmado, escopados ao dono e ao time (matriz em [`TIMES.pt-BR.md`](TIMES.pt-BR.md#matriz-de-acesso)). Erros no formato `{ sucesso: false, mensagem, erros: [], code? }`.

| Método | Rota | Resposta | Erros |
|---|---|---|---|
| GET | `api/Brand/list` | `{ sucesso, brands: BrandInfo[], count, max }` (inclui marcas dos times; `count` só as próprias; `max` = limite do plano, `null` ilimitado) | — |
| GET | `api/Brand/get/{id}` | `{ sucesso, brand }` | `404` `BRAND_NOT_FOUND` |
| POST | `api/Brand/insert` | `{ sucesso, brand }` | `400` validação, `INVALID_BRAND_PROFILE`; `403` `EMAIL_NOT_CONFIRMED`, `PLAN_LIMIT_REACHED` (`limit: "brands"`) |
| POST | `api/Brand/update` | `{ sucesso, brand }` | `400` validação, `INVALID_BRAND_PROFILE`; `403` `ACCESS_WRITE_REQUIRED`; `404`; `409` `BRAND_PROFILE_IN_USE` (+ `campaigns`) |
| DELETE | `api/Brand/delete/{id}` | `{ sucesso, mensagem: "Marca excluída." }` | `403` `ACCESS_OWNER_REQUIRED`; `404`; `409` `BRAND_HAS_CAMPAIGNS` |
| GET | `api/Brand/networks` | `{ sucesso, networks: [{ network, name, domains[], entryTypes[], contentUrlHasProfile }] }` | — |

Corpo de `insert` / `update` (`BrandSaveInfo`; no `update`, inclua `brandId`):

```json
{
  "brandId": 1,
  "name": "Pontua",
  "logoImage": "campaigns/1/3f2a9c0d8e7b4a6f9c1d2e3f4a5b6c7d.png",
  "websiteUrl": "https://pontua.site",
  "contactEmail": "contato@pontua.site",
  "showContactEmail": false,
  "profiles": [
    { "network": 1, "url": "@pontua", "label": null },
    { "network": 99, "url": "https://apps.apple.com/app/id123", "label": "App Store" }
  ]
}
```

Mensagens de validação (`BrandValidator`): "Informe o nome da marca.", "O nome da marca pode ter no máximo 120 caracteres.", "Informe o site com http:// ou https:// (até 500 caracteres).", "Informe um e-mail de contato válido (até 260 caracteres).", "Rede social desconhecida.", "O endereço do perfil {rede} não é válido para essa rede.", "Informe no máximo um perfil por rede ({rede}).", "Cada link extra precisa de um rótulo de 1 a 80 caracteres.", "A marca pode ter no máximo 10 links extras."

Mudanças em endpoints existentes:

| Endpoint | Mudança |
|---|---|
| `POST api/Campaign/insert` | `brandId` obrigatório (`BRAND_REQUIRED`, `BRAND_NOT_FOUND`); `logoImage` não é gravado. Desde a feature 017, `403` `PLAN_LIMIT_REACHED` (`limit: "campaigns"`) acima do limite do plano do dono da marca (também no `duplicate`) |
| `POST api/Campaign/update` | Troca de `brandId` limitada (`BRAND_CHANGE_NOT_ALLOWED`, revalidação das tarefas); `logoImage` ignorado e gravado como `null` |
| `POST api/Campaign/duplicate/{id}` | Mantém a marca; a cópia não leva logo próprio |
| `GET api/Campaign/get/{id}` | Inclui `brand` e `canChangeBrand`; `logoImageUrl` = logo da marca |
| `GET api/Campaign/performance/{campaignId}` | Desempenho da campanha (feature 015, veja [`DESEMPENHO.pt-BR.md`](DESEMPENHO.pt-BR.md)) |
| `POST api/CampaignEntry/insert` / `update` | Campo `useBrandProfile`; erros `BRAND_PROFILE_MISSING` (`network`) e `URL_NOT_FROM_BRAND` |
| `GET api/CampaignEntry/list/{campaignId}` | `targetUrl` resolvido + `useBrandProfile` |

---

## Códigos de erro

| `code` | HTTP | Quando |
|---|---|---|
| `BRAND_REQUIRED` | 400 | Criar campanha sem `brandId` |
| `BRAND_NOT_FOUND` | 404 | Marca inexistente ou de outro organizador (leitura, edição, exclusão, vínculo com campanha) |
| `PLAN_LIMIT_REACHED` | 403 | Criar marca com a conta no limite do plano (`limit: "brands"`, com `current`, `max` e `requiredPlan`). Substituiu `BRAND_LIMIT_REACHED` na feature 017; o código fica em `BillingCodes` (veja [`PLANOS.pt-BR.md`](PLANOS.pt-BR.md#códigos-de-erro)) |
| `EMAIL_NOT_CONFIRMED` | 403 | Qualquer rota de marca com o e-mail da conta não confirmado (feature 016; antes, só criar marca ou campanha) |
| `ACCESS_WRITE_REQUIRED` | 403 | Membro do time sem gravação tenta editar a marca ou gravar nas campanhas dela |
| `ACCESS_OWNER_REQUIRED` | 403 | Membro do time tenta excluir a marca |
| `INVALID_BRAND_PROFILE` | 400 | Perfil com rede desconhecida, URL fora do domínio da rede, rede repetida, link extra sem rótulo ou mais de 10 links extras |
| `BRAND_HAS_CAMPAIGNS` | 409 | Excluir marca que tem qualquer campanha |
| `BRAND_PROFILE_IN_USE` | 409 | Remover ou trocar perfil, link extra ou site usado por tarefas (lista `campaigns`) |
| `BRAND_CHANGE_NOT_ALLOWED` | 409 | Trocar a marca de campanha publicada ou com participantes |
| `BRAND_PROFILE_MISSING` | 400 | Tarefa de perfil da marca sem o perfil da rede (ou sem site, tipo 1); traz `network` |
| `URL_NOT_FROM_BRAND` | 400 | Link de conteúdo fora do site, dos perfis e dos links extras da marca |

Os códigos ficam em `BrandCodes` (`backend/Viralt.DTO/Brand/BrandCodes.cs`) e passam sem mudança pelo MCP, exceto os `404`, que lá chegam como `NOT_FOUND`.

---

## MCP

A feature 014 acrescentou 5 ferramentas ao servidor MCP (que chegou a 47; hoje são **59**, veja [`MCP.pt-BR.md`](MCP.pt-BR.md)). Desde a feature 016, `brand_list` e `brand_get` incluem as marcas dos times da conta, com `owner` e `access`, e o token de um membro tem as mesmas permissões dele:

| Ferramenta | Tipo | Chamada na API |
|---|---|---|
| `brand_list` | Leitura | `GET api/Brand/list` (marcas, `count` e `max`) |
| `brand_get` | Leitura | `GET api/Brand/get/{id}` |
| `brand_create` | Escrita | `POST api/Brand/insert` |
| `brand_update` | Escrita (patch: lê a marca, mescla e salva inteira; `profiles` enviado substitui a lista) | `GET api/Brand/get/{id}` + `POST api/Brand/update` |
| `brand_delete` | Destrutiva | `DELETE api/Brand/delete/{id}` |

- `campaign_create` exige `brandId` (sem ele, o MCP responde `BRAND_REQUIRED` antes de chamar a API e orienta a usar `brand_list` ou `brand_create`); `campaign_update` aceita `brandId`.
- Os códigos `400` e `409` da API passam sem mudança; os `404` (como `BRAND_NOT_FOUND`) chegam como `NOT_FOUND`, como em todo o MCP.
- `entry_create` / `entry_update` aceitam `useBrandProfile`; `entry_types_catalog` explica perfil da marca × link de conteúdo.
- O catálogo de redes vai na descrição das ferramentas de marca; `GET api/Brand/networks` fica em `ToolRouteMap.Excluded` (dado de referência estático).
- Para um logo, envie antes com `image_upload_campaign` e passe a `key` em `logoImage`.

Detalhes em [`MCP.pt-BR.md`](MCP.pt-BR.md#marcas).

---

## Configuração

Não há configuração própria das marcas. O limite de marcas por conta, antes em `Brands__MaxPerUser` (`BRANDS_MAX_PER_USER`), vem do plano desde a feature 017 e fica no catálogo fixo `PlanCatalog` (`backend/Viralt.DTO/Billing/PlanCatalog.cs`); a chave saiu dos `appsettings`, do `.env.example`, do `docker-compose.yml` e do configmap. Veja [`PLANOS.pt-BR.md`](PLANOS.pt-BR.md).

---

## Referência para desenvolvimento

| Camada | Arquivo |
|---|---|
| DTOs, enum, catálogo e códigos | `backend/Viralt.DTO/Brand/` (`BrandInfo.cs`, `BrandNetwork.cs`, `BrandNetworks.cs`, `BrandCodes.cs`), `backend/Viralt.DTO/Campaign/CampaignBrandInfo.cs` |
| Limite de marcas e campanhas (plano) | `backend/Viralt.DTO/Billing/PlanCatalog.cs`, `backend/Viralt.Domain/Services/PlanLimitService.cs` |
| Modelos | `backend/Viralt.Domain/Models/Brand.cs`, `BrandProfile.cs` |
| Serviço e validador | `backend/Viralt.Domain/Services/BrandService.cs`, `backend/Viralt.Domain/Validators/BrandValidator.cs` |
| Regras de URL (pertence à marca, resolução do perfil) | `backend/Viralt.Domain/Services/BrandUrlRules.cs` |
| Campanha ↔ marca | `backend/Viralt.Domain/Services/CampaignService.cs` |
| Tarefas | `backend/Viralt.Domain/Services/CampaignEntryService.cs` |
| E-mails | `backend/Viralt.Domain/Services/EmailNotificationService.cs`, `backend/Viralt.Infra/AppServices/MailerSendAppService.cs` |
| Repositórios | `backend/Viralt.Infra/Repository/BrandRepository.cs`, `BrandProfileRepository.cs` |
| Migration | `backend/Viralt.Infra/Migrations/20261211011449_Brands.cs` |
| Endpoints | `backend/Viralt.API/Controllers/BrandController.cs` |
| GraphQL | `backend/Viralt.GraphQL/Public/Types/BrandPublicInfo.cs`, `backend/Viralt.GraphQL/Types/CampaignBrandExtension.cs`, `BrandDataLoaders.cs` |
| MCP | `backend/Viralt.Mcp/Tools/BrandTools.cs`, `Tools/ToolRouteMap.cs` |
| Frontend | `frontend/src/Pages/BrandListPage/`, `frontend/src/Pages/BrandFormPage/`, `frontend/src/Pages/CampaignBuilderPage/` |
| Testes | `backend/Viralt.Tests/Domain/Services/BrandServiceTests.cs`, `BrandUrlRulesTests.cs`, `CampaignBrandTests.cs`, `EntryBrandProfileTests.cs`, `EmailBrandSenderTests.cs`, `backend/Viralt.Tests/API/Controllers/BrandControllerTests.cs`, `backend/Viralt.Tests/GraphQL/Public/CampaignBrandPublicTests.cs`, `backend/Viralt.Mcp.Tests/Tools/BrandToolsTests.cs` |
| Design | `docs/design/brands.md` |
| Especificação | `specs/014-brands/` |
