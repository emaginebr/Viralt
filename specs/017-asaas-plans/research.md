# Research: 017-asaas-plans

Fonte do desenho de pagamento: skill `pagamento-asaas` (`.claude/skills/pagamento-asaas/SKILL.md` +
`references/*.md`) e skill `dotnet-asaas` (adaptador HTTP). Este documento registra só as decisões
específicas do Viralt; o resto segue a skill sem mudança.

## Estado atual (inventário)

- Nada de pagamento/plano existe no código. Limites atuais: `Brands:MaxPerUser` (10,
  `BrandService.Insert` `BrandService.cs:110`, `BRAND_LIMIT_REACHED`) e `Teams:MaxMembers` (20,
  `TeamInviteService.EnsureTeamNotFull` `:301`, `TEAM_FULL`); campanhas sem limite.
- Campanha: `CampaignService` privado `Insert` (`:60–91`) já resolve a marca com escrita e grava
  `UserId = brand.UserId` (dono); `Duplicate` reaproveita o `Insert` privado.
- Acesso de membros: `AccessService.RoleFor` (`:100–109`) e `ReadableOwnerIds` (`:155–166`, consumido
  por `BrandService.List`, `AdminQuery` e `CampaignAccessExtension`).
- MCP: `AccessTokenService.CreateAsync` (`:55`) e `ValidateAsync` (`:91–106`, chamado a cada requisição
  pelo `PersonalAccessTokenHandler`).
- Tarefas: `CampaignEntryService.Validate` (`:110–134`), `EntryActionTypes.InstagramTypes`; conclusão
  em `EntryCompletionService` (`:301`).
- Selo: `MadeWithBrand` já existe e aparece sempre em `PublicCampaignPage` (`:545`) e `WidgetPage`
  (`:270`); GraphQL público `campaign(slug)` com extensões tipo `CampaignBrandExtension` (DataLoader).
- E-mails de participante: `EmailNotificationService.BuildParticipantMail` (`:237–253`); layout aceita
  `{{#campo}}`.
- Background: modelo `AccessTokenExpiryNoticeService` (hosted service na API, `PeriodicTimer`, escopo
  por execução, UPDATE condicional). O projeto `Viralt.BackgroundService` não é publicado.
- Página principal: `Pages/HomePage` (Hero, HowItWorks `#como`, Features `#recursos`, FinalCta,
  Footer); sem seção de preços (só no mockup `docs/design/mockups/home.html`).

## Decisões

### R1 — Recurso cobrado = a conta (usuário dono)
- **Decision**: a assinatura é da conta (`users`); limites contam o que é do dono (`campaigns.user_id`,
  `brands.user_id`, `team_members.owner_user_id`). Membros nunca pagam; veem o plano do dono.
- **Rationale**: a feature 016 já faz toda campanha/marca pertencer ao dono da marca.
- **Alternatives**: assinatura por marca (rejeitada: limites são por conta na spec).

### R2 — Catálogo de planos no código
- **Decision**: `PlanCatalog` estático (DTO) com `free`, `basic`, `business`, `enterprise`: nome, preço
  (`decimal`), `MaxCampaigns`, `MaxBrands` (null = ilimitado), `Team` (bool), `AllSocialActions`,
  `Mcp`, `ViraltBadge`, `Highlight` (business). `GET api/Billing/plans` expõe o catálogo; nenhum preço
  vem do cliente.
- **Rationale**: FR-003 (um só lugar); preços mudam com deploy, sem tela de admin.
- **Alternatives**: tabela no banco (sem necessidade de edição em runtime nesta entrega).

### R3 — Plano efetivo
- **Decision**: colunas em `users`: `plan_key` (default `free`), `plan_renews_at` (fim da cobertura
  paga). `IPlanService.GetEffectivePlan(userId)` = `plan_key` se for `free` ou se `plan_renews_at +
  Payments:GraceDays (7)` > agora; senão `free`. Cache em memória 30 s por usuário, invalidado ao
  aplicar pagamento/troca de plano (mesmo padrão do `EmailConfirmedCache`).
