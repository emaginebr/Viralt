# Research: 016-teams

Levantamento do código (2026-12-11). Caminhos relativos a `backend/` salvo indicação.

## Estado atual

- Posse = `campaigns.user_id == userId` / `brands.user_id == userId`; sem papéis. Falha de posse
  responde **404** (nunca 403). Helper central `Viralt.Domain/Services/CampaignOwnership.cs`
  (`GetOwnedCampaign`, `IsOwnedBy`) usado por Campaign/Entry/Prize/Field/Client/Submission/Winner/
  Answer; marcas usam `BrandRepository.GetByIdAndUser/ListByUser/CountByUser` e
  `CampaignService.GetOwnedBrand`; `CampaignPerformanceService.Get` e GraphQL `AdminQuery` têm
  predicados próprios (`c.UserId == userId`).
- `CampaignService.Update` força `model.UserId = userId` (:105) — com membros isso transferiria a
  campanha; precisa preservar o dono.
- Imagens: upload grava em `campaigns/{userId}/`; `CampaignImageRules.ValidateIncoming(value,
  current, userId)` exige o prefixo do usuário em Campaign/Prize/Brand.
- Dados pessoais de participantes: GraphQL admin já os esconde (`ClientPublicType` ignora e-mail,
  telefone, IP, UA, nascimento, token). Expostos só por REST: `api/Client/export` (CSV/JSON),
  `newsletter`, `answers`, `submissions` (nome+e-mail+respostas), `submission-file`, galeria
  (`SubmissionController listbycampaign`), falhas de `notifyall` (e-mail).
- E-mail confirmado: `AccountRules.EnsureEmailConfirmed` (DB a cada chamada) só em insert/duplicate
  de campanha e insert de marca. Sem filtro global. Autorização: esquema "Smart" (JWT ou PAT),
  política `InteractiveSession`, `ViraltAuthorizationResultHandler` molda 403.
- Frontend: `AuthContext.emailConfirmed`, `RequireAuth` só checa login, `EmailRequiredNotice`,
  `EmailConfirmationBanner`, `PANEL_NAV` em `Components/Header.tsx`.
- E-mails do organizador só em `pt` (`Viralt.Infra/EmailTemplates/pt/`).

## R1 — Modelo de time

- **Decision**: time implícito = o próprio usuário (sem tabela `teams`). Tabelas novas:
  `team_members (owner_user_id, member_user_id)`, `brand_write_permissions (brand_id,
  member_user_id)`, `team_invites`. Leitura é implícita para todo membro em todas as marcas do dono;
  gravação = linha em `brand_write_permissions` **e** vínculo ativo em `team_members`.
- **Rationale**: cada usuário tem exatamente um time (o seu); uma tabela `teams` 1:1 com `users`
  não acrescenta nada. Remover o membro remove as permissões (cascata lógica no serviço).
- **Alternatives**: tabela `teams` com nome próprio (sem requisito de nome; rejeitado); papel por
  marca com leitura/escrita/nenhum (spec diz leitura implícita; rejeitado).

## R2 — Verificação central de acesso

- **Decision**: novo `IAccessService` (Domain) com:
  - `GetBrandAccess(brandId, userId)` → `Owner | Writer | Reader | None`;
  - `GetCampaignForRead/ForWrite/ForPersonalData(campaignId, userId)` → campanha ou
    `NotFoundException` (None) / `ForbiddenException(ACCESS_WRITE_REQUIRED)` (Reader tentando
    gravar ou ver dados pessoais) / `ForbiddenException(ACCESS_OWNER_REQUIRED)`;
  - `ReadableOwnerIds(userId)` = {userId} ∪ donos dos times de que é membro (para listas e GraphQL).
  `CampaignOwnership` passa a delegar a ele (assinaturas novas com nível); todas as chamadas atuais
  são reclassificadas (tabela em `contracts/access-matrix.md`). Sem acesso algum continua **404**;
  com leitura mas sem gravação → **403** com `code`.
- **Rationale**: um ponto só garante SC-002 (100% das escritas recusadas sem permissão) e vale para
  API e MCP (o MCP só chama a API). 403 para membros é honesto (eles veem o recurso).
- **Alternatives**: checar em cada serviço à mão (espalhado; rejeitado); políticas ASP.NET por
  recurso (não cobre GraphQL/domínio; rejeitado).

## R3 — Propriedade de campanhas criadas por membros

- **Decision**: `campaigns.user_id` = **dono da marca** sempre (insert usa o dono da marca; update
  preserva o existente). Nova coluna `campaigns.created_by_user_id` (nullable, auditoria; preenchida
  em insert/duplicate). Limite de marcas e contagens continuam por dono.
- **Rationale**: FR-012/FR-014; e-mails, loyalty (`CountOtherCampaignsByEmail(campaign.UserId)`) e
  métricas continuam corretos.

## R4 — Imagens enviadas por membros

- **Decision**: `POST api/image/campaign` aceita `brandId` (opcional; obrigatório quando o usuário
  grava em marca de outro dono): verifica gravação e grava em `campaigns/{donoDaMarca}/`.
  `ValidateIncoming` recebe o **dono** da marca/campanha. Sem `brandId` → pasta do próprio usuário
  (comportamento atual).
