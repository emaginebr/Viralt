# Times

> Como funcionam o time de cada conta, os convites por e-mail e por link, os papéis (dono, gravação, leitura), a matriz de acesso, a exigência de e-mail confirmado em todo o painel, o time como recurso dos planos pagos, as ferramentas MCP de time e a configuração.

**Created:** 2026-12-11
**Last Updated:** 2026-12-13

---

## Sumário

1. [Conceito](#conceito)
2. [Papéis](#papéis)
3. [Convites](#convites)
4. [Matriz de acesso](#matriz-de-acesso)
5. [Campanhas e imagens criadas por membros](#campanhas-e-imagens-criadas-por-membros)
6. [E-mail confirmado obrigatório](#e-mail-confirmado-obrigatório)
7. [Painel](#painel)
8. [Endpoints](#endpoints)
9. [Códigos de erro](#códigos-de-erro)
10. [MCP](#mcp)
11. [Dados](#dados)
12. [Configuração](#configuração)
13. [Referência para desenvolvimento](#referência-para-desenvolvimento)

---

## Conceito

Desde a feature 016, **cada conta tem o próprio time**, do qual é a dona. O time reúne as marcas do dono (e as campanhas delas) e os membros convidados. Não há tabela de times nem nome de time: o time é o próprio usuário.

- Uma conta pode ser **dona do próprio time** e **membro de times de outras contas** ao mesmo tempo.
- Todo membro **lê** todas as marcas do time e as campanhas delas.
- O dono libera **gravação por marca** para cada membro.
- Toda marca tem **um único dono** (o dono do time); membros com gravação nunca viram donos. Transferência de propriedade fica fora do escopo.
- **Plano (feature 017)**: o time é recurso dos planos pagos (Basic, Business e Enterprise), **sem limite de membros**. No Gratuito a conta não convida ninguém. O antigo teto de 20 membros (`Teams:MaxMembers`, código `TEAM_FULL`) foi removido. Veja [Time e plano](#time-e-plano).
- Os limites de marcas e de campanhas vêm do **plano do dono**: membros não consomem nem ampliam esses limites, e campanhas criadas por membros contam para o dono da marca.

### Time e plano

| Situação | Comportamento |
|---|---|
| Dono no Gratuito convida (e-mail ou link) | `403` `PLAN_LIMIT_REACHED` (`limit: "team"`, `requiredPlan: "basic"`): "O plano Gratuito não inclui time. Faça upgrade para convidar pessoas e trabalhar em equipe." |
| Alguém aceita convite de um dono que está no Gratuito (`accept` e `accept-pending`) | `403` `PLAN_LIMIT_REACHED` (`limit: "team"`): "O plano do dono deste time não inclui time. Peça ao dono para fazer upgrade." |
| Dono volta ao Gratuito (fim do período pago ou inadimplência) | Os membros **perdem o acesso** às marcas e campanhas dele enquanto durar o Gratuito, mas o vínculo e as permissões ficam guardados. `GET api/Team/memberships` mostra o time com `suspended: true` |
| Dono volta a um plano pago | O acesso volta na hora, com as mesmas permissões |

`GET api/Team` traz `teamIncluded` (o plano do dono inclui time) e `maxMembers` (`null` = ilimitado). Cada item de `GET api/Team/memberships` traz `ownerPlan` (chave do plano efetivo do dono) e `suspended`. O plano efetivo é lido com cache de 30 s, invalidado quando o plano muda. Detalhes dos planos em [`PLANOS.pt-BR.md`](PLANOS.pt-BR.md).

```mermaid
erDiagram
    users ||--o{ team_members : "dono do time (owner_user_id)"
    users ||--o{ team_members : "membro (member_user_id)"
    users ||--o{ brands : "dono"
    brands ||--o{ brand_write_permissions : "gravação por membro"
    users ||--o{ brand_write_permissions : "membro com gravação"
    users ||--o{ team_invites : "convites do dono"
    brands ||--o{ campaigns : "campanhas (user_id = dono da marca)"
```

---

## Papéis

O papel é calculado a cada pedido (não é guardado) e vale na hora: retirar uma permissão ou remover um membro tem efeito na próxima ação, sem novo login.

| Papel na marca | Condição | O que pode |
|---|---|---|
| `owner` | `brands.user_id` = usuário | Tudo, inclusive criar e excluir marcas e gerenciar o time |
| `writer` | Membro do time do dono **e** linha em `brand_write_permissions` | Leitura + gravação + dados pessoais dos participantes, só naquela marca |
| `reader` | Membro do time do dono, sem gravação na marca | Só leitura, sem dados pessoais |
| `none` | Demais | Nada (`404`, como se não existisse) |

Marcas e campanhas (REST e GraphQL admin) devolvem:

- `owner { userId, name }`;
- `access { role, canWrite, canViewPersonalData }`, em que `canWrite = canViewPersonalData = role ∈ {owner, writer}`;
- campanhas também trazem `createdByUserId` (quem criou ou duplicou).

**Gravação numa marca libera**: editar os dados da marca (nome, logo, site, e-mail de contato, perfis) e, nas campanhas da marca, criar, editar, duplicar, publicar e despublicar, excluir, tarefas, prêmios, campos, participantes, moderação, sorteio e avisos aos ganhadores.

**Só o dono**: criar e excluir marca, gerenciar membros, convites e permissões. Tokens de acesso e dados da conta são sempre só do próprio usuário.

---

## Convites

Só o dono convida. Quem aceita precisa ter **conta com e-mail confirmado** e entra no time na hora.

| | Convite por e-mail | Convite por link |
|---|---|---|
| Destinatário | Só aquele e-mail (comparado com o e-mail da conta que aceita) | Qualquer pessoa com conta confirmada |
| Validade | **7 dias** (`Teams:EmailInviteDays`) | **1 a 30 dias**, padrão 7 (`Teams:LinkInviteMaxDays`) |
| Usos | Uso único | `maxUses` de 1 a 100, ou ilimitado (`null`) |
| Envio | E-mail `team-invite` (pt) com o link `{Frontend:BaseUrl}/invite/{token}` | A URL aparece **uma única vez**, na resposta da criação. Para recuperar, revogue e gere outro |
| Repetição | Convidar de novo um e-mail com convite pendente **revoga o anterior** e cria outro (um pendente por e-mail) | Vários links podem coexistir |
| Limite | **30 convites por e-mail por dia por dono** (`TEAM_INVITE_LIMIT`) + policy `email` (10/min por IP) | — |
| Revogação | A qualquer momento (`DELETE api/Team/invite/{id}`) | A qualquer momento |

- **Token**: `vrt_inv_` + 32 bytes aleatórios. O banco guarda só o **SHA-256** (`token_hash`) e o prefixo de 12 caracteres (`token_prefix`) para exibição, como nos tokens de acesso pessoais.
- **Situação efetiva**: revogado → `revoked`; aceito (e-mail) → `accepted`; vencido ou com `use_count >= max_uses` → `expired`; senão `pending`.
- **Falha no envio do e-mail**: o convite fica criado e a resposta avisa ("Convite criado, mas o e-mail não pôde ser enviado agora. Tente reenviar em alguns minutos.").
- Convidar o próprio e-mail → `CANNOT_INVITE_SELF`; quem já é membro → `409` `ALREADY_MEMBER`; dono no Gratuito → `403` `PLAN_LIMIT_REACHED` (`limit: "team"`). Não há teto de membros nos planos pagos.
- **Aceite** (`POST api/TeamInvite/accept`): exige a **sessão do painel** (JWT do login; token pessoal → `403` `INTERACTIVE_SESSION_REQUIRED`) e e-mail confirmado. Por isso não existe ferramenta MCP de aceite.
- **Prévia** (`GET api/TeamInvite/{token}`): anônima, policy `auth` (10/min por IP), devolve o nome do dono, o tipo, a dica do e-mail (`a***@exemplo.com`, convites por e-mail) e a situação. Token desconhecido → `404` `INVITE_INVALID`.
- Pessoa **sem conta**: a página do convite leva ao cadastro (com retorno para `/invite/{token}`); depois de confirmar o e-mail, ela volta ao link e aceita.
- **Convites pendentes** (correção da feature 016): antes, quem criava a conta pelo convite e confirmava o e-mail pelo link caía no painel e o convite ficava pendente. Agora:
  - **Mesmo navegador**: o token visitado em `/invite/:token` fica guardado em `localStorage` (`viralt:pendingInvite`, 30 dias); depois de confirmar o e-mail ou entrar, a pessoa volta direto ao convite. O token é descartado ao aceitar, numa recusa definitiva ou quando a pessoa dispensa.
  - **Qualquer aparelho**: `GET api/TeamInvite/pending` lista os convites por e-mail pendentes e não vencidos para o e-mail da conta (sem o próprio time nem times de que já é membro), e o painel mostra o aviso "{dono} convidou você para o time" com "Aceitar convite" (`POST api/TeamInvite/accept-pending/{inviteId}`) e "Agora não" (oculta na sessão do navegador).
- **Sair e remover**: o membro sai com `POST api/Team/leave/{ownerUserId}`; o dono remove com `DELETE api/Team/member/{id}`. Nos dois casos as permissões de gravação daquele membro nas marcas do dono são apagadas na mesma transação e o acesso termina na hora. Campanhas que o membro criou continuam do dono.

```mermaid
sequenceDiagram
    participant D as Dono
    participant API as API
    participant M as MailerSend
    participant C as Convidado
    D->>API: POST api/Team/invite-email (email)
    API->>API: Plano do dono inclui time? Limite 30/dia, revoga pendente anterior
    API->>M: team-invite com /invite/{token} (7 dias)
    C->>API: GET api/TeamInvite/{token} (anônimo)
    API-->>C: ownerName, kind, emailHint, status
    C->>C: Entra ou cria a conta e confirma o e-mail
    C->>API: POST api/TeamInvite/accept (JWT do painel)
    alt E-mail da conta = e-mail do convite
        API-->>C: 200 ownerUserId, ownerName (membro do time)
    else E-mail diferente
        API-->>C: 400 INVITE_EMAIL_MISMATCH
    end
```

---

## Matriz de acesso

Níveis: **R** leitura (qualquer membro), **W** gravação na marca (dono ou membro com permissão), **P** dados pessoais (exige o mesmo que W), **O** só o dono.

Respostas: sem acesso → `404`; leitor numa ação W/P → `403` `ACCESS_WRITE_REQUIRED`; membro numa ação O → `403` `ACCESS_OWNER_REQUIRED`.

| Recurso / ação | Nível |
|---|---|
| Marca: list, get, networks | R |
| Marca: update (nome, logo, site, e-mail, perfis) | W |
| Marca: insert, delete | O (insert só na própria conta) |
| Campanha: GraphQL `campaigns`, `campaignById`, `campaignBySlug`, `GET api/Campaign/get/{id}`, desempenho, `campaignAnalytics` | R |
| Campanha: insert (na marca), update, duplicate, delete, publicar/despublicar | W |
| Campanha: trocar de marca | W na marca de origem **e** na de destino, e as duas do **mesmo dono** |
| Tarefas: GraphQL `campaignEntries` (sem código secreto) | R |
| Tarefas: `GET api/CampaignEntry/list/{campaignId}` (código secreto e estatísticas) | W |
| Tarefas: insert, update, delete, reorder | W |
| Prêmios: GraphQL `prizesByCampaign`, `GET api/Prize/get/{id}` | R |
| Prêmios: insert, update, delete | W |
| Campos de cadastro: insert, update, delete | W |
| Participantes: GraphQL `clientsByCampaign`, `clientById` (sem dados pessoais), ranking | R |
| Participantes: exportar, desqualificar, excluir | P |
| Respostas (`answers`), CSV da newsletter | P |
| Envios moderados: lista, arquivo, aprovar, recusar | P |
| Galeria: lista, moderar | P |
| Ganhadores: GraphQL `winnersByCampaign` | R |
| Ganhadores: sortear, notificar, notificar todos | P |
| Imagem: upload com `brandId` | W |
| Dashboard (`dashboardAnalytics`) | Soma só o que o usuário lê |
| Time: `api/Team` (gestão), convites, permissões | O (do próprio time) |
| Time: `memberships`, `leave` | O próprio membro |
| Tokens de acesso, conta | O próprio usuário |

As verificações ficam num único ponto (`IAccessService`, usado também por `CampaignOwnership`) e valem igual no painel, na API, no GraphQL admin e no MCP.

```mermaid
flowchart TD
    A[Pedido autenticado] --> B{E-mail confirmado?}
    B -- Não --> X1["403 EMAIL_NOT_CONFIRMED"]
    B -- Sim --> C{Papel na marca}
    C -- none --> X2["404 (não encontrado)"]
    C -- reader --> D{Ação}
    D -- leitura --> OK[Permitido]
    D -- "gravação / dados pessoais" --> X3["403 ACCESS_WRITE_REQUIRED"]
    D -- "exclusiva do dono" --> X4["403 ACCESS_OWNER_REQUIRED"]
    C -- writer --> E{Ação exclusiva do dono?}
    E -- Sim --> X4
    E -- Não --> OK
    C -- owner --> OK
```

---

## Campanhas e imagens criadas por membros

- A campanha **sempre pertence ao dono da marca**: no insert, `campaigns.user_id` recebe `brands.user_id`; o update nunca muda o dono. A coluna nova `campaigns.created_by_user_id` guarda quem criou ou duplicou (só auditoria). Assim e-mails, fidelidade e números continuam do dono.
- `brandId` no insert pode ser de uma marca do time em que o usuário tem gravação.
- **Upload de imagem** (`POST api/image/campaign`): campo de formulário opcional `brandId`. Com ele, a API exige gravação na marca e grava a chave em `campaigns/{donoDaMarca}/`, para o dono continuar usando a imagem. Sem ele, vale a pasta do próprio usuário. Detalhes em [`IMAGENS.pt-BR.md`](IMAGENS.pt-BR.md).

---

## E-mail confirmado obrigatório

Desde a feature 016, **uma conta com e-mail não confirmado não usa o sistema**: qualquer ação autenticada da API (REST, GraphQL admin e, por consequência, MCP) responde `403` `EMAIL_NOT_CONFIRMED`. Antes, só criar e duplicar campanhas e criar marcas eram bloqueados.

| Liberado sem confirmação | Observação |
|---|---|
| `GET api/auth/me`, `PUT api/auth/me` | Ler o perfil e corrigir o e-mail |
| `POST api/auth/change-password` | — |
| `POST api/auth/confirm-email`, `POST api/auth/resend-confirmation` | Confirmar e reenviar |
| Rotas anônimas | Login, cadastro, recuperação de senha, página pública, `GET api/TeamInvite/{token}` |

- **Implementação**: filtro MVC global `RequireConfirmedEmailFilter` em toda ação com `[Authorize]`; as exceções levam `[AllowUnconfirmedEmail]`. No GraphQL admin, a verificação fica em `IAccessService.ReadableOwnerIds`, usado por todas as consultas.
- **Cache**: a confirmação é lida no banco com cache em memória de **30 s por usuário**, invalidado ao confirmar e ao trocar o e-mail. Confirmar libera a conta na hora, sem novo login nem novo token.
- Vale para **contas novas e existentes**. Campanhas já publicadas por contas não confirmadas continuam no ar para os participantes.
- **Frontend**: `RequireAuth` manda toda rota do painel para `/account/confirm-email` enquanto `emailConfirmed === false` (exceto `/account/edit-account`), e qualquer `403` `EMAIL_NOT_CONFIRMED` faz o mesmo. A página tem "Reenviar e-mail", "Já confirmei", "Corrigir e-mail" e "Sair".

Detalhes dos e-mails de confirmação em [`EMAILS.pt-BR.md`](EMAILS.pt-BR.md#e-mail-confirmado-obrigatório).

---

## Painel

| Rota | Conteúdo |
|---|---|
| `/team` (item "Time" no menu da conta) | Contador de membros (sem máximo nos planos pagos); sem time no plano, os convites somem: sem membros, estado vazio com "Ver planos"; com membros de um plano pago anterior, aviso (eles continuam listados e podem ser removidos); "Convidar por e-mail"; "Gerar link de convite" (validade e limite de usos; a URL aparece só uma vez, com "Copiar"); tabela de membros com "Permissões" (grade de marcas com "Pode editar") e "Remover"; tabela de convites com "Revogar"; seção "Times de que você participa" com "Sair do time" |
| `/invite/:token` (pública) | "{dono} convidou você para o time", estado do convite, "Entrar para aceitar" / "Criar conta" sem sessão, aviso de confirmação com sessão não confirmada e "Aceitar convite" com sessão confirmada; erros com texto claro |
| Aviso de convites pendentes (todo o painel) | Com sessão confirmada e convites por e-mail pendentes para o e-mail da conta: "{dono} convidou você para o time" com "Aceitar convite" e "Agora não" |
| `/account/confirm-email` | Com `?code=`, confirma o e-mail (como antes); sem código e com sessão não confirmada, é a tela de bloqueio |

- Listas de marcas e campanhas mostram o selo **"Time de {dono}"** nos itens de outros donos; a lista de campanhas ganha o filtro **"Time"** quando o usuário participa de algum time.
- Sem `canWrite`: editar, publicar, excluir, duplicar, tarefas, prêmios, sortear e moderar ficam ocultos, com o aviso "Você tem acesso de leitura nesta marca". Detalhe, prévia e desempenho continuam visíveis.
- Sem `canViewPersonalData`: participantes sem e-mail e telefone, sem exportar, sem respostas e envios.
- Construtor: o seletor de marca lista as marcas próprias e as do time com gravação, agrupadas por dono; o upload envia `brandId`.

Especificação visual em [`design/teams.md`](design/teams.md).

---

## Endpoints

Respostas com `sucesso`/`mensagem`/`erros` e `code` nos erros de regra. Todas exigem e-mail confirmado, salvo indicação.

### Dono (`api/Team`)

| Método | Rota | Corpo | Resposta |
|---|---|---|---|
| GET | `api/Team` | — | `{ members: [{ userId, name, email, joinedAt, writeBrandIds }], invites: [{ inviteId, kind, email, tokenPrefix, status, expiresAt, maxUses, useCount, createdAt }], brands: [{ brandId, name, logoImageUrl }], maxMembers, teamIncluded, count }` (`maxMembers` `null` = ilimitado; `teamIncluded` = o plano inclui time). Convites: `403` `PLAN_LIMIT_REACHED` no Gratuito |
| POST | `api/Team/invite-email` | `{ email }` | `{ invite }`; policy `email` |
| POST | `api/Team/invite-link` | `{ expiresInDays: 1–30, maxUses: 1–100 \| null }` | `{ invite, url }` (`url` só aqui) |
| DELETE | `api/Team/invite/{inviteId}` | — | `200`; `404` `INVITE_NOT_FOUND` |
| DELETE | `api/Team/member/{memberUserId}` | — | `200`; `404` `MEMBER_NOT_FOUND` |
| PUT | `api/Team/member/{memberUserId}/permissions` | `{ writeBrandIds: [long] }` | `{ member }` (substitui a lista); `404` `MEMBER_NOT_FOUND` / `BRAND_NOT_FOUND` |

### Membro

| Método | Rota | Resposta |
|---|---|---|
| GET | `api/Team/memberships` | `{ teams: [{ ownerUserId, ownerName, joinedAt, writeBrandIds, ownerPlan, suspended }] }` (`suspended: true` = dono no Gratuito, membro sem acesso) |
| POST | `api/Team/leave/{ownerUserId}` | `200`; `404` `MEMBER_NOT_FOUND` |

### Convite (`api/TeamInvite`)

| Método | Rota | Auth | Resposta |
|---|---|---|---|
| GET | `api/TeamInvite/{token}` | Anônimo (policy `auth`) | `{ ownerName, kind, emailHint, status }`; `404` `INVITE_INVALID` |
| POST | `api/TeamInvite/accept` | Sessão do painel + e-mail confirmado | `{ token }` → `{ ownerUserId, ownerName }` |
| GET | `api/TeamInvite/pending` | Autenticado + e-mail confirmado | `{ invites: [{ inviteId, ownerUserId, ownerName, expiresAt, createdAt }] }` (convites por e-mail pendentes e não vencidos para o e-mail da conta, sem o próprio time nem times de que já é membro) |
| POST | `api/TeamInvite/accept-pending/{inviteId}` | Sessão do painel + e-mail confirmado | `{ ownerUserId, ownerName }`; mesmas regras e códigos do `accept`; inexistente, por link ou de outro e-mail → `404` `INVITE_INVALID`; vencido ou revogado → `400` `INVITE_INVALID` |

### Mudanças em endpoints existentes

| Endpoint | Mudança |
|---|---|
| `api/Brand/list`, `api/Brand/get/{id}` | Incluem marcas dos times de que o usuário é membro, com `owner` e `access`; `count`/`max` seguem só as marcas próprias |
| `api/Brand/insert` | Só na própria conta |
| `api/Brand/update` | Liberado para membro com gravação; excluir continua só do dono |
| `api/Campaign/get/{id}`, GraphQL `campaigns` / `campaignById` | `owner`, `access`, `createdByUserId`; `campaigns` lista todas as marcas legíveis e aceita `where: { userId: { eq } }` para filtrar por time |
| `api/Campaign/insert` | `brandId` pode ser de marca do time com gravação; `user_id` = dono da marca |
| `POST api/image/campaign` | Campo opcional `brandId` |
| Toda rota autenticada | `403` `EMAIL_NOT_CONFIRMED` sem e-mail confirmado (exceções acima) |

---

## Códigos de erro

| `code` | HTTP | Quando |
|---|---|---|
| `EMAIL_NOT_CONFIRMED` | 403 | Conta com e-mail não confirmado em qualquer rota autenticada fora das exceções |
| `ACCESS_WRITE_REQUIRED` | 403 | Leitor tenta gravar ou ver dados pessoais |
| `ACCESS_OWNER_REQUIRED` | 403 | Membro tenta ação exclusiva do dono |
| `ALREADY_MEMBER` | 409 | Convidar ou aceitar quando a pessoa já é membro |
| `INVALID_EMAIL` | 400 | E-mail inválido no convite por e-mail |
| `CANNOT_INVITE_SELF` | 400 | Convidar o próprio e-mail |
| `PLAN_LIMIT_REACHED` | 403 | Feature 017: convidar ou aceitar quando o plano do dono não inclui time (`limit: "team"`, `requiredPlan`). Substituiu `TEAM_FULL`, removido junto com o teto de membros |
| `TEAM_INVITE_LIMIT` | 400 | Mais de 30 convites por e-mail no dia |
| `INVITE_INVALID` | 400 no aceite / 404 na prévia e no `accept-pending` | Convite inexistente, expirado, revogado ou esgotado (no `accept-pending`: 404 se inexistente, por link ou de outro e-mail; 400 se vencido ou revogado) |
| `INVITE_EMAIL_MISMATCH` | 400 | Convite por e-mail aceito por conta de outro e-mail |
| `CANNOT_JOIN_OWN_TEAM` | 400 | Dono tenta aceitar convite do próprio time |
| `INVALID_INVITE_LINK` | 400 | Parâmetros inválidos ao gerar o link (validade ou limite de usos fora da faixa) |
| `INVITE_NOT_FOUND`, `MEMBER_NOT_FOUND` | 404 | Convite ou membro inexistente ou de outro time |
| `INTERACTIVE_SESSION_REQUIRED` | 403 | Aceitar convite com token pessoal |

---

## MCP

O servidor MCP tem hoje **59 ferramentas**, com 8 de time (veja [`MCP.pt-BR.md`](MCP.pt-BR.md#time)):

| Ferramenta | Tipo | Chamada na API |
|---|---|---|
| `team_get` | Leitura | `GET api/Team` |
| `team_memberships_list` | Leitura | `GET api/Team/memberships` |
| `team_invite_email` | Escrita (envia e-mail) | `POST api/Team/invite-email` |
| `team_invite_link_create` | Escrita (URL mostrada uma vez) | `POST api/Team/invite-link` |
| `team_invite_revoke` | Destrutiva | `DELETE api/Team/invite/{inviteId}` |
| `team_member_remove` | Destrutiva | `DELETE api/Team/member/{memberUserId}` |
| `team_member_set_permissions` | Escrita (substitui a lista) | `PUT api/Team/member/{memberUserId}/permissions` |
| `team_leave` | Destrutiva | `POST api/Team/leave/{ownerUserId}` |

- O token pessoal de um membro tem **exatamente as permissões do membro**.
- Aceitar convite fica fora do MCP (exige sessão do painel; em `ToolRouteMap.Excluded`): `accept`, `pending` e `accept-pending`. A prévia é anônima.
- As listas de marcas e campanhas incluem as do time, com `owner` e `access`; `image_upload_campaign` aceita `brandId`.
- Conta não confirmada recebe `EMAIL_NOT_CONFIRMED` em **todas** as ferramentas.

---

## Dados

Migration EF **`20261211141419_Teams`**:

| Tabela | Colunas principais | Índices e regras |
|---|---|---|
| `team_members` (nova) | `team_member_id`, `owner_user_id`, `member_user_id`, `created_at`, `invite_id` | Único `(owner_user_id, member_user_id)`; `owner <> member`; sem teto de membros desde a feature 017 (o plano do dono decide se há time) |
| `brand_write_permissions` (nova) | `brand_write_permission_id`, `brand_id`, `member_user_id`, `granted_at` | Único `(brand_id, member_user_id)`; só vale com o vínculo em `team_members`; apagada com a marca ou o membro |
| `team_invites` (nova) | `team_invite_id`, `owner_user_id`, `kind` (1 e-mail, 2 link), `email`, `token_hash`, `token_prefix`, `status` (1 pendente, 2 aceito, 3 revogado), `max_uses`, `use_count`, `expires_at`, `created_at`, `accepted_at`, `revoked_at` | Único `token_hash`; único parcial `(owner_user_id, email) WHERE kind = 1 AND status = 1` |
| `campaigns` (alterada) | `created_by_user_id` (nova, nula) | `user_id` sempre o dono da marca |

---

## Configuração

| Chave da API | Variável do `.env` | Padrão | Uso |
|---|---|---|---|
| `Teams__EmailInviteDays` | `TEAMS_EMAIL_INVITE_DAYS` | `7` | Validade do convite por e-mail |
| `Teams__MaxEmailInvitesPerDay` | `TEAMS_MAX_EMAIL_INVITES_PER_DAY` | `30` | Convites por e-mail por dono por dia |
| `Teams__LinkInviteMaxDays` | `TEAMS_LINK_INVITE_MAX_DAYS` | `30` | Validade máxima do link de convite |

Nenhuma é secret. No cluster, ficam no configmap da API (`deploy/k8s/viralt/api-configmap.yaml`). O link do convite usa `Frontend__BaseUrl`.

---

## Referência para desenvolvimento

| Camada | Arquivo |
|---|---|
| Acesso central e cache da confirmação | `backend/Viralt.Domain/Services/AccessService.cs`, `CampaignOwnership.cs` |
| Time no plano (feature 017) | `backend/Viralt.Domain/Services/PlanLimitService.cs` (`EnsureTeamAllowed`, `EnsureCanJoinTeam`), `AccessService.cs` (`OwnerHasTeam`) |
| Time e convites | `backend/Viralt.Domain/Services/TeamService.cs`, `TeamInviteService.cs` |
| Bloqueio por e-mail | `backend/Viralt.API/Auth/RequireConfirmedEmailFilter.cs`, `AllowUnconfirmedEmailAttribute.cs` |
| Endpoints | `backend/Viralt.API/Controllers/TeamController.cs`, `TeamInviteController.cs` |
| Migration | `backend/Viralt.Infra/Migrations/20261211141419_Teams.cs` |
| E-mail | `backend/Viralt.Infra/EmailTemplates/pt/team-invite.html` / `.txt` |
| MCP | `backend/Viralt.Mcp/Tools/TeamTools.cs`, `Tools/ToolRouteMap.cs` |
| Design | `docs/design/teams.md` |
| Especificação | `specs/016-teams/` |