- **Rationale**: a conta volta ao Gratuito sozinha na inadimplência, sem job obrigatório; a conciliação
  só ajusta `plan_key` (downgrade agendado / cancelamento).
- **Migration**: contas existentes recebem `plan_key = 'free'` (clarificação P3). Ativação manual de
  um plano numa conta (ex.: a do dono do projeto) é um UPDATE no banco, só com confirmação explícita.

### R4 — Aplicação dos limites (`PlanLimits`)
- **Decision**: serviço de domínio `IPlanLimitService` com `EnsureCanCreateCampaign(ownerId)`,
  `EnsureCanCreateBrand(ownerId)`, `EnsureTeamAllowed(ownerId)`, `EnsureMcpAllowed(userId)`,
  `EnsureEntryTypeAllowed(ownerId, type)` e `HasViraltBadge(ownerId)`. Erro único 403
  `PLAN_LIMIT_REACHED` com `{ limit: campaigns|brands|team|mcp|social, current, max, requiredPlan }`.
  Pontos:
  - campanha: `CampaignService.Insert` privado, depois de `GetWritableBrand`, contando por
    `brand.UserId` (cobre `Duplicate` e criação por membro);
  - marca: `BrandService.Insert` (substitui `Brands:MaxPerUser`/`BRAND_LIMIT_REACHED`; o `List` passa
    a devolver `max` do plano, `null` = ilimitado);
  - time: `InviteByEmailAsync`, `CreateLink`, `JoinAsync` (convite/aceite exigem plano com time do
    dono); `Teams:MaxMembers` deixa de existir (time ilimitado nos pagos); `TEAM_FULL` sai;
  - acesso de membros: `AccessService.RoleFor` → `None` para não-dono quando o dono não tem time no
    plano efetivo; `ReadableOwnerIds` filtra esses donos (vínculo e permissões ficam guardados);
  - MCP: `AccessTokenService.CreateAsync` e `ValidateAsync`; no `ValidateAsync` o token de conta sem
    MCP falha com motivo `PLAN_MCP_REQUIRED`, e o handler responde 403 `PLAN_LIMIT_REACHED`
    (`limit: mcp`) em vez do 401 genérico (o MCP repassa o código);
  - tarefas: `CampaignEntryService.Insert/Update` (dono = `campaign.UserId`): no Gratuito só tipos que
    não são Instagram de nível acima de "visitar" — bloqueados {2, 53, 54, 55, 56, 57}; `LinkTypes`
    (visitar) e 52 permitidos. Update de tarefa já existente com tipo bloqueado: permitido manter o
    tipo (só não pode mudar **para** bloqueado). Conclusão pelo participante não muda.
- **Rationale**: pontos únicos já existentes; nenhum dado é apagado (spec, edge cases).

### R5 — Selo "Feito com Viralt"
- **Decision**: GraphQL público ganha `showViraltBadge: Boolean!` por extensão com DataLoader (plano do
  dono); `PublicCampaignPage` e `WidgetPage` mostram `MadeWithBrand` só quando `true`; a prévia do
  construtor reflete o plano do dono. E-mails a participantes: `BuildParticipantMail` passa
  `showViraltBadge`; os `_layout` (pt/en/es html+txt) envolvem a linha "Viralt…" em
  `{{#showViraltBadge}}` — e-mails ao organizador sempre passam `true`.

