# Campanha de teste: Pontua

> Especificação completa de uma campanha de **teste** (dados fictícios) do produto Pontua, pronta para ser criada pelo servidor MCP do Viralt depois de aprovada.

**Created:** 2026-12-10
**Last Updated:** 2026-12-11

---

> **Status: aguardando revisão.** Nada foi criado ainda. Depois da aprovação, a campanha é criada
> como **rascunho** pelo roteiro da seção 7; a publicação (`campaign_set_published`) só acontece com
> uma segunda autorização explícita.

**Legenda de dados:** **[real]** = existe no produto (README/specs do Pontua); **[fictício]** =
inventado para o teste e precisa ser trocado antes de qualquer uso real.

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
| Produto | **Pontua** [real]: ponto eletrônico mobile-first (PWA instalável) para pequenas e médias empresas, com marcação pelo celular inclusive offline, NSR por empresa, multiempresa, equipes e gestores. Planos Grátis (até 10 colaboradores), Equipe (R$ 39,90/mês ou R$ 399,00/ano), Empresa (R$ 99,90/mês ou R$ 959,00/ano) e Ilimitado (R$ 249,90/mês ou R$ 2.249,00/ano), cobrados pelo Asaas |
| Objetivo | Gerar cadastros de donos e gestores de PMEs, instalações do app e uma lista de newsletter com consentimento |
| Público | Donos, gestores de RH/DP e líderes de equipe de pequenas e médias empresas no Brasil que ainda controlam o ponto em papel ou planilha |
| Mecânica | **Sorteio por pontos** (`entryType` 1, giveaway): cada ponto vale uma entrada no sorteio |
| Período | **25/01/2027 08:00** a **26/02/2027 23:59** (horário de Brasília), 33 dias |
| `startTime` (UTC) | `2027-01-25T11:00:00Z` |
| `endTime` (UTC) | `2027-02-27T02:59:00Z` |
| Idioma (`language`) | `pt` |
| Fuso (`timezone`) | `America/Sao_Paulo` (UTC−3, sem horário de verão) |
| Ganhadores (`winnerCount`) | `8` (soma das unidades dos prêmios: 1 + 2 + 5) |

---

## 2. Dados da campanha

### Marca (criar ou escolher antes da campanha)

Desde a feature 014, toda campanha pertence a uma **marca**, e o logo, o site e os perfis sociais
vêm dela (veja [`../MARCAS.pt-BR.md`](../MARCAS.pt-BR.md)). Antes do `campaign_create`, use a marca
**Pontua** da conta (`brand_list`) ou crie-a com `brand_create`:

| Campo (`brand_create`) | Valor | Observação |
|---|---|---|
| `name` | `Pontua` | Aparece na página ("por Pontua") e no remetente dos e-mails aos participantes ("Pontua via Viralt") |
| `logoImage` | chave de `logo.png` (passo 1a) | O logo é da marca, não da campanha (seção 3) |
| `websiteUrl` | `https://pontua.site` **[real]** | Obrigatório para as tarefas 1 (Baixar o app) e 2 (Ação personalizada), cujos links precisam ser do site da marca |
| `contactEmail` | *(não enviar)* | Opcional; se informado, vira o reply-to dos e-mails aos participantes |
| `showContactEmail` | `false` | |
| `profiles` | `[{ "network": 1, "url": "@pontua.exemplo" }]` **[fictício]** | Instagram da marca, normalizado para `https://www.instagram.com/pontua.exemplo/`. As tarefas 3 (seguir) e 4 (compartilhar post) dependem dele |

Se a marca já existir sem o Instagram ou o site, complete-a com `brand_update` (`profiles` substitui
a lista inteira: inclua os perfis que já existem). A conta tem limite de marcas (`count`/`max` em
`brand_list`); criar uma marca nova acima dele falha com `BRAND_LIMIT_REACHED`.

### Campanha

Argumento `campaign` de `campaign_create` (nomes de `CampaignInput` / `CampaignInfo`). As chaves de
imagem (`topImage`, `bgImage`) vêm dos uploads do passo 1 do roteiro; o `brandId`, da marca acima.

