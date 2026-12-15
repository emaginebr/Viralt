# Servidor MCP e tokens de acesso

> O que é o servidor MCP do Viralt, como ele fala com a API, como funcionam os tokens de acesso pessoais, como conectar os assistentes de IA, a lista das 61 ferramentas (inclusive as de marcas, de time, de plano, o desempenho da campanha, a visão geral da conta e o encerramento da campanha), o MCP como recurso dos planos Business e Enterprise, limites, erros, logs e a regra de manutenção.

**Created:** 2026-12-09
**Last Updated:** 2026-12-14

---

## Sumário

1. [O que é](#o-que-é)
2. [Arquitetura](#arquitetura)
3. [Tokens de acesso pessoais](#tokens-de-acesso-pessoais)
4. [Como conectar](#como-conectar)
5. [Ferramentas](#ferramentas)
6. [Limites](#limites)
7. [Erros](#erros)
8. [Logs](#logs)
9. [Regra de manutenção](#regra-de-manutenção)
10. [Referência para desenvolvimento](#referência-para-desenvolvimento)

---

## O que é

O **servidor MCP** (Model Context Protocol) deixa o organizador operar a própria conta do Viralt a partir de assistentes de IA (Claude Code, Claude Desktop, Cursor, VS Code ou qualquer cliente MCP): criar e editar marcas, campanhas, tarefas, prêmios e campos do formulário, enviar imagens, consultar números e participantes, moderar envios, sortear e avisar ganhadores.

- O acesso é feito por um **token de acesso pessoal** (`vrt_pat_…`), criado pelo organizador em **Conta > Tokens de acesso** (`/account/access-tokens`).
- Toda ferramenta age **em nome do dono do token**, com as mesmas regras, validações, códigos de erro e limites do painel. Registro de outro organizador fora dos times da conta responde "não encontrado".
- **Times (feature 016)**: o token de um membro de time tem exatamente as permissões do membro: lê as marcas e campanhas do time e grava só nas marcas liberadas pelo dono (senão, `ACCESS_WRITE_REQUIRED`). Veja [`TIMES.pt-BR.md`](TIMES.pt-BR.md).
- **E-mail confirmado (feature 016)**: com o e-mail da conta não confirmado, **todas** as ferramentas recebem `EMAIL_NOT_CONFIRMED`.
- **Plano (feature 017)**: o MCP faz parte dos planos **Business** e **Enterprise**. Em conta no Gratuito ou no Basic, criar token é recusado e todo token existente recebe `403` `PLAN_LIMIT_REACHED` (`limit: "mcp"`, `requiredPlan: "business"`) em qualquer requisição. Os tokens não são revogados: voltam a funcionar quando a conta volta a um plano com MCP. Veja [`PLANOS.pt-BR.md`](PLANOS.pt-BR.md#mcp).
- O MCP é só para o **organizador**. Ações do participante (inscrever-se, cumprir tarefas, votar, convidar), cadastro, login, senha, confirmação de e-mail e gestão de tokens ficam de fora.
- A tela "Tokens de acesso" tem a seção **Como usar**, com o endereço do servidor e os blocos de configuração prontos para copiar.

| Ambiente | Endereço do MCP |
|---|---|
| Local (Docker Compose) | `http://localhost:5100/mcp` |
| Produção | `https://viralt.site/mcp` |

---

## Arquitetura

O MCP é um serviço separado (`backend/Viralt.Mcp`, container `viralt-mcp`) que funciona como **cliente da API**:

- **Sem banco e sem secrets**: não recebe connection string, `Jwt__Secret`, chaves do S3 nem da MailerSend. A única configuração é o endereço da API (`ViraltApi__BaseUrl`).
- Cada ferramenta chama a API do Viralt por HTTP, **repassando o token** recebido do cliente no cabeçalho `Authorization: Bearer`. Quem valida o token é a API.
- Leituras usam as consultas fixas do GraphQL admin (`/graphql`) e os `GET` REST; escritas usam os `POST`/`DELETE` REST. O assistente nunca envia GraphQL livre.
- Referencia só `Viralt.DTO` (contratos JSON). Nenhuma regra de negócio é duplicada.
- Transporte **Streamable HTTP**, modo **stateless** (SDK oficial `ModelContextProtocol.AspNetCore`), em `POST /mcp`. `GET /health` responde `200` sem chamar a API.
- Se o MCP cair, a API e o painel continuam funcionando.

```mermaid
flowchart LR
    cliente(["Cliente MCP<br/>(Claude, Cursor, VS Code...)"])
    mcp["viralt-mcp<br/>/mcp (sem banco, sem secrets)"]
    api["viralt-api<br/>REST + GraphQL"]
    db[("PostgreSQL")]

    cliente -->|"Authorization: Bearer vrt_pat_..."| mcp
    mcp -->|"repassa o token<br/>(REST e /graphql)"| api
    api -->|"valida o token e aplica as regras"| db
```

No cluster, `/mcp` fica num Ingress separado (`deploy/k8s/viralt/ingress-stream.yaml`, objeto `viralt-stream`), no mesmo host do Viralt, com respostas sem buffer, timeouts longos (o Streamable HTTP pode responder em `text/event-stream`) e `proxy-body-size 10m` (a imagem vai em base64 no corpo). O `/health` do MCP não é publicado; `/health` continua sendo o da API.

---

## Tokens de acesso pessoais

### Formato e armazenamento

- Valor: `vrt_pat_` + 32 bytes aleatórios em base64url, **51 caracteres** no total. O prefixo fixo facilita a detecção em varreduras de segredos.
- O banco (tabela `personal_access_tokens`) guarda só o **hash SHA-256** (`token_hash`, índice único) e o **prefixo de exibição** (`token_prefix`, os 12 primeiros caracteres, por exemplo `vrt_pat_Ab3x`).
- O valor completo aparece **uma única vez**, na resposta da criação. Depois a tela mostra só o prefixo.

### Regras

| Regra | Valor |
|---|---|
| Nome | 1 a 60 caracteres |
| Expiração | Obrigatória: de **1 hora** a **366 dias** a partir de agora (a tela oferece 7, 30, 90 dias, 1 ano ou data personalizada). Não existe token sem expiração |
| Tokens ativos por organizador | Até **10** (`TOO_MANY_TOKENS` acima disso) |
| Revogação | Imediata e definitiva; vale na chamada seguinte. Revogar de novo é idempotente |
| Situação | Ativo, Expira em breve (≤ 7 dias), Expirado, Revogado |
| Último uso | Atualizado com precisão de minutos |
| Aviso por e-mail | `access-token-expiring`, **7 dias antes** da expiração, uma vez por token (veja [`EMAILS.pt-BR.md`](EMAILS.pt-BR.md#aviso-de-expiração-de-token-de-acesso)) |
| Troca de senha | Os tokens continuam válidos (são independentes da senha) |
| Conta removida ou inativa | Todos os tokens deixam de funcionar |

Erros da criação (`400`, com `code`): `NAME_REQUIRED`, `NAME_TOO_LONG`, `EXPIRES_AT_INVALID`, `TOO_MANY_TOKENS`. Em conta sem MCP no plano (Gratuito ou Basic), a criação responde `403` `PLAN_LIMIT_REACHED` (`limit: "mcp"`).

### Autenticação na API

A API tem um esquema `PersonalAccessToken` ao lado do JWT do painel. Um policy scheme escolhe pelo cabeçalho: `Bearer vrt_pat_…` vai para o token pessoal; o resto, para o JWT. O token gera as **mesmas claims** do JWT (`sub`, `email`, `name`, mais `auth_method = pat` e `pat_id`), então `User.GetUserId()`, `[Authorize]`, o GraphQL e o escopo por dono funcionam sem mudança.

Token inválido, expirado, revogado ou de usuário inexistente recebe sempre a mesma resposta: `401` com `WWW-Authenticate: Bearer error="invalid_token"` e `code: TOKEN_INVALID` ("Token inválido, expirado ou revogado. Crie um novo em Conta > Tokens de acesso.").

Token válido de uma conta cujo plano efetivo não inclui o MCP (feature 017) recebe `403` com `code: PLAN_LIMIT_REACHED`, `limit: "mcp"`, `requiredPlan: "business"` e a mensagem "O MCP está disponível nos planos Business e Enterprise." (o handler do esquema `PersonalAccessToken` responde direto, antes do controller). O plano efetivo é lido com cache de 30 s, invalidado quando o plano muda.

### Rotas que exigem a sessão do painel

Estas rotas usam a política `InteractiveSession` (só JWT do login). Chamadas com token pessoal recebem `403` `INTERACTIVE_SESSION_REQUIRED`:

| Método | Rota |
|---|---|
| PUT | `api/auth/me` |
| POST | `api/auth/change-password` |
| POST | `api/auth/resend-confirmation` |
| * | `api/AccessToken/*` (`settings`, `list`, `insert`, `revoke/{patId}`) |
| POST / DELETE | `api/Billing/subscription` (contratar, upgrade, cancelar) |
| PUT | `api/Billing/plan`, `api/Billing/subscription/card` |
| GET / PUT | `api/Billing/profile` |
| GET / DELETE | `api/Billing/saved-card` |
| POST | `api/Billing/orders/{orderId}/cancel` |

Um token, portanto, nunca cria, lista nem revoga tokens. `GET api/auth/me` aceita token (ferramenta `account_get_profile`).

### Endpoints de gestão

| Método | Rota | Descrição |
|---|---|---|
| GET | `api/AccessToken/settings` | `mcpUrl` (de `Mcp__PublicUrl`), `tokenPrefix`, `maxActive` (10), `maxDays` (366) |
| GET | `api/AccessToken/list` | Tokens do organizador, mais recentes primeiro, com `activeCount` (nunca o valor nem o hash) |
| POST | `api/AccessToken/insert` | `{ name, expiresAt }` → `{ token, value }`; único momento em que `value` existe |
| POST | `api/AccessToken/revoke/{patId}` | Revoga; token de outro organizador → `404` |

---

## Como conectar

Troque `SEU_TOKEN` pelo valor copiado na criação e `{mcpUrl}` pelo endereço do ambiente (`http://localhost:5100/mcp` ou `https://viralt.site/mcp`). Logo após criar um token, a tela "Como usar" já mostra os blocos preenchidos.

### Claude Code

```bash
claude mcp add --transport http viralt {mcpUrl} --header "Authorization: Bearer SEU_TOKEN"
```

### Claude Desktop

Em `claude_desktop_config.json`, pelo conector `mcp-remote` (via `npx`, exige Node.js):

```json
{
  "mcpServers": {
    "viralt": {
      "command": "npx",
      "args": ["-y", "mcp-remote", "{mcpUrl}", "--header", "Authorization:${VIRALT_AUTH}"],
      "env": { "VIRALT_AUTH": "Bearer SEU_TOKEN" }
    }
  }
}
```

O cabeçalho vai pela variável de ambiente `VIRALT_AUTH` porque o Windows quebra o argumento no espaço de `Bearer SEU_TOKEN` (recomendação do README do `mcp-remote`). Funciona igual no macOS e no Linux. Reinicie o Claude Desktop depois de salvar.

### Cursor

Em `.cursor/mcp.json`:

```json
{
  "mcpServers": {
    "viralt": {
      "url": "{mcpUrl}",
      "headers": { "Authorization": "Bearer SEU_TOKEN" }
    }
  }
}
```

### VS Code

Em `.vscode/mcp.json` (a chave é `servers` e o tipo é `http`):

```json
{
  "servers": {
    "viralt": {
      "type": "http",
      "url": "{mcpUrl}",
      "headers": { "Authorization": "Bearer SEU_TOKEN" }
    }
  }
}
```

### Outro cliente MCP

- URL: `{mcpUrl}`
- Transporte: **Streamable HTTP**
- Cabeçalho: `Authorization: Bearer SEU_TOKEN`

### Cuidados de segurança

- O token dá acesso a **toda a conta**: não compartilhe e não versione arquivos de configuração com ele.
- Prefira expiração curta e um token por assistente/computador (nomes como "Claude no notebook").
- Se vazar, revogue na hora em Conta > Tokens de acesso.

---

## Ferramentas

São **61 ferramentas** (42 da feature 013, as 5 de marcas da feature 014, `campaign_get_performance` da feature 015, as 8 de time da feature 016, as 3 de plano da feature 017, `dashboard_get_overview` da feature 018 e `campaign_end` da feature 020). Nomes, descrições e parâmetros estão em inglês (padrão dos clientes MCP), com valores permitidos e exemplos. Anotações MCP: `readOnlyHint` nas leituras e `destructiveHint` nas destrutivas, para o assistente pedir confirmação antes de executar.

Convenções:

- **Listas** aceitam `skip` (padrão 0) e `take` (padrão 50, máximo 200) e devolvem `{ items, totalCount, hasMore, nextSkip }`.
- **Atualizações são patch**: a ferramenta lê o registro atual, aplica só os campos informados e envia o objeto completo ao `update` da API.
- Resultado em `structuredContent` (JSON camelCase igual ao da API) mais um texto curto. Datas em ISO 8601 UTC.
- Exportações (participantes e newsletter) voltam como **texto CSV**, nunca como link. O arquivo de envio moderado volta como conteúdo embutido, nunca por endereço público.

Tipos: **L** leitura, **E** escrita, **D** destrutiva (irreversível ou envia e-mail).

### Conta e números

| Ferramenta | Tipo | O que faz | Chamada na API |
|---|---|---|---|
| `account_get_profile` | L | Perfil do dono do token (id, nome, e-mail, e-mail confirmado, criação) | `GET api/auth/me` |
| `dashboard_get_analytics` | L | Totais da conta: campanhas ativas, participantes e pontos | GraphQL `dashboardAnalytics` |
| `dashboard_get_overview` | L | Visão geral de todas as campanhas que a conta lê (próprias e dos times) nos últimos `days` (7, 30 ou 90; padrão 30) no fuso `timezone` (IANA, opcional): totais (campanhas, ativas, participantes, pontos, indicações, visualizações), participantes novos por dia (dias zerados incluídos), retorno por tipo de tarefa (conclusões aprovadas, pontos, participantes e campanhas distintos) e as 5 campanhas com mais cadastros no período. Desqualificados e envios pendentes/recusados não contam; sem dados pessoais. `days` inválido → `INVALID_PERIOD`. Veja [`DESEMPENHO.pt-BR.md`](DESEMPENHO.pt-BR.md#visão-geral-da-conta-dashboard) | `GET api/Dashboard/overview` |
| `campaign_get_analytics` | L | Números de uma campanha: participantes, pontos, visualizações, conversão e indicações | GraphQL `campaignAnalytics` (+ `campaignById`) |
| `campaign_get_performance` | L | Desempenho de uma campanha (`campaignId`): participantes novos por dia no fuso da campanha (dias zerados incluídos, até 366 dias) e, para cada tarefa, conclusões aprovadas, pontos e participantes distintos, da melhor para a pior. Desqualificados e envios pendentes/recusados não contam. Veja [`DESEMPENHO.pt-BR.md`](DESEMPENHO.pt-BR.md) | `GET api/Campaign/performance/{campaignId}` |

### Plano e pagamentos

Só leitura (feature 017, veja [`PLANOS.pt-BR.md`](PLANOS.pt-BR.md)). Contratar, trocar, cancelar, pagar e mexer em CPF/CNPJ ou cartão ficam **só no painel** (`/account/plan`): essas rotas exigem a sessão do painel e estão em `ToolRouteMap.Excluded`, assim como o PDF do boleto e o webhook.

| Ferramenta | Tipo | O que faz | Chamada na API |
|---|---|---|---|
| `billing_plans_list` | L | Catálogo de planos (`key` free/basic/business/enterprise, `name`, `price` em BRL, `highlight`, `limits { campaigns, brands, team, allSocialActions, mcp, viraltBadge }`, `null` = ilimitado) e `payments { enabled, methods, minimumChargeBrl }`. Use para dizer qual plano libera um limite após `PLAN_LIMIT_REACHED` | `GET api/Billing/plans` |
| `billing_subscription_get` | L | Plano efetivo e assinatura: `planKey`, `planName`, `planRenewsAt`, `status` (`null`, `pending`, `active`, `overdue`, `canceled`), `nextDueDate`, `nextChargeAmount`, `paymentMethod`, `card { brand, last4 }`, `scheduledPlanKey`, `cancelAtPeriodEnd`, `overdue`, `pendingOrderId`, `usage { campaigns, brands, members }`, `limits` | `GET api/Billing/subscription` |
| `billing_orders_list` | L | Histórico de pagamentos, mais recente primeiro (`orderId`, `kind` subscription/upgrade/renewal, `planKey`, `amount`, `paymentMethod`, `status`, `dueDate`, `paidAt`, `createdAt`). Paginado com `skip`/`take` (padrão 20, máximo 100) | `GET api/Billing/orders` |

Como o MCP só funciona nos planos Business e Enterprise, essas ferramentas respondem `PLAN_LIMIT_REACHED` (`limit: "mcp"`) em conta no Gratuito ou no Basic, como todas as outras.

### Marcas

Toda campanha pertence a uma marca (feature 014, veja [`MARCAS.pt-BR.md`](MARCAS.pt-BR.md)). Antes de `campaign_create`, pegue o `brandId` com `brand_list` ou crie a marca com `brand_create`. Desde a feature 017, os limites de marcas e de campanhas vêm do **plano** do dono (`count` e `max` em `brand_list`; `max: null` = ilimitado). Acima do limite, `brand_create`, `campaign_create` e `campaign_duplicate` recebem `403` `PLAN_LIMIT_REACHED` com `limit` (`brands` ou `campaigns`), `current`, `max` e `requiredPlan`; veja [`PLANOS.pt-BR.md`](PLANOS.pt-BR.md#limites).

| Ferramenta | Tipo | O que faz | Chamada na API |
|---|---|---|---|
| `brand_list` | L | Marcas da conta (logo, site, e-mail de contato, perfis, `campaignCount`), mais `count` e `max`. A descrição traz o catálogo de redes | `GET api/Brand/list` |
| `brand_get` | L | Marca completa por `brandId` | `GET api/Brand/get/{id}` |
| `brand_create` | E | Cria uma marca (`name` obrigatório; `logoImage`, `websiteUrl`, `contactEmail`, `showContactEmail`, `profiles [{ network, url, label }]` opcionais). Exige e-mail da conta confirmado; recusa acima do limite do plano (`PLAN_LIMIT_REACHED`, `limit: "brands"`) | `POST api/Brand/insert` |
| `brand_update` | E | Altera a marca (patch: lê a marca, mescla e salva inteira). `profiles`, quando enviado, **substitui** a lista (inclua os que ficam). A mudança vale para todas as campanhas da marca | `GET api/Brand/get/{id}` + `POST api/Brand/update` |
| `brand_delete` | D | Exclui uma marca **sem campanhas** (e o logo), liberando a vaga do limite. Com campanhas → `BRAND_HAS_CAMPAIGNS` | `DELETE api/Brand/delete/{id}` |

- **Redes** (`network`): 1 Instagram, 2 Facebook, 3 X, 4 TikTok, 5 YouTube, 6 LinkedIn, 7 Threads, 8 Pinterest, 9 Twitch, 10 Telegram, 11 Discord, 12 Spotify, 13 SoundCloud, 14 Bluesky, 15 Kick, 16 Reddit, 17 Snapchat, 18 Tumblr, 19 Medium, 20 Substack, 21 Patreon, 22 Vimeo, 23 Bandcamp, 24 Steam, 25 Etsy, 26 eBay, 27 Goodreads; **99** = link extra com rótulo (até 10). Um perfil por rede, no domínio da rede.
- **Logo**: envie antes com `image_upload_campaign` e passe a `key` em `logoImage`.
- `GET api/Brand/networks` (catálogo estático) não tem ferramenta: fica em `ToolRouteMap.Excluded`, porque o catálogo já vai nas descrições.
- **Times (feature 016)**: `brand_list` e `brand_get` incluem as marcas dos times de que a conta é membro, com `owner { userId, name }` e `access { role, canWrite, canViewPersonalData }`; `count` e `max` seguem só as marcas próprias. `brand_create` cria só na própria conta; `brand_update` exige gravação na marca; `brand_delete` é só do dono (`ACCESS_OWNER_REQUIRED`).

### Time

Cada conta tem o próprio time (feature 016, veja [`TIMES.pt-BR.md`](TIMES.pt-BR.md)). As ferramentas de gestão agem sobre o time **do dono do token**; `team_memberships_list` e `team_leave` sobre os times de que ele é membro.

| Ferramenta | Tipo | O que faz | Chamada na API |
|---|---|---|---|
| `team_get` | L | Membros (`writeBrandIds`), convites pendentes, marcas do dono, `maxMembers` (`null` = ilimitado), `teamIncluded` e `count` | `GET api/Team` |
| `team_memberships_list` | L | Times de outros donos de que a conta é membro, com as marcas em que pode gravar, `ownerPlan` e `suspended` (dono no Gratuito) | `GET api/Team/memberships` |
| `team_invite_email` | E (envia e-mail) | Convida um e-mail (link de 7 dias, só aquele e-mail aceita, uso único). Reenviar para um e-mail pendente revoga o anterior. Até 30 por dia (`TEAM_INVITE_LIMIT`) | `POST api/Team/invite-email` |
| `team_invite_link_create` | E | Gera link de convite (`expiresInDays` 1–30, padrão 7; `maxUses` 1–100 ou ilimitado). A URL volta **uma única vez** | `POST api/Team/invite-link` |
| `team_invite_revoke` | D | Revoga um convite pendente | `DELETE api/Team/invite/{inviteId}` |
| `team_member_remove` | D | Remove o membro e as permissões dele; o acesso termina na hora | `DELETE api/Team/member/{memberUserId}` |
| `team_member_set_permissions` | E | **Substitui** a lista de marcas do dono em que o membro pode gravar (`writeBrandIds`; lista vazia = só leitura) | `PUT api/Team/member/{memberUserId}/permissions` |
| `team_leave` | D | A conta sai do time de outro dono e perde o acesso na hora | `POST api/Team/leave/{ownerUserId}` |

- **Aceitar convite** não tem ferramenta: `POST api/TeamInvite/accept` exige a sessão do painel (`INTERACTIVE_SESSION_REQUIRED` com token) e fica em `ToolRouteMap.Excluded`. A prévia `GET api/TeamInvite/{token}` é anônima.
- Códigos que passam sem mudança: `ALREADY_MEMBER`, `CANNOT_INVITE_SELF`, `INVALID_EMAIL`, `TEAM_INVITE_LIMIT`, `INVALID_INVITE_LINK`, `ACCESS_OWNER_REQUIRED`, `PLAN_LIMIT_REACHED` (`limit: "team"`: o plano da conta não inclui time); `INVITE_NOT_FOUND` e `MEMBER_NOT_FOUND` chegam como `NOT_FOUND`. O time é ilimitado nos planos pagos (feature 017); `TEAM_FULL` deixou de existir.

### Campanhas

| Ferramenta | Tipo | O que faz | Chamada na API |
|---|---|---|---|
| `campaigns_list` | L | Lista as campanhas, mais recentes primeiro, com filtros `search`, `status` e `brandId` (só as campanhas dessa marca, de `brand_list`), combinados | GraphQL `campaigns` |
| `campaign_get` | L | Campanha completa por `campaignId` ou `slug`, com tarefas, campos, prêmios, `brandId` e `brand`. O `logoImageUrl` é o logo da marca (ou `null`) | GraphQL `campaignById` / `campaignBySlug` |
| `campaign_create` | E | Cria uma campanha não publicada. Obrigatórios: `title` e **`brandId`** (sem ele, o MCP recusa com `BRAND_REQUIRED` antes de chamar a API; marca inexistente ou de outra conta → `NOT_FOUND`, o `404` `BRAND_NOT_FOUND` da API). Exige e-mail da conta confirmado. O logo vem da marca | `POST api/Campaign/insert` |
| `campaign_update` | E | Altera a campanha (patch). Aceita `brandId`: a troca só é permitida enquanto a campanha não está publicada e não tem participantes (`BRAND_CHANGE_NOT_ALLOWED`) | `GET api/Campaign/get/{id}` + `POST api/Campaign/update` |
| `campaign_set_published` | E | Publica ou despublica (publicar exige ao menos uma tarefa) | `GET api/Campaign/get/{id}` + `POST api/Campaign/update` |
| `campaign_duplicate` | E | Cria uma cópia não publicada ("(Copy)", slug novo, contadores zerados). Exige e-mail da conta confirmado | `POST api/Campaign/duplicate/{id}` |
| `campaign_end` | D | Encerra a campanha (`campaignId`; status 3 Encerrada): a página pública para de aceitar participantes e passa a mostrar os ganhadores. Não muda `endTime`, publicação nem ganhadores; idempotente. Exige gravação na marca (`ACCESS_WRITE_REQUIRED`); campanha arquivada → `CAMPAIGN_ARCHIVED`. Não se desfaz pelo painel: confirme com o usuário. Veja [`E2E.pt-BR.md`](E2E.pt-BR.md#encerrar-campanha) | `POST api/Campaign/end/{id}` |
| `campaign_delete` | D | Exclui a campanha e as imagens dela | `DELETE api/Campaign/delete/{id}` |

**Times nas campanhas (feature 016).** `campaigns_list` e `campaign_get` incluem as campanhas das marcas do time, com `owner`, `access` e `createdByUserId`. Criar, editar, publicar, duplicar, encerrar e excluir exigem gravação na marca (`ACCESS_WRITE_REQUIRED`); a campanha criada por um membro pertence ao dono da marca. Trocar a marca exige gravação na origem e no destino, do mesmo dono.

**Encerrar e rotas de teste (feature 020).** `campaign_end` é o equivalente do botão "Encerrar campanha" do painel. As rotas anônimas `GET api/environment` (estágio da instância e modo de pagamentos) e `POST api/testing/confirm-email` (atalho do teste E2E, só fora de produção e com a chave de testes) não têm ferramenta e ficam em `ToolRouteMap.Excluded`; veja [`E2E.pt-BR.md`](E2E.pt-BR.md).

**Limite de campanhas (feature 017).** `campaign_create` e `campaign_duplicate` contam as campanhas do **dono da marca** contra o plano dele (Gratuito 1, Basic 10, Business e Enterprise ilimitadas); acima disso, `PLAN_LIMIT_REACHED` (`limit: "campaigns"`). Nada é apagado nem despublicado quando a conta cai de plano. Criar uma tarefa (ou trocar o tipo dela) com as ações de Instagram 2 e 53–57 exige plano pago (`limit: "social"`; `entry_types_catalog` marca `requiresPaidPlan`); tarefas que já existem continuam funcionando e podem ser editadas sem trocar o tipo.

**E-mail confirmado obrigatório.** Desde a feature 016, se o e-mail da conta dona do token não estiver confirmado (`users.email_confirmed_at` nulo), **toda ferramenta** falha com `EMAIL_NOT_CONFIRMED` (`403` da API), inclusive as leituras. A API confere a confirmação no banco (cache de 30 s invalidado ao confirmar), então tudo volta a funcionar logo depois que o organizador abre o link, sem trocar de token. Trocar o e-mail da conta zera a confirmação. O MCP não reenvia o link: `resend-confirmation` exige a sessão do painel (veja [Rotas que exigem a sessão do painel](#rotas-que-exigem-a-sessão-do-painel)). Detalhes em [`EMAILS.pt-BR.md`](EMAILS.pt-BR.md#e-mail-confirmado-obrigatório).

### Tarefas (métodos de pontuar)

| Ferramenta | Tipo | O que faz | Chamada na API |
|---|---|---|---|
| `entry_types_catalog` | L | Tipos de tarefa habilitados, campos exigidos por tipo, únicos e diários | Estático no MCP (`EntryActionTypes.Enabled`, de `Viralt.DTO`) |
| `entries_list` | L | Tarefas da campanha na ordem salva, com `stats` (aprovados/pendentes/recusados) e o código secreto, como no painel | `GET api/CampaignEntry/list/{campaignId}` |
| `entry_create` | E | Adiciona uma tarefa (`entryType`, `title`, `entries` + campos do tipo, `useBrandProfile`) | `POST api/CampaignEntry/insert` (+ `list`) |
| `entry_update` | E | Altera uma tarefa (patch; aceita `useBrandProfile`) | `GET api/CampaignEntry/list/{campaignId}` + `POST api/CampaignEntry/update` |

**Perfil da marca × link de conteúdo (feature 014).** `useBrandProfile: true` faz a tarefa usar o perfil da marca da campanha na rede do tipo (ou o site da marca, no tipo 1 Visitar página); sem o perfil na marca, a API responde `BRAND_PROFILE_MISSING` (cadastre-o com `brand_update`). Seguir perfil (2) e Visitar perfil (52) do Instagram sempre usam o perfil da marca. Com `useBrandProfile: false`, o `targetUrl` precisa pertencer à marca (site, perfil da rede ou link extra); senão, `URL_NOT_FROM_BRAND`. `entries_list` devolve o `targetUrl` já resolvido. Regras completas em [`MARCAS.pt-BR.md`](MARCAS.pt-BR.md#tarefas-perfil-da-marca--link-de-conteúdo).
| `entries_reorder` | E | Define a ordem (`[{ entryId, sortOrder }]`) | `POST api/CampaignEntry/reorder` |
| `entry_delete` | D | Exclui uma tarefa | `DELETE api/CampaignEntry/delete/{id}` |

### Campos do formulário

| Ferramenta | Tipo | O que faz | Chamada na API |
|---|---|---|---|
| `field_create` | E | Adiciona um campo extra ao formulário de inscrição | `POST api/CampaignField/insert` |
| `field_update` | E | Altera um campo (patch) | GraphQL `campaignById` + `POST api/CampaignField/update` |
| `field_delete` | D | Exclui um campo | `DELETE api/CampaignField/delete/{id}` |

### Prêmios

| Ferramenta | Tipo | O que faz | Chamada na API |
|---|---|---|---|
| `prizes_list` | L | Prêmios da campanha por `sortOrder` (o cupom não aparece) | GraphQL `prizesByCampaign` (+ `campaignById`) |
| `prize_create` | E | Adiciona um prêmio (físico, digital ou cupom) | `POST api/Prize/insert` |
| `prize_update` | E | Altera um prêmio (patch; o cupom é preservado se não informado) | `GET api/Prize/get/{id}` + `POST api/Prize/update` |
| `prize_delete` | D | Exclui o prêmio (e a imagem, se não for mais usada) | `DELETE api/Prize/delete/{id}` |

### Imagens

| Ferramenta | Tipo | O que faz | Chamada na API |
|---|---|---|---|
| `image_upload_campaign` | E | Envia uma imagem (`fileName` + `contentBase64`; JPG, PNG, GIF ou WEBP, até 5 MB, tipo pelo conteúdo) e devolve `key` e `url`. A `key` vai nos campos de imagem da campanha (capa e fundo), do prêmio ou no `logoImage` da marca (`brand_create`/`brand_update`). `brandId` opcional: para gravar em marca de outro dono do time (exige gravação; a chave vai para a pasta do dono) | `POST api/Image/campaign` (multipart) |

### Participantes

| Ferramenta | Tipo | O que faz | Chamada na API |
|---|---|---|---|
| `participants_list` | L | Participantes com filtros (`search`, `isWinner`, `isDisqualified`, `emailVerified`) e ordem `recent` ou `points` | GraphQL `clientsByCampaign` (+ `campaignById`) |
| `participant_get` | L | Um participante (sem e-mail e telefone) | GraphQL `clientById` |
| `participants_leaderboard` | L | Ranking por pontos, sem desclassificados (`take` ≤ 100, padrão 10) | GraphQL `clientsByCampaign` (+ `campaignById`) |
| `participants_export` | L | Todos os participantes em CSV (contém dados pessoais) | `GET api/Client/export/{campaignId}` |
| `participant_disqualify` | D | Desclassifica (fora do sorteio e do ranking) | `POST api/Client/disqualify/{id}` |
| `participant_delete` | D | Exclui o participante e os dados dele | `DELETE api/Client/delete/{id}` |
| `answers_list` | L | Respostas das tarefas 7, 8, 22 e 46 (pergunta, código, carteira e pesquisa) | `GET api/Client/answers/{campaignId}` |
| `newsletter_export` | L | Consentimentos da newsletter (tarefa 4) em CSV | `GET api/Client/newsletter/{campaignId}` |

### Moderação

| Ferramenta | Tipo | O que faz | Chamada na API |
|---|---|---|---|
| `entry_submissions_list` | L | Envios das tarefas moderadas (5 e 16), com filtro `status` 1 aprovado / 2 pendente / 3 recusado | `GET api/Client/submissions/{campaignId}` |
| `entry_submission_get_file` | L | Arquivo privado do envio (imagem ou PDF, até 10 MB) como conteúdo embutido | `GET api/Client/submission-file/{clientEntryId}` |
| `entry_submission_approve` | E | Aprova o envio; os pontos entram na hora | `POST api/Client/submissions/{clientEntryId}/approve` |
| `entry_submission_reject` | D | Recusa o envio com motivo opcional (até 300 caracteres); o participante pode reenviar | `POST api/Client/submissions/{clientEntryId}/reject` |
| `gallery_submissions_list` | L | Envios da galeria (concursos/UGC) | `GET api/Submission/listbycampaign/{campaignId}` |
| `gallery_submission_moderate` | E | Aprova (1) ou recusa (2) um envio da galeria | `POST api/Submission/moderate` |

### Ganhadores

| Ferramenta | Tipo | O que faz | Chamada na API |
|---|---|---|---|
| `winners_list` | L | Ganhadores, mais recentes primeiro (método, notificado, resgatado) | GraphQL `winnersByCampaign` (+ `campaignById`) |
| `winners_draw` | D | Sorteia `winnerCount` ganhadores (1 aleatório ponderado por pontos, 2 ranking) | `POST api/Campaign/draw/{id}` |
| `winner_notify` | D (envia e-mail) | Avisa um ganhador por e-mail; chamar de novo envia outro | `POST api/Winner/notify/{winnerId}` |
| `winners_notify_all` | D (envia e-mail) | Avisa todos os ganhadores da campanha | `POST api/Winner/notifyall/{campaignId}` |

### Leituras novas na API

A feature 013 criou duas leituras REST para as ferramentas de patch, porque o GraphQL esconde campos que o `update` precisa receber de volta:

| Rota | Devolve | Usada por |
|---|---|---|
| `GET api/Campaign/get/{id}` | `CampaignInfo` completo (inclui senha da página, países permitidos e textos do e-mail de boas-vindas) | `campaign_update`, `campaign_set_published` |
| `GET api/Prize/get/{id}` | `PrizeInfo` completo (inclui `couponCode`) | `prize_update` |

As duas são escopadas ao dono: registro de outro organizador ou inexistente responde `404`.

### Fora do MCP

`api/auth/*` (exceto `GET api/auth/me`), `api/AccessToken/*`, `GET api/Brand/networks` (catálogo estático, já descrito nas ferramentas), `api/TeamInvite/*` (prévia anônima e aceite com sessão do painel), as rotas de cobrança que pagam, trocam o plano ou mostram dados do pagador (`POST`/`DELETE api/Billing/subscription`, `PUT api/Billing/plan`, `PUT api/Billing/subscription/card`, `api/Billing/profile`, `api/Billing/saved-card`, `GET api/Billing/plan/preview`, `GET api/Billing/orders/{orderId}/payment`, `GET api/Billing/orders/{orderId}/boleto.pdf`, `POST api/Billing/orders/{orderId}/cancel`), o webhook `POST api/webhooks/payments`, `api/Public/*`, `api/External/*`, `api/dev/*`, `api/Original/*`, `POST api/Image/uploadImageUser` e as consultas do GraphQL público.

---

## Limites

| Limite | Valor | Resposta |
|---|---|---|
| Chamadas por token | **60 por minuto** (janela fixa, particionada pelo SHA-256 do token) | `429` `RATE_LIMITED` + `Retry-After` |
| Tokens inválidos por IP | **10 respostas `401` em 1 minuto** bloqueiam o IP por **5 minutos** | `429` `TOO_MANY_INVALID_TOKENS` + `Retry-After` |
| Token já recusado pela API | Lembrado por 10 minutos: a próxima chamada com ele recebe `401` sem ir à API | `401` `TOKEN_INVALID` |
| Paginação | `take` padrão 50, máximo 200 (ranking: padrão 10, máximo 100) | — |
| Imagem | até 5 MB decodificada | Erro da API |

Os limites ficam no MCP porque é ele quem vê o IP do cliente (a API vê só o IP do pod do MCP). Os contadores são em memória, por réplica. Os limites da própria API continuam valendo.

---

## Erros

Toda falha volta como resultado com `isError: true`, texto `"{code}: {mensagem}"` e `structuredContent { code, mensagem, erros }`, sem detalhes internos.

| `code` | Quando |
|---|---|
| `TOKEN_REQUIRED` | Sem cabeçalho `Authorization: Bearer vrt_pat_…` ou com formato inválido (`401` antes de chamar a API) |
| `TOKEN_INVALID` | Token inválido, expirado ou revogado (`401`); a mensagem orienta a criar outro token |
| `NOT_FOUND` | `404` da API: registro inexistente ou de outro organizador |
| `UPSTREAM_ERROR` | `5xx` da API ou falha de rede, sem detalhes |
| `RATE_LIMITED`, `TOO_MANY_INVALID_TOKENS` | Limites acima |
| `INVALID_ARGUMENT`, `FILE_TOO_LARGE` | Validação feita no próprio MCP (parâmetro ausente, base64 inválido, arquivo grande) |
| `EMAIL_NOT_CONFIRMED` | `403` da API em qualquer ferramenta (feature 016): o e-mail da conta ainda não foi confirmado. O organizador precisa abrir o link de confirmação (reenvio pelo painel) e tentar de novo, sem trocar de token |
| `ACCESS_WRITE_REQUIRED` | `403`: membro de time sem gravação na marca tentou gravar ou ler dados pessoais (exportações, respostas, envios, sorteio) |
| `ACCESS_OWNER_REQUIRED` | `403`: membro de time tentou ação exclusiva do dono (excluir marca) |
| `PLAN_LIMIT_REACHED` | `403` da API (feature 017): ação acima do limite do plano do dono, ou token de conta sem MCP no plano (Gratuito/Basic) em qualquer ferramenta. Mensagem da API sem mudança; `erros` traz `limit: {campaigns\|brands\|team\|mcp\|social}`, `usage: {current} of {max\|unlimited}` e `requiredPlan: {key}`. O assistente deve orientar o upgrade no painel (`billing_plans_list` mostra os planos). Veja [`PLANOS.pt-BR.md`](PLANOS.pt-BR.md#limites) |
| Códigos de time da API | `ALREADY_MEMBER`, `CANNOT_INVITE_SELF`, `INVALID_EMAIL`, `TEAM_INVITE_LIMIT`, `INVALID_INVITE_LINK`. Veja [`TIMES.pt-BR.md`](TIMES.pt-BR.md#códigos-de-erro) |
| `BRAND_REQUIRED` | `campaign_create` sem `brandId` (recusado no próprio MCP) |
| Códigos de marca da API | `INVALID_BRAND_PROFILE`, `BRAND_HAS_CAMPAIGNS`, `BRAND_PROFILE_IN_USE` (com as campanhas em `erros`), `BRAND_CHANGE_NOT_ALLOWED`, `BRAND_PROFILE_MISSING`, `URL_NOT_FROM_BRAND`. Veja [`MARCAS.pt-BR.md`](MARCAS.pt-BR.md#códigos-de-erro) |
| Códigos da API | Passam sem mudança: os mesmos do painel, por exemplo os do validador de tarefas, `SUBMISSION_PENDING`, `INVALID_SURVEY`, `EXPIRES_AT_INVALID` |

---

## Logs

O MCP registra cada chamada de ferramenta (categoria `Viralt.Mcp.ToolCalls`) com:

```
MCP tool call token={TokenPrefix} tool={Tool} status={Status} durationMs={DurationMs}
```

- `token` é só o **prefixo de 12 caracteres** (`vrt_pat_XXXX`); `status` é `ok` ou o código do erro.
- **Nunca** vão para o log: o valor do token, os argumentos, o conteúdo de arquivos, as respostas nem dados pessoais de participantes. O `HttpClient` do MCP não registra cabeçalhos.
- Na API, o handler do token registra só o `pat_id`.

---

## Regra de manutenção

**Todo endpoint novo do organizador na API ganha a ferramenta MCP correspondente na mesma entrega** (FR-026). Rotas que ficam de fora de propósito entram na lista de exclusões com o motivo.

- O mapa único ferramenta → rotas fica em `backend/Viralt.Mcp/Tools/ToolRouteMap.cs` (`Tools` e `Excluded`); as rotas REST são as constantes de `backend/Viralt.Mcp/Api/ApiRoutes.cs`.
- O teste **`RouteCoverageTests`** (`Viralt.Mcp.Tests`) lê por reflexão todas as rotas `[Authorize]` dos controllers da API e **falha** se aparecer rota que não está em `ToolRouteMap.Tools` nem em `ToolRouteMap.Excluded`.

Passo a passo para um endpoint novo:

1. Crie a constante da rota em `ApiRoutes.cs`.
2. Crie a ferramenta em `backend/Viralt.Mcp/Tools/` (nome `snake_case` `<área>_<ação>`, descrição e parâmetros em inglês, anotações `ReadOnly`/`Destructive`/`Idempotent` corretas).
3. Registre-a em `ToolRouteMap.Tools` (ou, se for fora do escopo, em `Excluded` com o motivo).
4. Atualize a tabela de [Ferramentas](#ferramentas) deste documento.
5. Rode `dotnet test`.

---

## Referência para desenvolvimento

### Execução local

```bash
# Docker (no WSL2): sobe banco, API, web e MCP
docker compose up -d --build
curl http://localhost:5100/health

# Sem Docker
cd backend
dotnet run --project Viralt.Mcp
```

O serviço `viralt-mcp` do `docker-compose.yml` publica `${MCP_PORT:-5100}:8080` e aponta para `ViraltApi__BaseUrl=http://viralt-api:8080`. Para inspecionar as ferramentas, use o MCP Inspector contra `http://localhost:5100/mcp` com o cabeçalho `Authorization`.

### Configuração

| Chave | Onde | Uso |
|---|---|---|
| `ViraltApi__BaseUrl` | MCP | Endereço interno da API (compose: `http://viralt-api:8080`) |
| `Mcp__PublicUrl` | API | Endereço público do MCP mostrado na tela de tokens (`GET api/AccessToken/settings`); no `.env`, `MCP_PUBLIC_URL` (padrão `http://localhost:5100/mcp`); no cluster, configmap da API |
| `MCP_PORT` | `.env` | Porta local do MCP (padrão `5100`) |

### Arquivos principais

| Camada | Arquivo |
|---|---|
| Servidor MCP | `backend/Viralt.Mcp/Program.cs` |
| Repasse do token e formato | `backend/Viralt.Mcp/Auth/BearerPassthrough.cs` |
| Limites | `backend/Viralt.Mcp/Limits/McpLimits.cs`, `AuthFailureTracker.cs` |
| Cliente da API, rotas e consultas | `backend/Viralt.Mcp/Api/ViraltApiClient.cs`, `ApiRoutes.cs`, `GraphQLQueries.cs` |
| Ferramentas e mapa de rotas | `backend/Viralt.Mcp/Tools/*Tools.cs`, `ToolRouteMap.cs` |
| Catálogo de tipos de tarefa | `backend/Viralt.Mcp/Catalog/EntryTypesCatalog.cs` |
| Log das chamadas | `backend/Viralt.Mcp/Logging/ToolCallLogger.cs` |
| Token: modelo, serviço e validador | `backend/Viralt.Domain/Models/PersonalAccessToken.cs`, `Services/AccessTokenService.cs`, `Validators/AccessTokenInsertValidator.cs` |
| Autenticação na API | `backend/Viralt.API/Auth/` |
| Endpoints de tokens | `backend/Viralt.API/Controllers/AccessTokenController.cs` |
| Aviso de expiração | `backend/Viralt.API/Services/AccessTokenExpiryNoticeService.cs` |
| Tela "Tokens de acesso" | `frontend/src/Pages/AccessTokenPage/` (design em `docs/design/access-tokens.md`) |
| Container e cluster | `backend/Viralt.Mcp/Dockerfile`, `docker-compose.yml`, `deploy/k8s/viralt/ingress-stream.yaml` |
| Ferramentas de marca | `backend/Viralt.Mcp/Tools/BrandTools.cs` (feature 014, [`MARCAS.pt-BR.md`](MARCAS.pt-BR.md)) |
| Ferramentas de time | `backend/Viralt.Mcp/Tools/TeamTools.cs` (feature 016, [`TIMES.pt-BR.md`](TIMES.pt-BR.md)) |
| Ferramentas de plano | `backend/Viralt.Mcp/Tools/BillingTools.cs` (feature 017, [`PLANOS.pt-BR.md`](PLANOS.pt-BR.md)) |
| MCP como recurso do plano | `backend/Viralt.Domain/Services/PlanLimitService.cs` (`EnsureMcpAllowed`), `backend/Viralt.API/Auth/PersonalAccessTokenHandler.cs` |
| Especificação | `specs/013-mcp-server/`; deltas em `specs/014-brands/contracts/mcp-tools.md`, `specs/016-teams/contracts/mcp-tools.md`, `specs/017-asaas-plans/contracts/mcp-tools.md` e `specs/018-payment-wizard-dashboard/contracts/mcp-tools.md` |
