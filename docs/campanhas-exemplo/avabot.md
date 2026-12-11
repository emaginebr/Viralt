# Campanha de teste: AvaBot

> Especificação completa de uma campanha de **teste** (dados fictícios) do produto AvaBot, pronta para ser criada pelo servidor MCP do Viralt depois de aprovada.

**Created:** 2026-12-10
**Last Updated:** 2026-12-11

---

> **Status: aguardando revisão.** Nada foi criado ainda. Depois da aprovação, a campanha é criada
> como **rascunho** pelo roteiro da seção 7; a publicação (`campaign_set_published`) só acontece com
> uma segunda autorização explícita.

**Legenda de dados:** **[real]** = existe no produto (README/docs do AvaBot); **[fictício]** = inventado
para o teste e precisa ser trocado antes de qualquer uso real.

## Sumário

1. [Resumo](#1-resumo)
2. [Dados da campanha](#2-dados-da-campanha)
3. [Identidade visual](#3-identidade-visual)
4. [Métodos de pontuar](#4-métodos-de-pontuar)
5. [Prêmios](#5-prêmios)
6. [Campos extras de cadastro](#6-campos-extras-de-cadastro)
7. [Roteiro de criação via MCP](#7-roteiro-de-criação-via-mcp)
8. [Checklist de revisão](#8-checklist-de-revisão)
9. [Limitações encontradas](#9-limitações-encontradas)

---

## 1. Resumo

| Item | Valor |
|---|---|
| Produto | **AvaBot** [real]: plataforma de agentes de chatbot com IA e base de conhecimento (RAG), atendendo no WhatsApp, no Telegram, no widget do site e no chat do painel. Planos por agente: Gratuito, Basic (R$ 120), Pro (R$ 199), Business (R$ 399), Business + BI (R$ 990) e Max (R$ 2.500) por mês, com 20% de desconto no anual |
| Objetivo | Gerar cadastros qualificados (donos de pequenos negócios, agências e times de atendimento), seguidores no Instagram e público para uma live de demonstração |
| Público | Empreendedores e gestores de atendimento/vendas no Brasil que querem um agente de IA no WhatsApp ou no site |
| Mecânica | **Sorteio por pontos** (`entryType` 1, giveaway): cada ponto vale uma entrada no sorteio |
| Período | **11/01/2027 09:00** a **07/02/2027 23:59** (horário de Brasília), 28 dias |
| `startTime` (UTC) | `2027-01-11T12:00:00Z` |
| `endTime` (UTC) | `2027-02-08T02:59:00Z` |
| Idioma (`language`) | `pt` |
| Fuso (`timezone`) | `America/Sao_Paulo` (UTC−3, sem horário de verão) |
| Ganhadores (`winnerCount`) | `8` (soma das unidades dos prêmios: 1 + 2 + 5) |

---

## 2. Dados da campanha

### Marca (criar ou escolher antes da campanha)

Desde a feature 014, toda campanha pertence a uma **marca**, e o logo, o site e os perfis sociais
vêm dela (veja [`../MARCAS.pt-BR.md`](../MARCAS.pt-BR.md)). Antes do `campaign_create`, use a marca
**AvaBot** da conta (`brand_list`) ou crie-a com `brand_create`:

| Campo (`brand_create`) | Valor | Observação |
|---|---|---|
| `name` | `AvaBot` | Aparece na página ("por AvaBot") e no remetente dos e-mails aos participantes ("AvaBot via Viralt") |
| `logoImage` | chave de `logo-claro.png` (passo 1a) | O logo é da marca, não da campanha (seção 3) |
| `websiteUrl` | `https://avabot.net` **[real]** | Obrigatório para a tarefa 1 (Visitar página), cujo link precisa ser do site da marca |
| `contactEmail` | *(não enviar)* | Opcional; se informado, vira o reply-to dos e-mails aos participantes |
| `showContactEmail` | `false` | |
| `profiles` | `[{ "network": 1, "url": "@avabot.exemplo" }]` **[fictício]** | Instagram da marca, normalizado para `https://www.instagram.com/avabot.exemplo/`. As tarefas 2 (seguir) e 3 (comentar no post) dependem dele |

Se a marca já existir sem o Instagram ou o site, complete-a com `brand_update` (`profiles` substitui
a lista inteira: inclua os perfis que já existem). A conta tem limite de marcas (`count`/`max` em
`brand_list`); criar uma marca nova acima dele falha com `BRAND_LIMIT_REACHED`.

### Campanha

Argumento `campaign` de `campaign_create` (nomes de `CampaignInput` / `CampaignInfo`). As chaves de
imagem (`topImage`, `bgImage`) vêm dos uploads do passo 1 do roteiro; o `brandId`, da marca acima.

| Campo | Valor | Observação |
|---|---|---|
| `brandId` | id da marca AvaBot | **Obrigatório** (`BRAND_REQUIRED` sem ele). Fica fixo depois de publicar ou ter participantes |
| `title` | `Sorteio AvaBot 2027: ganhe 12 meses do plano Business` | ≤ 260 caracteres |
| `slug` | `sorteio-avabot-2027` | Endereço público `/c/sorteio-avabot-2027`. Conferir antes se está livre (passo 0 do roteiro) |
| `description` | Texto abaixo | **Texto puro**: a página exibe com `whitespace-pre-line` (quebras de linha valem, HTML não é interpretado). Mostra 3 linhas e "Ver mais" |
| `entryType` | `1` | Sorteio (padrão do MCP) |
| `status` | `2` | Padrão do MCP e do painel (ativa); a visibilidade é controlada pela publicação |
| `startTime` / `endTime` | `2027-01-11T12:00:00Z` / `2027-02-08T02:59:00Z` | ISO 8601 UTC. O `endTime` é necessário para a tarefa de agenda sem fim próprio (aqui ela tem fim próprio, mas o término é recomendado de qualquer forma) |
| `timezone` | `America/Sao_Paulo` | Usado nas tarefas diárias e nas datas exibidas |
| `language` | `pt` | Página pública e e-mails ao participante |
| `winnerCount` | `8` | |
| `nameRequired` | `true` | |
| `emailRequired` | `true` | Ligado automaticamente por `requireEmailVerification` |
| `phoneRequired` | `false` | |
| `requireEmailVerification` | `true` | Até confirmar o e-mail, só a tarefa 50 pode ser cumprida (`EMAIL_NOT_CONFIRMED` nas demais) e a indicação só credita quando os dois lados confirmam (antifraude) |
| `password` | *(não enviar)* | Sem senha |
| `welcomeEmailEnabled` | `true` | Com a verificação ligada, o link de confirmação vai dentro deste mesmo e-mail |
| `welcomeEmailSubject` | `Você está no Sorteio AvaBot 2027!` | ≤ 260 caracteres |
| `welcomeEmailBody` | Texto abaixo | Texto puro (o HTML é escapado; quebras de linha viram `<br>`). O e-mail já leva o link de indicação do participante |
| `themePrimaryColor` | `#1f45f1` | Paleta A (seção 3) |
| `themeBgColor` | `#0f1430` | Paleta A |
| `themeSecondaryColor` | `#90b8ff` | Gravada e mostrada no painel; a página pública atual não usa (ver seção 9) |
| `logoImage` | *(não enviar)* | O logo é sempre o da marca; a API ignora `logoImage` de campanha (criação, edição e duplicação) |
| `topImage` | chave de `topo.png` | Seção 3 |
| `bgImage` | chave de `fundo-1.png` | Seção 3 |
| `bgImageMode` | `3` | Fixa ao rolar |
| `bgOverlay` | `1` | Leve (35%) |
| `termsUrl` | *(não enviar)* | Não há página de regulamento real; as regras resumidas estão na descrição. Se quiser o bloco "Regulamento" na página, informe uma URL real antes da criação |
| `geoCountries`, `blockVpn`, `minAge` | *(não enviar)* | Gravados pela API, mas sem efeito no fluxo público atual (seção 9) |
| `redirectUrl`, `youtubeUrl`, `customCss`, `themeFont`, `gaTrackingId`, `fbPixelId`, `tiktokPixelId`, `gtmId` | *(não enviar)* | Não usados neste teste |

### `description`

```text
Concorra a 12 meses do plano Business do AvaBot e coloque um agente de IA com a sua base de conhecimento para atender no WhatsApp, no Telegram e no site.

Como participar: cadastre-se com nome e e-mail, confirme o e-mail e cumpra as tarefas. Cada ponto vale uma entrada no sorteio: quanto mais tarefas, mais chances.

Regras resumidas
- Campanha de TESTE, com dados fictícios.
- Válida de 11/01/2027 às 09:00 até 07/02/2027 às 23:59 (horário de Brasília).
- Um cadastro por e-mail; é preciso confirmar o e-mail para pontuar.
- As tarefas do Instagram funcionam por sistema de honra. Participações falsas ou automatizadas podem ser desclassificadas.
- Os ganhadores são avisados por e-mail até 14/02/2027. Os planos são ativados em um agente da conta do ganhador.
```

### `welcomeEmailBody`

```text
Que bom ter você no Sorteio AvaBot 2027!

Cada tarefa cumprida na página da campanha vale pontos, e cada ponto é uma entrada no sorteio. Não esqueça da live de 27/01 às 19h: o código secreto que vale 10 pontos é revelado ao vivo.

Indique amigos com o seu link abaixo: cada amigo que se cadastrar e confirmar o e-mail vale 5 pontos para você.

Equipe AvaBot
```

---

## 3. Identidade visual

Fonte: [`paletas.md`](paletas.md) (seção AvaBot). Recomendada: **A. Rede noturna**.

| Campo | Paleta A (recomendada) | Paleta B — Conversa clara | Paleta C — Índigo elétrico |
|---|---|---|---|
| `themePrimaryColor` | `#1f45f1` (texto branco 6,60:1) | `#1833de` (branco 8,18:1) | `#5c91ff` (texto tinta 6,36:1) |
| `themeBgColor` | `#0f1430` (tom escuro) | `#eef4ff` (tom claro) | `#141b56` (tom escuro) |
| `themeSecondaryColor` (apoio) | `#90b8ff` | `#3668fc` | `#bdd4ff` |
| `bgImage` | `avabot/fundo-1.png` | `avabot/fundo-2.png` | `avabot/fundo-1.png` |
| `bgImageMode` | `3` Fixa ao rolar | `1` Cobrir | `1` Cobrir |
| `bgOverlay` | `1` Leve | `1` Leve | `2` Médio |
| `logoImage` **da marca** | `avabot/logo-claro.png` | `avabot/logo.png` | `avabot/logo-claro.png` |
| `topImage` | `avabot/topo.png` | `avabot/topo.png` | `avabot/topo.png` |

- O logo é da **marca**: escolher a paleta B troca o logo da marca AvaBot, e isso vale para todas as
  campanhas dela, não só para esta.

- Ressalva da paleta A: a primária tem só 2,73:1 contra o fundo. O botão continua legível (texto
  branco passa AA), mas não use a cor primária como único sinal de um estado.
- **Não use o modo 2 (Tile)**: as imagens são 1920×1080 e não foram desenhadas para repetir.

### Imagens

| Arquivo | Campo que recebe a chave | Uso |
|---|---|---|
| [`avabot/logo-claro.png`](avabot/logo-claro.png) | `logoImage` (**marca**) | Logo com texto branco, para o fundo escuro |
| [`avabot/topo.png`](avabot/topo.png) | `topImage` (campanha) | Capa 1200×400; também é a imagem de compartilhamento (`og:image`) |
| [`avabot/fundo-1.png`](avabot/fundo-1.png) | `bgImage` (campanha) | Fundo: grafo de nós e balões nas laterais, centro escuro |
| [`avabot/mascote.png`](avabot/mascote.png) | `image` (prêmio 1) | Foto da Ava no cartão do prêmio principal |
| [`avabot/logo.png`](avabot/logo.png), [`avabot/fundo-2.png`](avabot/fundo-2.png) | — | Só para a paleta B |

Capa (`topImage`):

![Capa da campanha AvaBot](avabot/topo.png)

Fundo recomendado (`bgImage`, paleta A):

![Fundo 1 da campanha AvaBot](avabot/fundo-1.png)

Todas devem ser PNG, JPG, GIF ou WEBP com **no máximo 5 MB** (o tipo é detectado pelo conteúdo).

---

## 4. Métodos de pontuar

9 tarefas, todas de tipos habilitados (`EntryActionTypes.Enabled`). Argumento `entry` de
`entry_create` (nomes de `EntryInput` / `CampaignEntryDefinitionInfo`). Campos omitidos ficam com o
padrão do MCP: `daily: false`, `mandatory: false`, `unlockAfterPoints: 0`, `requireVerification: false`,
`useBrandProfile: false`.

**Regras da marca** (feature 014, [`../METODOS_DE_PONTUAR.pt-BR.md`](../METODOS_DE_PONTUAR.pt-BR.md#perfil-da-marca--link-de-conteúdo)):
o link da tarefa 1 precisa ser do site da marca (`avabot.net`); a tarefa 2 usa o Instagram da marca
(sem `targetUrl`); o post da tarefa 3 precisa ser do Instagram e a marca precisa ter o perfil de
Instagram. Fora disso, a API responde `URL_NOT_FROM_BRAND` ou `BRAND_PROFILE_MISSING`.

| `sortOrder` | Tipo (`entryType`) | `title` | `entries` (pontos) | Frequência | `mandatory` | `unlockAfterPoints` |
|---|---|---|---|---|---|---|
| 0 | 50 Confirmar e-mail | Confirme seu e-mail | 5 | só uma vez (regra do tipo) | `false` | 0 |
| 1 | 1 Visitar página | Conheça os planos do AvaBot | 2 | uma vez | `false` | 0 |
| 2 | 2 Instagram: seguir perfil | Siga o AvaBot no Instagram | 3 | só uma vez (regra do tipo) | `false` | 0 |
| 3 | 54 Instagram: comentar em publicação | Comente "AvaBot" no post do sorteio | 3 | só uma vez (regra do tipo) | `false` | 0 |
| 4 | 46 Pesquisa | Conte como você usaria um agente de IA | 4 | uma vez | `false` | 0 |
| 5 | 49 Adicionar à agenda | Salve a live de 27/01 na sua agenda | 2 | uma vez | `false` | 0 |
| 6 | 8 Código secreto | Digite o código revelado na live | 10 | uma vez | `false` | 0 |
| 7 | 3 Indicar amigos | Indique amigos para o sorteio | 5 por indicação | só uma vez (regra do tipo) | `false` (proibido) | 0 |
| 8 | 51 Convidar amigos por e-mail | Convide amigos por e-mail | 2 por convite | só uma vez (regra do tipo) | `false` (proibido) | 10 |

Pontos fixos possíveis sem indicações/convites: 5 + 2 + 3 + 3 + 4 + 2 + 10 = **29**. O desbloqueio
de 10 pontos da tarefa 8 é alcançável (o construtor avisaria se não fosse).

Sobre a confirmação de e-mail: como `requireEmailVerification` está ligado, nenhuma outra tarefa
pontua antes da confirmação. Por isso a tarefa 50 não precisa ser `mandatory` (marcar também não causa
erro, apenas é redundante).

### Campos específicos por tarefa

**0 — Confirmar e-mail (50).** Sem campo próprio. Só uma por campanha; não pode ser diária. Os pontos
entram quando o participante abre o link de confirmação.

```json
{ "entryType": 50, "title": "Confirme seu e-mail", "entries": 5, "sortOrder": 0 }
```

**1 — Visitar página (1).** `targetUrl` obrigatório (http/https, ≤ 500).

```json
{ "entryType": 1, "title": "Conheça os planos do AvaBot", "entries": 2, "sortOrder": 1,
  "targetUrl": "https://avabot.net/#precos" }
```

`https://avabot.net` é o domínio de produção **[real]** e `#precos` é a seção de preços da página
principal **[real]** (feature 036 do AvaBot). É um link de conteúdo aceito porque o host é o do
`websiteUrl` da marca. Para abrir só a página inicial, use `"useBrandProfile": true` sem `targetUrl`
(site da marca).

**2 — Instagram: seguir perfil (2).** Usa sempre o **Instagram da marca**
(`https://www.instagram.com/avabot.exemplo/`): não envie `targetUrl` (a API força
`useBrandProfile: true` e ignora o link). Marca sem Instagram → `BRAND_PROFILE_MISSING`. Só uma vez
(a API recusa `daily: true`).

```json
{ "entryType": 2, "title": "Siga o AvaBot no Instagram", "entries": 3, "sortOrder": 2,
  "useBrandProfile": true }
```

Perfil **[fictício]**, cadastrado na marca (seção 2).

**3 — Instagram: comentar em publicação (54).** `targetUrl` = link de post (`/p/{id}`, id de 5 a 64
caracteres `[A-Za-z0-9_-]`), aceito porque a marca tem perfil de Instagram; `entryLabel` = palavra
exigida (≤ 100, pública no cartão).

```json
{ "entryType": 54, "title": "Comente \"AvaBot\" no post do sorteio", "entries": 3, "sortOrder": 3,
  "targetUrl": "https://www.instagram.com/p/AvaBotSorteio2027/",
  "entryLabel": "AvaBot",
  "instructions": "Abra o post do sorteio e comente a palavra AvaBot. Depois volte aqui e toque em \"Já fiz\"." }
```

Post **[fictício]**.

**4 — Pesquisa (46).** `survey` com 1 a 10 perguntas; respostas listadas em `answers_list`.

```json
{ "entryType": 46, "title": "Conte como você usaria um agente de IA", "entries": 4, "sortOrder": 4,
  "instructions": "Duas perguntas rápidas para a gente entender o seu negócio.",
  "survey": { "questions": [
    { "id": "canal", "text": "Em qual canal você colocaria seu agente primeiro?", "kind": "single", "required": true,
      "options": [
        { "id": "whatsapp", "text": "WhatsApp" },
        { "id": "telegram", "text": "Telegram" },
        { "id": "widget", "text": "Widget no site" },
        { "id": "ainda-nao-sei", "text": "Ainda não sei" } ] },
    { "id": "uso", "text": "Para que você usaria o agente?", "kind": "multiple", "required": false,
      "options": [
        { "id": "atendimento", "text": "Atendimento ao cliente" },
        { "id": "vendas", "text": "Vendas e pré-venda" },
        { "id": "suporte", "text": "Suporte interno da equipe" },
        { "id": "dados", "text": "Consultar dados e relatórios (Power BI)" } ] }
  ] } }
```

**5 — Adicionar à agenda (49).** `entryLabel` = título do evento; `eventStartAt`/`eventEndAt` em UTC.
27/01/2027 das 19:00 às 20:00 de Brasília.

```json
{ "entryType": 49, "title": "Salve a live de 27/01 na sua agenda", "entries": 2, "sortOrder": 5,
  "entryLabel": "Live AvaBot: crie seu agente de IA em 15 minutos",
  "eventStartAt": "2027-01-27T22:00:00Z", "eventEndAt": "2027-01-27T23:00:00Z" }
```

Live **[fictícia]**.

**6 — Código secreto (8).** `entryValue` = código (privado: nunca aparece para o participante nem no
GraphQL; 1 a 100 caracteres, sem espaço nas pontas; a conferência ignora maiúsculas/minúsculas).
`instructions` = dica pública.

```json
{ "entryType": 8, "title": "Digite o código revelado na live", "entries": 10, "sortOrder": 6,
  "entryValue": "AVA2027",
  "instructions": "O código é revelado ao vivo na live de 27/01 às 19h (horário de Brasília)." }
```

Código **[fictício]**. Depois de 5 erros, o participante espera 10 minutos (`TOO_MANY_ATTEMPTS`).

**7 — Indicar amigos (3).** Pontua automaticamente a cada amigo novo inscrito pelo link `?ref=`.
`referralLimit` de 1 a 1000 (`null` = sem limite). Não pode ser diária nem obrigatória; só uma por campanha.

```json
{ "entryType": 3, "title": "Indique amigos para o sorteio", "entries": 5, "sortOrder": 7,
  "referralLimit": 10 }
```

Até 10 indicações pontuam (máximo de 50 pontos). Com `requireEmailVerification`, o crédito só sai
quando o amigo e quem indicou estão confirmados.

**8 — Convidar amigos por e-mail (51).** O Viralt envia o convite; os pontos entram a cada convite
enviado. `referralLimit` de 1 a 20 (`null` = 20). Não pode ser diária nem obrigatória.

```json
{ "entryType": 51, "title": "Convide amigos por e-mail", "entries": 2, "sortOrder": 8,
  "referralLimit": 5, "unlockAfterPoints": 10 }
```

Até 5 convites pontuam (máximo de 10 pontos), liberados depois de 10 pontos para reduzir convites
de contas descartáveis.

---

## 5. Prêmios

Argumentos de `prize_create`. `prizeType`: `0` físico, `1` digital, `2` cupom. `minEntriesRequired`
fica `0` (padrão) em todos.

| `sortOrder` | `title` | `quantity` | `prizeType` | `couponCode` | `image` |
|---|---|---|---|---|---|
| 0 | Plano Business do AvaBot por 12 meses | 1 | `1` digital | — | chave de `mascote.png` |
| 1 | Plano Pro do AvaBot por 3 meses | 2 | `1` digital | — | — |
| 2 | Pacote de 10 milhões de tokens de IA | 5 | `2` cupom | `AVABOT-10M-TESTE` | — |

`description` de cada um:

- **0:** `Um agente no plano Business por 12 meses (equivale ao anual de R$ 3.830,40): WhatsApp, Telegram, MCP e 3 milhões de tokens da AvaBot a cada 30 dias. Ativado pela equipe AvaBot em um agente da conta do ganhador.`
- **1:** `Três meses do plano Pro (R$ 199/mês): nome e imagem personalizados, Telegram e 1 milhão de tokens da AvaBot a cada 30 dias.`
- **2:** `Um pacote de 10 milhões de tokens dos modelos da AvaBot (R$ 49,50), válido por 30 dias a partir da ativação.`

Os preços e recursos são os do catálogo real do AvaBot ([real]); a entrega dos prêmios e o cupom
`AVABOT-10M-TESTE` são **[fictícios]**: o AvaBot não tem resgate de cupom (a compra de tokens é só
pelo checkout do painel), então a entrega seria manual.

---

## 6. Campos extras de cadastro

**Opcional e, por padrão, NÃO criar** (ver seção 9): `field_create` grava o campo, mas o formulário
público atual não exibe `campaignFields`. Se quiser testar a ferramenta:

| `title` | `fieldType` | `required` |
|---|---|---|
| Nome da sua empresa | `1` | `false` |

`fieldType` não tem enum documentado; `1` é o padrão da coluna `field_type`.

---

## 7. Roteiro de criação via MCP

Pré-requisitos: token pessoal `vrt_pat_…` da conta organizadora, servidor MCP do Viralt conectado.
Limite de 60 chamadas/min por token (o roteiro usa ~20). Os ids vêm sempre das respostas, nunca
estimados.

| Passo | Ferramenta | O que é passado | Guardar |
|---|---|---|---|
| 0a | `entry_types_catalog` | — | Confirmar que 1, 2, 3, 8, 46, 49, 50, 51 e 54 estão habilitados |
| 0b | `campaign_get` | `slug: "sorteio-avabot-2027"` | Esperado `NOT_FOUND`. Se existir, escolher outro slug |
| 0c | `brand_list` | — | Procurar a marca **AvaBot**. Se existir, guardar o `brandId` e conferir logo, site e Instagram; anotar `count`/`max` |
| 1a | `image_upload_campaign` | `fileName: "logo-claro.png"`, `contentBase64` de `docs/campanhas-exemplo/avabot/logo-claro.png` | `key` → `logoImage` **da marca** (pular se a marca já tiver o logo) |
| 1b | `image_upload_campaign` | `fileName: "topo.png"`, base64 de `avabot/topo.png` | `key` → `topImage` |
| 1c | `image_upload_campaign` | `fileName: "fundo-1.png"`, base64 de `avabot/fundo-1.png` | `key` → `bgImage` |
| 1d | `image_upload_campaign` | `fileName: "mascote.png"`, base64 de `avabot/mascote.png` | `key` → `image` do prêmio 0 |
| 1e | `brand_create` (ou `brand_update`) | Marca da seção 2 (`name`, `logoImage` de 1a, `websiteUrl`, `profiles` com o Instagram). `brand_update` só se a marca já existia sem algum dado | `brandId` |
| 2 | `campaign_create` | `campaign` = todos os campos da seção 2, com `brandId` de 0c/1e e as chaves de 1b–1c | `campaignId`, `slug` |
| 3 | `entry_create` ×9 | `campaignId` + cada `entry` da seção 4, na ordem de `sortOrder` (0 a 8) | `entryId` de cada uma |
| 4 | `prize_create` ×3 | `campaignId`, `title`, `description`, `quantity`, `prizeType`, `couponCode` (só no 2), `image` (só no 0), `sortOrder` | `prizeId` de cada um |
| 5 | `field_create` | **Pular por padrão** (seção 6) | — |
| 6 | `campaign_get` + `entries_list` | `campaignId` | Conferir a marca (`brand`), 9 tarefas (a 2 com o `targetUrl` resolvido para o Instagram da marca), 3 prêmios, imagens (`*ImageUrl`, logo vindo da marca), cores, datas e o código `AVA2027` |
| 7 | **PARAR** | Mostrar o resumo e o link do preview no painel (`/campaigns/{id}`) ao usuário | Aguardar aprovação explícita |
| 8 | `campaign_set_published` | `campaignId`, `published: true` — **só depois da aprovação do passo 7** | Página pública `/c/sorteio-avabot-2027` |

Observações:

- As chaves de capa e fundo já vão no `campaign_create` (a API valida o dono no `insert`).
  `campaign_update` só é necessário se algum upload for refeito depois: `campaign_update` com
  `campaignId` e apenas os campos que mudam (patch), por exemplo `{ "bgImage": "<nova chave>" }`.
- O logo é trocado na marca: `brand_update` com `{ "logoImage": "<nova chave>" }` (vale para todas as
  campanhas da marca).
- Se a conta não tiver o e-mail confirmado, `brand_create` e `campaign_create` falham com
  `EMAIL_NOT_CONFIRMED`.
- Se uma tarefa falhar com `400`, corrigir só aquela e repetir o `entry_create` dela; as demais ficam.
- O MCP recebe imagens em base64 dentro do argumento da chamada; um PNG de alguns MB vira uma string
  grande no contexto do assistente. Se o cliente MCP não suportar, faça o upload das imagens pelo
  painel (passo Aparência) e siga o roteiro a partir do passo 2 sem os campos de imagem.

---

## 8. Checklist de revisão

Marque cada item para aprovar a criação:

- [ ] Marca **AvaBot** (nome, logo `logo-claro.png`, site `https://avabot.net` e Instagram `@avabot.exemplo`), criada ou reaproveitada antes da campanha.
- [ ] Título, slug `sorteio-avabot-2027` e descrição (texto e regras resumidas) estão bons.
- [ ] Período 11/01/2027 09:00 a 07/02/2027 23:59 (Brasília) e data do aviso aos ganhadores (14/02/2027).
- [ ] Confirmação de e-mail obrigatória (`requireEmailVerification: true`) e e-mail de boas-vindas ligado, com o texto da seção 2.
- [ ] Paleta A (Rede noturna), com `fundo-1.png` em modo 3 e overlay 1, `logo-claro.png` e `topo.png`; ou indicar a paleta B/C.
- [ ] Arquivos de imagem com no máximo 5 MB cada.
- [ ] As 9 tarefas, pontos, ordem e desbloqueio de 10 pontos do convite por e-mail.
- [ ] Perfil `@avabot.exemplo`, post `AvaBotSorteio2027`, live de 27/01 e código `AVA2027` são fictícios (trocar se for usar de verdade).
- [ ] 3 prêmios, quantidades (8 ganhadores no total), tipos e cupom fictício `AVABOT-10M-TESTE`.
- [ ] Sem `termsUrl` (ou informar uma URL real de regulamento).
- [ ] Sem campo extra de cadastro (ou pedir para criar "Nome da sua empresa" mesmo assim).
- [ ] Autorização para **criar como rascunho** (passos 0 a 7).
- [ ] Autorização separada para **publicar** (passo 8), depois de ver o preview.

---

## 9. Limitações encontradas

- **Campos extras de cadastro sem efeito na página.** `field_create` grava em `campaign_fields`, mas o
  formulário de inscrição (`Components/CampaignJoinForm`) não lê `campaignFields`; o campo não aparece
  ao participante. `fieldType` também não tem enum de valores.
- **Sem campo de texto de regulamento.** Só existe `termsUrl` (link). As regras resumidas foram
  colocadas na `description`.
- **`geoCountries`, `blockVpn` e `minAge`** são gravados, mas não encontrei uso deles na inscrição
  pública; por isso não são enviados.
- **`themeSecondaryColor` e `themeFont`** não são usados pela página pública atual (só as cores
  primária e de fundo, conforme `paletas.md`).
- **Instagram por honra.** As tarefas 2 e 54 não são verificadas (sem integração com a Meta).
- **Prêmios.** `minEntriesRequired` existe no DTO, mas aqui fica `0`; a forma como o sorteio
  (`winners_draw`) distribui os prêmios entre os 8 ganhadores não foi detalhada nesta especificação.
- **Tipos desabilitados** (14 Shopify e 15 WooCommerce) não foram usados.