| Campo | Valor | Observação |
|---|---|---|
| `brandId` | id da marca Pontua | **Obrigatório** (`BRAND_REQUIRED` sem ele). Fica fixo depois de publicar ou ter participantes |
| `title` | `Sorteio Pontua: 12 meses do plano Empresa para a sua equipe` | ≤ 260 caracteres |
| `slug` | `sorteio-pontua-2027` | Endereço público `/c/sorteio-pontua-2027`. Conferir antes se está livre (passo 0 do roteiro) |
| `description` | Texto abaixo | **Texto puro**: a página exibe com `whitespace-pre-line` (quebras de linha valem, HTML não é interpretado). Mostra 3 linhas e "Ver mais" |
| `entryType` | `1` | Sorteio (padrão do MCP) |
| `status` | `2` | Padrão do MCP e do painel (ativa); a visibilidade é controlada pela publicação |
| `startTime` / `endTime` | `2027-01-25T11:00:00Z` / `2027-02-27T02:59:00Z` | ISO 8601 UTC |
| `timezone` | `America/Sao_Paulo` | A tarefa diária (compartilhar) vira o dia neste fuso |
| `language` | `pt` | Página pública e e-mails ao participante |
| `winnerCount` | `8` | |
| `nameRequired` | `true` | |
| `emailRequired` | `true` | Ligado automaticamente por `requireEmailVerification`; a newsletter exige e-mail |
| `phoneRequired` | `false` | |
| `requireEmailVerification` | `true` | Até confirmar o e-mail, só a tarefa 50 pode ser cumprida (`EMAIL_NOT_CONFIRMED` nas demais) e a indicação só credita quando os dois lados confirmam |
| `password` | *(não enviar)* | Sem senha |
| `welcomeEmailEnabled` | `true` | Leva o link de confirmação e o **código secreto** da tarefa 7 |
| `welcomeEmailSubject` | `Você está no Sorteio Pontua! Seu código secreto está aqui` | ≤ 260 caracteres |
| `welcomeEmailBody` | Texto abaixo | Texto puro (o HTML é escapado; quebras de linha viram `<br>`). O e-mail já leva o link de indicação do participante |
| `themePrimaryColor` | `#0a5394` | Paleta A (seção 3) |
| `themeBgColor` | `#f3f6f9` | Paleta A |
| `themeSecondaryColor` | `#158212` | Gravada e mostrada no painel; a página pública atual não usa (ver seção 9) |
| `logoImage` | *(não enviar)* | O logo é sempre o da marca; a API ignora `logoImage` de campanha (criação, edição e duplicação) |
| `topImage` | chave de `topo.png` | Seção 3 |
| `bgImage` | chave de `fundo-1.png` | Seção 3 |
| `bgImageMode` | `1` | Cobrir |
| `bgOverlay` | `1` | Leve (35%) |
| `termsUrl` | *(não enviar)* | Não há página de regulamento real; as regras resumidas estão na descrição. Se quiser o bloco "Regulamento" na página, informe uma URL real antes da criação |
| `geoCountries`, `blockVpn`, `minAge` | *(não enviar)* | Gravados pela API, mas sem efeito no fluxo público atual (seção 9) |
| `redirectUrl`, `youtubeUrl`, `customCss`, `themeFont`, `gaTrackingId`, `fbPixelId`, `tiktokPixelId`, `gtmId` | *(não enviar)* | Não usados neste teste |

### `description`

```text
Chega de ponto no papel e na planilha. Concorra a 12 meses do plano Empresa do Pontua: sua equipe marca o ponto pelo celular, mesmo sem internet, e você acompanha tudo em um só lugar.

Como participar: cadastre-se com nome e e-mail, confirme o e-mail e cumpra as tarefas. Cada ponto vale uma entrada no sorteio: quanto mais tarefas, mais chances.

Regras resumidas
- Campanha de TESTE, com dados fictícios.
- Válida de 25/01/2027 às 08:00 até 26/02/2027 às 23:59 (horário de Brasília).
- Um cadastro por e-mail; é preciso confirmar o e-mail para pontuar.
- As tarefas do Instagram e de instalação do app funcionam por sistema de honra. Participações falsas ou automatizadas podem ser desclassificadas.
- Os ganhadores são avisados por e-mail até 05/03/2027. Os planos são ativados na empresa do ganhador no Pontua.
```

### `welcomeEmailBody`

```text
Que bom ter você no Sorteio Pontua!

Cada tarefa cumprida na página da campanha vale pontos, e cada ponto é uma entrada no sorteio.

Seu código secreto é BATEUPONTUA. Ele vale 5 pontos e libera quando você chegar a 10 pontos.

Indique outros gestores com o seu link abaixo: cada pessoa que se cadastrar e confirmar o e-mail vale 5 pontos para você.

Equipe Pontua
```

