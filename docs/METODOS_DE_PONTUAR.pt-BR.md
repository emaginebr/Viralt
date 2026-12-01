# Métodos de pontuar

> Como funcionam as tarefas que dão pontos ao participante: campos, regras do servidor, catálogo de ações, fluxo de criação em 7 passos e preview.

**Created:** 2026-12-01
**Last Updated:** 2026-12-01

---

## Sumário

1. [Conceito](#conceito)
2. [Campos de um método de pontuar](#campos-de-um-método-de-pontuar)
3. [Regras de cumprimento](#regras-de-cumprimento)
4. [Publicação exige ao menos uma tarefa](#publicação-exige-ao-menos-uma-tarefa)
5. [Catálogo de ações](#catálogo-de-ações)
6. [Como habilitar uma ação nova](#como-habilitar-uma-ação-nova)
7. [Fluxo de criação em 7 passos](#fluxo-de-criação-em-7-passos)
8. [Preview da página da campanha](#preview-da-página-da-campanha)
9. [Referência para desenvolvimento](#referência-para-desenvolvimento)

---

## Conceito

Numa campanha Viralt, o **participante ganha pontos cumprindo tarefas** definidas pelo organizador: visitar uma página, seguir um perfil, indicar amigos etc. Cada tarefa é um **método de pontuar** (no SweepWidget, *entry method*). Ela diz o que o participante precisa fazer e quantos pontos ele ganha ao fazer.

**Pontos e entradas são a mesma unidade.** Cada ponto vale uma entrada no sorteio e soma no ranking. Quanto mais pontos, mais chances no sorteio ou melhor posição no ranking, conforme o tipo da campanha.

O catálogo tem 49 ações, que serão liberadas aos poucos. Nesta versão, só **Visitar página** está disponível. A estrutura comum (campos e regras) vale para todas as ações e não muda quando uma ação nova for liberada.

---

## Campos de um método de pontuar

### Campos comuns (todas as ações)

| Campo no construtor | Campo na API (`CampaignEntryDefinitionInfo`) | Coluna (`campaign_entries`) | Regra |
|---|---|---|---|
| **Rótulo** | `title` | `title` | Texto exibido ao participante. Obrigatório, até 300 caracteres. Vem preenchido com o texto padrão da ação (para Visitar página: "Visite nosso site") |
| **Pontos** | `entries` | `entries` | Inteiro ≥ 1. Padrão 1 |
| **Diária** | `daily` | `daily` | Se marcada, pode ser cumprida uma vez por dia. Se não, uma vez só |
| **Obrigatória** | `mandatory` | `mandatory` | O participante precisa cumpri-la antes das outras |
| **Liberar após N pontos** | `unlockAfterPoints` | `unlock_after_points` | Inteiro ≥ 0. `0` = liberada desde o início. Precisa ser `0` se a tarefa for obrigatória |

A **ordem** das tarefas (`sortOrder`, definida pelos botões Subir e Descer e gravada com `POST api/CampaignEntry/reorder`) é a mesma na página pública e no preview.

### Campo próprio de "Visitar página"

| Campo | API | Coluna | Regra |
|---|---|---|---|
| **URL** | `targetUrl` | `target_url` | Obrigatória, absoluta, com esquema `http` ou `https` e até 500 caracteres |

Ao clicar em "Visitar página", a URL abre em nova aba e os pontos são creditados. Não há verificação real da visita: abrir o link conta como cumprido (mesmo comportamento do SweepWidget).

### Validação no servidor

O `CampaignEntryValidator` (FluentValidation) roda em `insert` e `update` e responde `400` quando:

- o `entryType` não está habilitado (`entryType: tipo de ação indisponível`);
- o `title` está vazio ou tem mais de 300 caracteres;
- `entries < 1`;
- `unlockAfterPoints < 0`;
- `mandatory` é `true` e `unlockAfterPoints > 0`;
- a ação é Visitar página e a `targetUrl` está ausente, não é absoluta, não usa http/https ou tem mais de 500 caracteres.

Tarefa ou campanha de outro organizador responde `404`.

O construtor também mostra um **aviso** (que não bloqueia) quando o desbloqueio de uma tarefa é maior que a soma dos pontos das demais: essa tarefa nunca seria liberada.

### Alterações depois de publicada

- **Mudar os pontos** de uma tarefa vale só para os cumprimentos novos. Cada cumprimento guarda os pontos ganhos naquele momento (`client_entries.entries_earned`).
- **Remover** uma tarefa já cumprida mantém os pontos já ganhos. Os registros de cumprimento ficam com o FK nulo, e o total do participante não muda.

---

## Regras de cumprimento

O participante cumpre uma tarefa com `POST api/Public/complete-entry` (anônimo), enviando o **token secreto** dele:

```json
{ "token": "<token secreto>", "entryId": 45, "entryValue": null }
```

As regras ficam no servidor (`EntryCompletionService`), não só na interface. São avaliadas **nesta ordem**, e a primeira que falha define a recusa:

1. **Corpo da requisição presente.**
2. **Participante válido**, achado só pelo token secreto. O código público de indicação (`referral_token`) não é aceito.
3. **Tarefa da mesma campanha** do participante. Uma tarefa de outra campanha é tratada como inexistente.
4. **Campanha aberta**: publicada, com `status` diferente de 3 (encerrada), 4 (pausada) e 5 (arquivada), e com o horário atual entre `startTime` e `endTime`.
5. **Tipo de ação habilitado** (`EntryActionTypes.Enabled`).
6. **Obrigatórias primeiro**: se a tarefa não é obrigatória e existe uma obrigatória ainda não cumprida, a tarefa é recusada. Uma obrigatória de **tipo desabilitado não bloqueia**, porque ninguém consegue cumpri-la.
7. **Desbloqueio**: se o total de pontos do participante é menor que `unlockAfterPoints`, a tarefa está bloqueada. A resposta traz `pointsMissing` (quantos pontos faltam).
8. **Única ou diária**:
   - tarefa não diária já cumprida é recusada;
   - tarefa diária já cumprida **no mesmo dia-calendário** é recusada. O dia vira à meia-noite no **fuso da campanha** (`campaigns.timezone`, IANA). Sem fuso, ou com fuso desconhecido, vale `America/Sao_Paulo`.

Se tudo passa, o servidor grava o cumprimento (`client_entries`) e soma os pontos em `clients.total_entries` num único `SaveChanges`.

### Respostas

Sucesso (`200`):

```json
{ "sucesso": true, "entriesEarned": 3, "totalEntries": 8, "completedAt": "2026-12-01T14:03:00" }
```

Recusa (`200` com `sucesso: false` e o campo `code`, que o frontend traduz pela chave `entryMethod.errors.<code>`):

| `code` | Quando |
|---|---|
| `invalid_request` | Corpo vazio |
| `client_not_found` | Token inválido (inclui o uso do `referral_token`) |
| `entry_not_found` | Tarefa inexistente ou de outra campanha |
| `campaign_closed` | Campanha não publicada, com status 3, 4 ou 5, antes de `startTime` ou depois de `endTime` |
| `entry_type_unavailable` | Tipo de ação não habilitado |
| `mandatory_pending` | Existe obrigatória (de tipo habilitado) não cumprida e a tarefa não é obrigatória |
| `locked` | Total de pontos menor que `unlockAfterPoints` (com `pointsMissing`) |
| `already_completed` | Tarefa não diária já cumprida |
| `already_completed_today` | Tarefa diária já cumprida hoje, no fuso da campanha |

### Diagrama do cumprimento de tarefa

```mermaid
flowchart TD
    start(["Participante clica em Visitar página"]) --> open["Frontend abre a URL em nova aba"]
    open --> post["POST api/Public/complete-entry"]
    post --> body{"Corpo presente?"}
    body -- não --> r0["invalid_request"]
    body -- sim --> client{"Token secreto válido?"}
    client -- não --> r1["client_not_found"]
    client -- sim --> entry{"Tarefa existe e é da mesma campanha?"}
    entry -- não --> r2["entry_not_found"]
    entry -- sim --> openc{"Campanha aberta?<br/>publicada, status fora de 3/4/5, dentro do período"}
    openc -- não --> r3["campaign_closed"]
    openc -- sim --> type{"Tipo habilitado?"}
    type -- não --> r4["entry_type_unavailable"]
    type -- sim --> mand{"Tarefa não obrigatória e há obrigatória<br/>de tipo habilitado pendente?"}
    mand -- sim --> r5["mandatory_pending"]
    mand -- não --> lock{"Total de pontos menor que unlockAfterPoints?"}
    lock -- sim --> r6["locked + pointsMissing"]
    lock -- não --> prev{"Já cumprida antes?"}
    prev -- não --> credit
    prev -- sim --> daily{"É diária?"}
    daily -- não --> r7["already_completed"]
    daily -- sim --> today{"Cumprida hoje no fuso da campanha?<br/>fallback America/Sao_Paulo"}
    today -- sim --> r8["already_completed_today"]
    today -- não --> credit["Grava client_entries e soma clients.total_entries<br/>num único SaveChanges"]
    credit --> ok(["sucesso: entriesEarned, totalEntries, completedAt"])
```

### Estados da tarefa na página pública

O frontend (`frontend/src/Services/entryMethodState.ts`) reflete as mesmas regras para mostrar o estado de cada cartão. O primeiro estado que se aplica vence:

| Estado | Condição | Botão / texto de apoio |
|---|---|---|
| `closed` | Campanha fora do período ou encerrada | Desabilitado, "Campanha encerrada" |
| `waitingMandatory` | Tarefa não obrigatória e existe obrigatória não cumprida | Desabilitado, "Conclua as tarefas obrigatórias primeiro" |
| `locked` | Total de pontos menor que o desbloqueio | Desabilitado com cadeado, "Faltam N pontos para liberar" |
| `doneToday` | Diária já cumprida hoje (fuso da campanha) | "Concluída hoje", "Disponível de novo amanhã" |
| `done` | Não diária já cumprida | "Concluída" |
| `available` | Caso contrário | "Visitar página" habilitado |

Um visitante não inscrito que toca numa tarefa é levado ao formulário de inscrição, com a dica "Inscreva-se para ganhar pontos".

---

## Publicação exige ao menos uma tarefa

Uma campanha só pode ser **publicada** se tiver ao menos um método de pontuar.

- `POST api/Campaign/insert` com `isPublished: true` é sempre recusado, porque uma campanha nova ainda não tem tarefas.
- `POST api/Campaign/update` com `isPublished: true`, numa campanha que **não estava publicada** e não tem tarefas, responde:

```json
{ "sucesso": false, "mensagem": "A campanha precisa de ao menos um método de pontuar para ser publicada." }
```

Campanhas antigas, já publicadas sem tarefas, continuam editáveis. Por isso o construtor cria a campanha com `isPublished: false`, salva as tarefas e os prêmios e só então publica com `update`.

---

## Catálogo de ações

Os valores de `EntryActionType` são **fixos e nunca reutilizados**: ficam gravados como inteiro em `campaign_entries.entry_type`. No modal "Escolher ação" do construtor, as ações aparecem agrupadas por categoria (Redes sociais, Engajamento, Compras, Outros). Só as disponíveis são selecionáveis; as demais aparecem com o selo "Em breve".

**Status nesta versão: só Visitar página (`1`) está disponível.**

| Valor | `EntryActionType` | Nome (pt) | Categoria | Status |
|---|---|---|---|---|
| 1 | `VisitPage` | Visitar página | Engajamento | **Disponível** |
| 2 | `InstagramFollow` | Seguir no Instagram | Redes sociais | Em breve |
| 3 | `ReferAFriend` | Indicar amigos | Engajamento | Em breve |
| 4 | `NewsletterSubscription` | Assinar a newsletter | Engajamento | Em breve |
| 5 | `UploadFile` | Enviar arquivo | Engajamento | Em breve |
| 6 | `CreateYourOwn` | Ação personalizada | Outros | Em breve |
| 7 | `BonusFormField` | Pergunta bônus | Engajamento | Em breve |
| 8 | `SecretCode` | Código secreto | Engajamento | Em breve |
| 9 | `Facebook` | Facebook | Redes sociais | Em breve |
| 10 | `YouTube` | YouTube | Redes sociais | Em breve |
| 11 | `TikTok` | TikTok | Redes sociais | Em breve |
| 12 | `X` | X (Twitter) | Redes sociais | Em breve |
| 13 | `Pinterest` | Pinterest | Redes sociais | Em breve |
| 14 | `ShopifyPurchase` | Compra na Shopify | Compras | Em breve |
| 15 | `WooCommercePurchase` | Compra no WooCommerce | Compras | Em breve |
| 16 | `ManualPurchase` | Compra manual | Compras | Em breve |
| 17 | `Threads` | Threads | Redes sociais | Em breve |
| 18 | `Twitch` | Twitch | Redes sociais | Em breve |
| 19 | `LinkedIn` | LinkedIn | Redes sociais | Em breve |
| 20 | `Telegram` | Telegram | Redes sociais | Em breve |
| 21 | `BlogComment` | Comentar no blog | Engajamento | Em breve |
| 22 | `CryptoWallet` | Carteira de criptomoedas | Outros | Em breve |
| 23 | `Discord` | Discord | Redes sociais | Em breve |
| 24 | `DownloadApp` | Baixar o app | Engajamento | Em breve |
| 25 | `LeaveReview` | Deixar avaliação | Engajamento | Em breve |
| 26 | `Bluesky` | Bluesky | Redes sociais | Em breve |
| 27 | `Kick` | Kick | Redes sociais | Em breve |
| 28 | `Reddit` | Reddit | Redes sociais | Em breve |
| 29 | `Spotify` | Spotify | Redes sociais | Em breve |
| 30 | `SoundCloud` | SoundCloud | Redes sociais | Em breve |
| 31 | `Tumblr` | Tumblr | Redes sociais | Em breve |
| 32 | `Medium` | Medium | Redes sociais | Em breve |
| 33 | `Etsy` | Etsy | Outros | Em breve |
| 34 | `Eventbrite` | Eventbrite | Outros | Em breve |
| 35 | `Rss` | Feed RSS | Outros | Em breve |
| 36 | `Patreon` | Patreon | Redes sociais | Em breve |
| 37 | `Steam` | Steam | Redes sociais | Em breve |
| 38 | `Snapchat` | Snapchat | Redes sociais | Em breve |
| 39 | `Ebay` | eBay | Outros | Em breve |
| 40 | `Podcast` | Podcast | Redes sociais | Em breve |
| 41 | `Bandcamp` | Bandcamp | Redes sociais | Em breve |
| 42 | `Substack` | Substack | Redes sociais | Em breve |
| 43 | `Crowdfunding` | Financiamento coletivo | Outros | Em breve |
| 44 | `ProductHunt` | Product Hunt | Outros | Em breve |
| 45 | `Vimeo` | Vimeo | Redes sociais | Em breve |
| 46 | `Survey` | Pesquisa | Engajamento | Em breve |
| 47 | `LoyaltyBonus` | Bônus de fidelidade | Outros | Em breve |
| 48 | `Goodreads` | Goodreads | Redes sociais | Em breve |
| 49 | `AddToCalendar` | Adicionar à agenda | Engajamento | Em breve |

Os valores 2 e 3 coincidem com tarefas do seed antigo (Instagram e indicação). Tarefas existentes desses tipos continuam no banco, mas não podem ser criadas, editadas nem cumpridas até o tipo ser habilitado. O seed de desenvolvimento cria só Visitar página.

---

## Como habilitar uma ação nova

Cada ação nova terá a própria especificação (campos próprios, verificação, texto do botão). Os pontos de alteração no código são sempre estes:

| # | Onde | O que fazer | Responsável |
|---|---|---|---|
| 1 | `backend/Viralt.DTO/Campaign/EntryActionType.cs` (enum) | Usar o valor que já existe. Nunca renumerar nem reutilizar um valor | `dotnet-developer` |
| 2 | `EntryActionTypes.Enabled`, no mesmo arquivo | Incluir o tipo no conjunto. Isso libera o `insert`/`update` e o `complete-entry` | `dotnet-developer` |
| 3 | `backend/Viralt.Domain/Validators/CampaignEntryValidator.cs` | Adicionar um bloco `When(x => x.EntryType == (int)EntryActionType.<Tipo>, ...)` com as regras dos campos próprios. Se a ação precisar de verificação (por exemplo, código secreto), tratar `entryValue` no `EntryCompletionService` | `dotnet-developer` |
| 4 | `frontend/src/Services/entryActionCatalog.ts` | Incluir o tipo em `ENABLED_TYPES` (espelho do backend) e, se houver campos próprios, em `EXTRA_FIELDS`. Novos campos entram em `EntryActionExtraField` (`frontend/src/types/entryAction.ts`), na validação (`entryMethodValidation.ts`) e no passo do construtor | `react-developer` |
| 5 | `frontend/public/locales/{pt,en,es}/translation.json` | Conferir `entryActions.<key>.name` e `defaultLabel` e adicionar os textos novos (rótulos dos campos, botão do cartão) nos três idiomas | `react-developer` |
| 6 | Testes | Cobrir validador, `EntryCompletionService` e catálogo/estados no frontend | `qa-developer` |

Se a ação precisar de uma coluna nova em `campaign_entries`, ela entra por migration EF Core, seguindo as convenções do banco (`snake_case`).

---

## Fluxo de criação em 7 passos

O construtor de campanhas (`CampaignBuilderPage`) segue esta ordem:

| # | Passo | Opcional | Conteúdo |
|---|---|---|---|
| 1 | Informações básicas | Não | Título, slug, descrição, imagem, tipo da campanha, datas e fuso, senha |
| 2 | **Métodos de pontuar** | Não | Lista de tarefas (veja abaixo) |
| 3 | Prêmios | Não | Lista de prêmios |
| 4 | Login | Sim | Campos pedidos na inscrição (nome, e-mail, telefone) e verificação de e-mail. Padrão: nome e e-mail obrigatórios, sem verificação |
| 5 | Aparência | Sim | Cores, tema e demais campos visuais |
| 6 | Configurações | Sim | Rastreamento, e-mail de boas-vindas, proteção (VPN e países), termos, redirecionamento |
| 7 | Revisar e publicar | — | Resumo de cada passo com o atalho "Editar", pendências e o botão Publicar |

```mermaid
flowchart LR
    s1["1. Informações básicas"] --> s2["2. Métodos de pontuar"]
    s2 --> s3["3. Prêmios"]
    s3 --> s4["4. Login<br/>(opcional)"]
    s4 --> s5["5. Aparência<br/>(opcional)"]
    s5 --> s6["6. Configurações<br/>(opcional)"]
    s6 --> s7["7. Revisar e publicar"]
```

- Os passos opcionais têm o selo "Opcional" e nunca bloqueiam o botão "Próximo". Se forem pulados, valem os padrões.
- **Pendências que impedem a publicação**: título vazio, nenhuma tarefa, tarefa inválida e nenhum prêmio (em campanha de sorteio). Cada pendência é um link para o passo correspondente.

### Passo "Métodos de pontuar"

1. Sem tarefas, o passo explica que o participante ganha pontos cumprindo tarefas e mostra o botão **Adicionar método de pontuar**.
2. O botão abre o modal **Escolher ação**, com o catálogo agrupado por categoria.
3. Escolher "Visitar página" adiciona um item à lista com Rótulo, Pontos, URL, Diária, Obrigatória e Liberar após N pontos. "Liberar após N pontos" fica desabilitado quando Obrigatória está marcada.
4. Cada item tem os botões Subir, Descer e Remover. Remover uma tarefa já salva pede confirmação.
5. Erros e avisos aparecem junto do campo: URL inválida, pontos menores que 1 e desbloqueio inalcançável (só aviso).

---

## Preview da página da campanha

Em todos os passos, o organizador vê um preview da página pública, montado a partir dos dados **ainda não salvos** (campanha, prêmios e tarefas na ordem da lista).

- O preview usa o mesmo componente da página pública (`CampaignPageView`) em `mode="preview"`. Os botões ficam inertes: o preview não chama a API, não cria inscrições e não credita pontos.
- **Telas a partir de 1280 px**: o preview fica numa coluna fixa à direita do formulário, dentro de uma moldura de celular de 375 px.
- **Telas menores**: o botão **Ver preview** abre o preview num modal em tela cheia. O modal fecha com `Esc` ou com o botão Fechar, e o foco volta ao botão.
- As alterações aparecem no preview em até 1 segundo.

A página pública (`/c/:slug`) é mobile-first: uma coluna centralizada, cartões de tarefa com botão de largura total e altura mínima de 44 px. No painel, o ícone de olho da lista de campanhas abre essa página em nova aba.

---

## Referência para desenvolvimento

### API do organizador (`api/CampaignEntry`, autenticada e filtrada pelo dono)

| Método | Rota | Descrição |
|---|---|---|
| POST | `/api/CampaignEntry/insert` | Cria uma tarefa |
| POST | `/api/CampaignEntry/update` | Altera uma tarefa |
| POST | `/api/CampaignEntry/reorder` | Grava a ordem das tarefas |
| DELETE | `/api/CampaignEntry/delete/{id}` | Remove uma tarefa (os cumprimentos são mantidos) |

Exemplo de corpo de `insert`/`update`:

```json
{
  "entryId": 0,
  "campaignId": 12,
  "entryType": 1,
  "title": "Visite nosso site",
  "entries": 3,
  "daily": false,
  "mandatory": false,
  "unlockAfterPoints": 0,
  "targetUrl": "https://exemplo.com",
  "sortOrder": 0
}
```

### GraphQL

- **Admin**: `campaignById(campaignId) { campaignEntries { entryId entryType title entries daily mandatory unlockAfterPoints sortOrder targetUrl icon } }`, filtrado pelo dono.
- **Público**: `campaign(slug) { campaignEntries { entryId entryType title entries daily mandatory unlockAfterPoints sortOrder targetUrl icon instructions } }`.
- **Participante**: `myEntries(token)` devolve todas as linhas de cumprimento (`entryId`, `completedAt`, `entriesEarned`, `status`). Uma tarefa diária pode ter várias linhas.

### Dados

```mermaid
erDiagram
    campaigns ||--o{ campaign_entries : "tem"
    campaigns ||--o{ clients : "tem"
    clients ||--o{ client_entries : "cumpre"
    campaign_entries ||--o{ client_entries : "é cumprida em"

    campaign_entries {
        bigint entry_id PK
        bigint campaign_id FK
        int entry_type
        varchar title
        int entries
        bool daily
        bool mandatory
        int unlock_after_points
        int sort_order
        varchar target_url
    }
    client_entries {
        bigint client_entry_id PK
        bigint client_id FK
        bigint entry_id FK
        timestamp completed_at
        int entries_earned
    }
```

- `client_entries` é 1:N com `campaign_entries`: uma tarefa diária gera uma linha por dia cumprido. Há um índice em `(client_id, entry_id)`.
- `completed_at` é gravado em UTC (`timestamp without time zone`). A comparação de "mesmo dia" converte para o fuso da campanha.

### Arquivos principais

| Camada | Arquivo |
|---|---|
| Catálogo (backend) | `backend/Viralt.DTO/Campaign/EntryActionType.cs` |
| Validação | `backend/Viralt.Domain/Validators/CampaignEntryValidator.cs` |
| Regras de cumprimento | `backend/Viralt.Domain/Services/EntryCompletionService.cs` |
| Publicação | `backend/Viralt.Domain/Services/CampaignService.cs` |
| Catálogo (frontend) | `frontend/src/Services/entryActionCatalog.ts` |
| Estados do cartão | `frontend/src/Services/entryMethodState.ts` |
| Validação do construtor | `frontend/src/Services/entryMethodValidation.ts` |
| Cartão da tarefa | `frontend/src/Components/EntryMethodCard/index.tsx` |
| Especificação da feature | `specs/005-campaign-entry-methods/` |