### R6 — Pagamento (skill `pagamento-asaas`)
- **Decision**: seguir a skill: assinatura mensal (`billing_cycle` só `monthly` nesta entrega), PIX /
  boleto / cartão de crédito sem redirecionamento, cartão salvo (token cifrado AES-GCM, um por conta),
  cliente no provedor por usuário com `notificationDisabled`, aplicação só após `GET payments/{id}`
  (situação e valor), webhook `POST api/webhooks/payments` com token em tempo constante e
  `payment_events` idempotente, conciliação `PaymentReconciliationService` (hosted service na API,
  modelo `AccessTokenExpiryNoticeService`), upgrade com crédito proporcional, downgrade/cancelamento
  no fim do período, colunas `gateway_*`, provedor invisível (rotas, campos, mensagens neutras).
- Rotas sob `api/Billing/*` (owner-only, `InteractiveSession` nas que pagam/mudam/mostram dados de
  cobrança) — contrato em `contracts/api-billing.md`.
- E-mails do Viralt (templates pt): `payment-confirmed`, `payment-pending` (PIX/boleto da renovação),
  `payment-overdue` (aviso + 2º aviso), `plan-downgraded` (voltou ao Gratuito), `subscription-canceled`.
- **Settings**: `Asaas:*` (skill `dotnet-asaas`: `Environment` Sandbox/Production, `ApiKey`,
  `WebhookToken`), `Security:SecretEncryptionKey`, `Payments:*` (`PixExpirationHours` 24,
  `BoletoDueDays` 3, `PlanPeriodDays` 30, `GraceDays` 7, `OverdueSecondNoticeDays` 3,
  `MinimumChargeBrl` 5.00). Sem chave → `payments.enabled = false`: tabela mostra os planos com
  "Pagamento indisponível no momento" e não cobra.
- **Secrets** (nomes padronizados da skill): `VIRALT_PAYMENT_API_KEY`, `VIRALT_PAYMENT_WEBHOOK_TOKEN`,
  `VIRALT_SECRET_ENCRYPTION_KEY` (produção, GitHub/k8s secret; localmente os mesmos nomes no `.env`, com valores do sandbox).
  O cluster tem só produção; o sandbox roda localmente. A pipeline
  recusa chave de sandbox em produção. Criar os secrets e cadastrar o webhook em produção exige
  confirmação do responsável.

### R7 — Dados de cobrança
- **Decision**: `users.cpf_cnpj` (só dígitos, DV validado, mascarado) e `users.gateway_customer_id`;
  nome = `users.name`. Pedidos com `[SensitivePayload]`.

### R8 — MCP
- **Decision**: ferramentas só de leitura: `billing_plans_list`, `billing_subscription_get` (plano,
  uso e limites), `billing_orders_list`. Pagar, trocar plano, cancelar, cartão e dados de cobrança
  ficam fora do MCP (`ToolRouteMap.Excluded`, motivo: pagamento só no painel). Total 59 ferramentas.
  As ferramentas MCP dependem de plano com MCP (Business/Enterprise).

### R9 — Frontend
- **Decision**: seção `#planos` na `HomePage` (`PricingSection`, dados de `GET api/Billing/plans`,
  fallback estático do catálogo se a API falhar), link "Planos" no cabeçalho público; página
  `/account/plan` ("Plano e pagamentos": plano atual, uso × limites, próxima cobrança, cartão salvo,
  histórico, trocar/cancelar) e checkout `/account/plan/checkout?plan=` (wizard da skill:
  `CreditCardForm`, `SavedCardOption`, `PixPanel`, `BoletoPanel`, polling). Avisos de limite: o
  `PLAN_LIMIT_REACHED` vira mensagem com link "Ver planos" (campanhas, marcas, time, tokens, tarefas);
  `TeamPage` e `AccessTokensPage` mostram o bloqueio do plano; catálogo de tarefas marca as ações
  Instagram bloqueadas no Gratuito com selo do plano. Escolher um plano sem login → cadastro/login com
  `returnUrl` para o checkout. Layout: ux-designer (`docs/design/pricing.md`), sem aprovação, depois
  react-developer.

### R10 — Fora do escopo
Plano anual, cupons, teste grátis, nota fiscal, reembolso automático, tela de admin de planos,
cobrança por membro.