---

## 3. Identidade visual

Fonte: [`paletas.md`](paletas.md) (seção Pontua). Recomendada: **A. Expediente**.

| Campo | Paleta A (recomendada) | Paleta B — Painel do relógio | Paleta C — Folha |
|---|---|---|---|
| `themePrimaryColor` | `#0a5394` (texto branco 7,84:1) | `#7ed957` (texto tinta 10,93:1) | `#11701a` (branco 6,26:1) |
| `themeBgColor` | `#f3f6f9` (tom claro) | `#022b4d` (tom escuro) | `#f2f8ef` (tom claro) |
| `themeSecondaryColor` (apoio) | `#158212` | `#0a4a80` | `#4aac08` |
| `bgImage` | `pontua/fundo-1.png` | `pontua/fundo-2.png` | `pontua/fundo-1.png` |
| `bgImageMode` | `1` Cobrir | `3` Fixa ao rolar | `1` Cobrir |
| `bgOverlay` | `1` Leve | `1` Leve | `2` Médio |
| `logoImage` **da marca** | `pontua/logo.png` | `pontua/simbolo.png` | `pontua/logo.png` |
| `topImage` | `pontua/topo.png` | `pontua/topo.png` | `pontua/topo.png` |

- O logo é da **marca**: escolher a paleta B troca o logo da marca Pontua, e isso vale para todas as
  campanhas dela, não só para esta.

- A paleta A segue a direção "Expediente" do app: fundo claro azulado, um único azul de ação, verde
  só como detalhe.
- Paleta B: a logomarca horizontal some no fundo navy (por isso o símbolo) e usa verde como botão,
  um desvio consciente da direção do app.
- Paleta C: use `#11701a`, não `#158212` (este fica no limite de contraste).
- **Não use o modo 2 (Tile)**: as imagens são 1920×1080 e não foram desenhadas para repetir.

### Imagens

| Arquivo | Campo que recebe a chave | Uso |
|---|---|---|
| [`pontua/logo.png`](pontua/logo.png) | `logoImage` (**marca**) | Logomarca horizontal, fundo transparente, para fundo claro |
| [`pontua/topo.png`](pontua/topo.png) | `topImage` (campanha) | Capa 1200×400; também é a imagem de compartilhamento (`og:image`) |
| [`pontua/fundo-1.png`](pontua/fundo-1.png) | `bgImage` (campanha) | Fundo: grade de calendário, mostrador e traço verde nas bordas, centro claro |
| [`pontua/simbolo.png`](pontua/simbolo.png) | `image` (prêmio 0) | Símbolo quadrado no cartão do prêmio principal (na paleta B, também é o logo) |
| [`pontua/fundo-2.png`](pontua/fundo-2.png) | — | Só para a paleta B |

Capa (`topImage`):

![Capa da campanha Pontua](pontua/topo.png)

Fundo recomendado (`bgImage`, paleta A):

![Fundo 1 da campanha Pontua](pontua/fundo-1.png)

Todas devem ser PNG, JPG, GIF ou WEBP com **no máximo 5 MB** (o tipo é detectado pelo conteúdo).

---

## 4. Métodos de pontuar

9 tarefas, todas de tipos habilitados (`EntryActionTypes.Enabled`). Argumento `entry` de
`entry_create` (nomes de `EntryInput` / `CampaignEntryDefinitionInfo`). Campos omitidos ficam com o
padrão do MCP: `daily: false`, `mandatory: false`, `unlockAfterPoints: 0`, `requireVerification: false`,
`useBrandProfile: false`.