- **Rationale**: as chaves ficam na pasta do dono, que continua podendo reutilizá-las; nenhuma
  regra de chave muda.
- **Alternatives**: aceitar os dois prefixos (chaves de terceiros dentro da marca do dono; rejeitado).

## R5 — Dados pessoais (P1 = B)

- **Decision**: exigem gravação (`ForPersonalData`): `export`, `newsletter`, `answers`,
  `submissions` (lista), `submission-file`, aprovar/recusar envio, galeria (lista e moderação),
  desqualificar/excluir participante, sorteio e avisos aos ganhadores, `GET api/CampaignEntry/list`
  (tem o código secreto do tipo 8). Leitura: GraphQL admin (`campaigns`, `campaignById` sem código
  secreto, `clientsByCampaign` já sem dados pessoais, `prizesByCampaign`, `winnersByCampaign`,
  `campaignAnalytics`), `GET api/Campaign/get/{id}`, `GET api/Prize/get/{id}`, desempenho.
- **Rationale**: a lista de participantes do GraphQL já não tem e-mail/telefone — atende "lista sem
  dados pessoais".

## R6 — E-mail confirmado obrigatório (FR-015)

- **Decision**: filtro MVC global `RequireConfirmedEmailFilter` (`AddControllers(o =>
  o.Filters.Add(...))`) para toda ação `[Authorize]`, com `[AllowUnconfirmedEmail]` em: `auth/me`
  (GET/PUT), `resend-confirmation`, `confirm-email`, `change-password`, aceitar convite (preview é
  anônimo). GraphQL admin: o `IAccessService.ReadableOwnerIds` (usado por todas as consultas admin)
  lança `EMAIL_NOT_CONFIRMED`. Verificação no banco com cache em memória de 30 s por usuário,
  invalidado na confirmação. Resposta 403 `{"code":"EMAIL_NOT_CONFIRMED", ...}` (mesmo código de
  hoje). `AccountRules.EnsureEmailConfirmed` fica como defesa nos serviços que já o usam.
- **Rationale**: cobre REST + MCP (o MCP chama a API) + GraphQL com um ponto em cada pipeline.
- **Frontend**: `RequireAuth` manda para `/account/confirm-email` (nova página com reenviar,
  corrigir e-mail, sair) quando `emailConfirmed === false`; liberadas `/account/edit-account` e a
  própria página; `/invite/:token` é pública.

## R7 — Convites

- **Decision**: tabela `team_invites` com `kind` (1 e-mail, 2 link), token `vrt_inv_` + 32 bytes
  aleatórios guardado como SHA-256 + prefixo (padrão dos tokens de acesso), `expires_at`, `max_uses`
  (link; null = ilimitado), `use_count`, `status` (1 pendente, 2 aceito, 3 revogado; expirado é
  calculado), `email` (kind 1, normalizado minúsculo; um pendente por e-mail e dono), `created_at`,
  `accepted_at`, `revoked_at`. Link do convite: `{Frontend:BaseUrl}/invite/{token}`. O link do
  convite por link é mostrado só na criação (como os tokens de acesso); para recuperar, revoga-se e
  gera-se outro.
  Aceite: `POST api/TeamInvite/accept` (JWT interativo + e-mail confirmado); e-mail do convite deve
  bater com o do usuário; já membro → `ALREADY_MEMBER`; limite de 20 membros → `TEAM_FULL`.
  Preview anônimo `GET api/TeamInvite/{token}` → nome do dono, tipo, válido/expirado.
  E-mail `team-invite` (pt). Limites: `[EmailRateLimit]` + 30 convites por e-mail por dia por dono
  (`TEAM_INVITE_LIMIT`).
- **Rationale**: reusa padrões de hash de token, e-mail e rate limit já existentes.

## R8 — MCP

- **Decision**: ferramentas novas para os endpoints do dono: `team_get`, `team_memberships_list`,
  `team_invite_email`, `team_invite_link_create`, `team_invite_revoke` (destrutiva),
  `team_member_remove` (destrutiva), `team_member_set_permissions`, `team_leave` (destrutiva) → 48 + 8
  = **56**. `TeamInvite/accept` exige sessão interativa (fora do MCP, em `Excluded` do
  `RouteCoverageTests`); o preview é anônimo. As ferramentas existentes passam a refletir o acesso
  (listas trazem marcas/campanhas do time com `access`).

## R9 — Exposição do acesso à UI

- **Decision**: marcas e campanhas (REST e GraphQL admin) ganham `access { role: "owner"|"writer"|
  "reader", canWrite, canViewPersonalData }` e `owner { userId name }`. A UI esconde ações sem
  permissão e mostra o selo "Time de {dono}" nas listas; a lista de campanhas ganha filtro "Time"
  quando o usuário participa de algum time.

## R10 — Fora do escopo

Transferência de propriedade de marca, papéis intermediários (admin), notificações de mudança de
permissão, exclusão de conta, auditoria completa (além de `created_by_user_id`).