**Regras da marca** (feature 014, [`../METODOS_DE_PONTUAR.pt-BR.md`](../METODOS_DE_PONTUAR.pt-BR.md#perfil-da-marca--link-de-conteúdo)):
os links das tarefas 1 e 2 precisam ser do site da marca (`pontua.site`); a tarefa 3 usa o Instagram
da marca (sem `targetUrl`); o post da tarefa 4 precisa ser do Instagram e a marca precisa ter o perfil
de Instagram. Fora disso, a API responde `URL_NOT_FROM_BRAND` ou `BRAND_PROFILE_MISSING`.

| `sortOrder` | Tipo (`entryType`) | `title` | `entries` (pontos) | Frequência | `mandatory` | `unlockAfterPoints` |
|---|---|---|---|---|---|---|
| 0 | 50 Confirmar e-mail | Confirme seu e-mail | 5 | só uma vez (regra do tipo) | `false` | 0 |
| 1 | 24 Baixar o app | Instale o Pontua no seu celular | 3 | uma vez | `false` | 0 |
| 2 | 6 Ação personalizada | Crie sua empresa grátis no Pontua | 4 | uma vez | `false` | 0 |
| 3 | 2 Instagram: seguir perfil | Siga o Pontua no Instagram | 3 | só uma vez (regra do tipo) | `false` | 0 |
| 4 | 56 Instagram: compartilhar publicação | Compartilhe o post do sorteio nos stories | 1 | **diária** | `false` | 0 |
| 5 | 7 Pergunta bônus | Conte como você controla o ponto hoje | 2 | uma vez | `false` | 0 |
| 6 | 4 Assinar a newsletter | Receba dicas de gestão de equipe | 2 | só uma vez (regra do tipo) | `false` | 0 |
| 7 | 8 Código secreto | Digite o código do e-mail de boas-vindas | 5 | uma vez | `false` | 10 |
| 8 | 3 Indicar amigos | Indique outros gestores | 5 por indicação | só uma vez (regra do tipo) | `false` (proibido) | 0 |

Pontos fixos possíveis no primeiro dia, sem indicações: 5 + 3 + 4 + 3 + 1 + 2 + 2 + 5 = **25**, mais
1 ponto por dia no compartilhamento. O desbloqueio de 10 pontos do código secreto é alcançável.

Sobre a confirmação de e-mail: como `requireEmailVerification` está ligado, nenhuma outra tarefa
pontua antes da confirmação. Por isso a tarefa 50 não precisa ser `mandatory`.

### Campos específicos por tarefa

**0 — Confirmar e-mail (50).** Sem campo próprio. Só uma por campanha; não pode ser diária.

```json
{ "entryType": 50, "title": "Confirme seu e-mail", "entries": 5, "sortOrder": 0 }
```

**1 — Baixar o app (24).** Ação de link (honra): `targetUrl` obrigatório. O Pontua é um PWA, então o
link é o próprio site, de onde o app é instalado.

```json
{ "entryType": 24, "title": "Instale o Pontua no seu celular", "entries": 3, "sortOrder": 1,
  "targetUrl": "https://pontua.site" }
```

`https://pontua.site` é o endereço de produção **[real]** e o site da marca (link de conteúdo aceito
porque o host é o do `websiteUrl` da marca).

**2 — Ação personalizada (6).** `instructions` obrigatória (≤ 500); `targetUrl` opcional. Honra: o
participante clica em "Fiz".

```json
{ "entryType": 6, "title": "Crie sua empresa grátis no Pontua", "entries": 4, "sortOrder": 2,
  "instructions": "Crie sua conta no Pontua, valide o e-mail e cadastre sua empresa no plano Grátis (até 10 colaboradores, sem cartão). Depois volte aqui e toque em \"Fiz\".",
  "targetUrl": "https://pontua.site" }
```

O plano Grátis e o assistente de cadastro são **[reais]**; a ação não é conferida (honra).

**3 — Instagram: seguir perfil (2).** Usa sempre o **Instagram da marca**
(`https://www.instagram.com/pontua.exemplo/`): não envie `targetUrl` (a API força
`useBrandProfile: true` e ignora o link). Marca sem Instagram → `BRAND_PROFILE_MISSING`.

```json
{ "entryType": 2, "title": "Siga o Pontua no Instagram", "entries": 3, "sortOrder": 3,
  "useBrandProfile": true }
```

Perfil **[fictício]**, cadastrado na marca (seção 2).

**4 — Instagram: compartilhar publicação (56).** `targetUrl` = link de post (`/p/{id}`) do
Instagram; aceito porque a marca tem perfil de Instagram. Pode ser diária (dia-calendário em
`America/Sao_Paulo`).

```json
{ "entryType": 56, "title": "Compartilhe o post do sorteio nos stories", "entries": 1, "sortOrder": 4,
  "daily": true,
  "targetUrl": "https://www.instagram.com/p/PontuaSorteio2027/",
  "instructions": "Compartilhe o post do sorteio nos seus stories. Vale 1 ponto por dia." }
```

Post **[fictício]**.

**5 — Pergunta bônus (7).** `entryLabel` = a pergunta (≤ 300). Resposta de 1 a 300 caracteres,
listada em `answers_list`.

```json
{ "entryType": 7, "title": "Conte como você controla o ponto hoje", "entries": 2, "sortOrder": 5,
  "entryLabel": "Hoje, como a sua empresa controla o ponto dos colaboradores? (papel, planilha, relógio de ponto, app...)" }
```

**6 — Assinar a newsletter (4).** `entryLabel` = texto de consentimento (≤ 300), guardado com cada
aceite e exportado por `newsletter_export`. Não pode ser diária.

```json
{ "entryType": 4, "title": "Receba dicas de gestão de equipe", "entries": 2, "sortOrder": 6,
  "entryLabel": "Quero receber por e-mail dicas de gestão de equipe e novidades do Pontua. Posso cancelar quando quiser." }
```

Newsletter **[fictícia]**: o consentimento fica só na lista exportável do Viralt.

**7 — Código secreto (8).** `entryValue` privado (1 a 100 caracteres, sem espaço nas pontas;
conferência sem diferenciar maiúsculas/minúsculas). `instructions` = dica pública. Liberado com 10 pontos.

```json
{ "entryType": 8, "title": "Digite o código do e-mail de boas-vindas", "entries": 5, "sortOrder": 7,
  "entryValue": "BATEUPONTUA",
  "instructions": "O código está no e-mail de boas-vindas da campanha. Procure também na caixa de spam.",
  "unlockAfterPoints": 10 }
```

Código **[fictício]**, entregue pelo `welcomeEmailBody` (seção 2).

**8 — Indicar amigos (3).** Pontua automaticamente a cada amigo novo inscrito pelo link `?ref=`.
Não pode ser diária nem obrigatória; só uma por campanha.

```json
{ "entryType": 3, "title": "Indique outros gestores", "entries": 5, "sortOrder": 8,
  "referralLimit": 20 }
```

Até 20 indicações pontuam (máximo de 100 pontos).

---

## 5. Prêmios

Argumentos de `prize_create`. `prizeType`: `0` físico, `1` digital, `2` cupom. `minEntriesRequired`
fica `0` (padrão) em todos.

| `sortOrder` | `title` | `quantity` | `prizeType` | `couponCode` | `image` |
|---|---|---|---|---|---|
| 0 | Plano Empresa do Pontua por 12 meses | 1 | `1` digital | — | chave de `simbolo.png` |
| 1 | Plano Equipe do Pontua por 12 meses | 2 | `1` digital | — | — |
| 2 | Cupom de 50% no primeiro ano do plano Equipe | 5 | `2` cupom | `PONTUA50-TESTE` | — |

`description` de cada um:

- **0:** `Um ano do plano Empresa (equivale ao anual de R$ 959,00): até 15 equipes e 100 colaboradores, marcação pelo celular inclusive offline e aprovação de marcações manuais. Ativado pela equipe Pontua na empresa do ganhador.`
- **1:** `Um ano do plano Equipe (equivale ao anual de R$ 399,00): até 5 equipes e 30 colaboradores.`
- **2:** `50% de desconto no plano Equipe anual (de R$ 399,00 por R$ 199,50).`

Planos, limites e preços são do catálogo real do Pontua ([real]); a entrega dos prêmios e o cupom
`PONTUA50-TESTE` são **[fictícios]**: não encontrei resgate de cupom no Pontua (a contratação é pela
assinatura do Asaas), então a entrega seria manual.

---

## 6. Campos extras de cadastro

**Opcional e, por padrão, NÃO criar** (ver seção 9): `field_create` grava o campo, mas o formulário
público atual não exibe `campaignFields`. Se quiser testar a ferramenta:

| `title` | `fieldType` | `required` |
|---|---|---|
| Quantos colaboradores sua empresa tem? | `1` | `false` |

`fieldType` não tem enum documentado; `1` é o padrão da coluna `field_type`.

---

## 7. Roteiro de criação via MCP

Pré-requisitos: token pessoal `vrt_pat_…` da conta organizadora, servidor MCP do Viralt conectado.
Limite de 60 chamadas/min por token (o roteiro usa ~20). Os ids vêm sempre das respostas, nunca
estimados.

| Passo | Ferramenta | O que é passado | Guardar |
|---|---|---|---|
| 0a | `entry_types_catalog` | — | Confirmar que 2, 3, 4, 6, 7, 8, 24, 50 e 56 estão habilitados |
| 0b | `campaign_get` | `slug: "sorteio-pontua-2027"` | Esperado `NOT_FOUND`. Se existir, escolher outro slug |
| 0c | `brand_list` | — | Procurar a marca **Pontua**. Se existir, guardar o `brandId` e conferir logo, site e Instagram; anotar `count`/`max` |
| 1a | `image_upload_campaign` | `fileName: "logo.png"`, `contentBase64` de `docs/campanhas-exemplo/pontua/logo.png` | `key` → `logoImage` **da marca** (pular se a marca já tiver o logo) |
| 1b | `image_upload_campaign` | `fileName: "topo.png"`, base64 de `pontua/topo.png` | `key` → `topImage` |
| 1c | `image_upload_campaign` | `fileName: "fundo-1.png"`, base64 de `pontua/fundo-1.png` | `key` → `bgImage` |
| 1d | `image_upload_campaign` | `fileName: "simbolo.png"`, base64 de `pontua/simbolo.png` | `key` → `image` do prêmio 0 |
| 1e | `brand_create` (ou `brand_update`) | Marca da seção 2 (`name`, `logoImage` de 1a, `websiteUrl`, `profiles` com o Instagram). `brand_update` só se a marca já existia sem algum dado | `brandId` |
| 2 | `campaign_create` | `campaign` = todos os campos da seção 2, com `brandId` de 0c/1e e as chaves de 1b–1c | `campaignId`, `slug` |
| 3 | `entry_create` ×9 | `campaignId` + cada `entry` da seção 4, na ordem de `sortOrder` (0 a 8) | `entryId` de cada uma |
| 4 | `prize_create` ×3 | `campaignId`, `title`, `description`, `quantity`, `prizeType`, `couponCode` (só no 2), `image` (só no 0), `sortOrder` | `prizeId` de cada um |
| 5 | `field_create` | **Pular por padrão** (seção 6) | — |
| 6 | `campaign_get` + `entries_list` | `campaignId` | Conferir a marca (`brand`), 9 tarefas (a 3 com o `targetUrl` resolvido para o Instagram da marca), 3 prêmios, imagens (`*ImageUrl`, logo vindo da marca), cores, datas e o código `BATEUPONTUA` |
| 7 | **PARAR** | Mostrar o resumo e o link do preview no painel (`/campaigns/{id}`) ao usuário | Aguardar aprovação explícita |
| 8 | `campaign_set_published` | `campaignId`, `published: true` — **só depois da aprovação do passo 7** | Página pública `/c/sorteio-pontua-2027` |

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

- [ ] Marca **Pontua** (nome, logo `logo.png`, site `https://pontua.site` e Instagram `@pontua.exemplo`), criada ou reaproveitada antes da campanha.
- [ ] Título, slug `sorteio-pontua-2027` e descrição (texto e regras resumidas) estão bons.
- [ ] Período 25/01/2027 08:00 a 26/02/2027 23:59 (Brasília) e data do aviso aos ganhadores (05/03/2027).
- [ ] Confirmação de e-mail obrigatória e e-mail de boas-vindas ligado, **com o código `BATEUPONTUA` no texto**.
- [ ] Paleta A (Expediente), com `fundo-1.png` em modo 1 e overlay 1, `logo.png` e `topo.png`; ou indicar a paleta B/C.
- [ ] Arquivos de imagem com no máximo 5 MB cada.
- [ ] As 9 tarefas, pontos, ordem, compartilhamento diário e desbloqueio de 10 pontos do código.
- [ ] Texto de consentimento da newsletter.
- [ ] Perfil `@pontua.exemplo`, post `PontuaSorteio2027`, newsletter e código são fictícios (trocar se for usar de verdade).
- [ ] 3 prêmios, quantidades (8 ganhadores no total), tipos e cupom fictício `PONTUA50-TESTE`.
- [ ] Sem `termsUrl` (ou informar uma URL real de regulamento).
- [ ] Sem campo extra de cadastro (ou pedir para criar "Quantos colaboradores sua empresa tem?" mesmo assim).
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
- **Honra.** Instalar o app (24), criar a empresa (6) e as tarefas do Instagram (2, 56) não são
  verificadas.
- **Newsletter sem integração.** O Viralt guarda só a lista exportável (`newsletter_export`); não
  envia para nenhum serviço de e-mail marketing.
- **Prêmios.** `minEntriesRequired` existe no DTO, mas aqui fica `0`; a forma como o sorteio
  (`winners_draw`) distribui os prêmios entre os 8 ganhadores não foi detalhada nesta especificação.
- **Tipos desabilitados** (14 Shopify e 15 WooCommerce) não foram usados.
