# Tasks: Planos pagos com assinatura e tabela de preços

**Input**: `specs/017-asaas-plans/` (plan, spec, research, data-model, contracts/, quickstart)
**Tests**: incluídos (constituição: testes de backend obrigatórios; skill `pagamento-asaas` exige
`references/testes.md`, incluindo o teste de vazamento).
**Agentes**: ux-designer (layout, sem aprovação) → dotnet-developer → react-developer → qa-developer →
analyst → devops-engineer. Skills: `pagamento-asaas` (desenho), `dotnet-asaas` (adaptador),
`dotnet-architecture`, `dotnet-fluent-validation`, `dotnet-graphql`, `dotnet-mailersend`,
`react-architecture`.

## Phase 1: Setup

- [X] T001 (ux-designer) Layout da tabela de preços, página "Plano e pagamentos", checkout (cartão, cartão salvo, PIX, boleto, polling) e avisos de limite em `docs/design/pricing.md` (+ mockup HTML em `docs/design/mockups/pricing.html`), conforme `contracts/ui.md`; sem etapa de aprovação
- [X] T002 [P] (dotnet-developer) Settings `AsaasSettings` (skill `dotnet-asaas`: `Environment`, `ApiKey`, `WebhookToken`, recusa sandbox em produção), `PaymentSettings` (`PixExpirationHours` 24, `BoletoDueDays` 3, `PlanPeriodDays` 30, `GraceDays` 7, `OverdueSecondNoticeDays` 3, `MinimumChargeBrl` 5.00) e `SecuritySettings.SecretEncryptionKey` em `backend/Viralt.DTO/Settings/`, registrados em `backend/Viralt.Application/Startup.cs` e com valores vazios nos `appsettings*.json` da API

## Phase 2: Foundational

- [X] T003 (dotnet-developer) `PlanCatalog` (free, basic, business, enterprise: nome, preço, `MaxCampaigns`, `MaxBrands` null = ilimitado, `Team`, `AllSocialActions`, `Mcp`, `ViraltBadge`, `Highlight`) e `BillingCodes` (`PLAN_LIMIT_REACHED`, `payment_refused`, `payment_required`, `saved_card_unavailable`, `payments_unavailable`) em `backend/Viralt.DTO/Billing/`; DTOs `PlanInfo`, `PlanLimitsInfo`, `SubscriptionInfo`, `PlanPreviewInfo`, `OrderInfo`, `PaymentInfo`, `PaymentCheckoutInfo`, `BillingProfileInfo`, `SavedCardInfo` conforme `contracts/api-billing.md`
- [X] T004 (dotnet-developer) Modelos `Subscription`, `Order`, `PaymentEvent`, `UserSavedCard` e colunas novas em `User` (`PlanKey` default `free`, `PlanRenewsAt`, `CpfCnpj`, `GatewayCustomerId`) em `backend/Viralt.Domain/Models/`; mapeamento em `backend/Viralt.Infra/Context/ViraltContext.cs` (índices únicos parciais da skill); migration `Plans` (contas existentes ficam `free`)
- [X] T005 (dotnet-developer) Repositórios genéricos `ISubscriptionRepository`, `IOrderRepository`, `IPaymentEventRepository`, `ISavedCardRepository` em `backend/Viralt.Infra.Interfaces/Repository/` + implementações em `backend/Viralt.Infra/Repository/` (aplicação atômica `TryMarkApplied` por UPDATE condicional) + DI
- [X] T006 (dotnet-developer) `IPlanService` (plano efetivo com tolerância e cache 30 s, invalidação) e `IPlanLimitService` (`EnsureCanCreateCampaign`, `EnsureCanCreateBrand`, `EnsureTeamAllowed`, `EnsureMcpAllowed`, `EnsureEntryTypeAllowed`, `HasViraltBadge`, `GetUsage`; erro 403 `PLAN_LIMIT_REACHED` com `limit/current/max/requiredPlan`) em `backend/Viralt.Domain/Services/`
- [X] T007 [P] (qa-developer) Testes de `PlanService`/`PlanLimitService` (catálogo, tolerância, cache, cada limite e `requiredPlan`) em `backend/Viralt.Tests/Domain/Services/`

## Phase 3: User Story 3 - Limites do plano (P1)

**Goal**: cada plano libera exatamente o que a tabela promete; nada é apagado.
**Independent Test**: `quickstart.md` §2 e §5.

- [X] T008 [US3] (dotnet-developer) Campanha: `EnsureCanCreateCampaign(brand.UserId)` no `Insert` privado de `backend/Viralt.Domain/Services/CampaignService.cs` (cobre `Duplicate` e criação por membro); contagem de campanhas do dono no repositório
- [X] T009 [US3] (dotnet-developer) Marca: `BrandService.Insert` usa `EnsureCanCreateBrand` e `List` devolve `max` do plano; remover `BrandSettings`/`Brands:MaxPerUser` e `BRAND_LIMIT_REACHED` (código, appsettings, `docker-compose.yml`, `.env.example`, `deploy/k8s/viralt/api-configmap.yaml`, frontend `brandErrors.ts`)
- [X] T010 [US3] (dotnet-developer) Time: `EnsureTeamAllowed(owner)` em `TeamInviteService` (`InviteByEmailAsync`, `CreateLink`, `JoinAsync`); remover `Teams:MaxMembers`/`TEAM_FULL`; `AccessService.RoleFor` → `None` para não-dono quando o plano efetivo do dono não tem time e `ReadableOwnerIds` filtra esses donos; `GET api/Team` (`maxMembers` null, `teamIncluded`) e `memberships` (`ownerPlan`, `suspended`)
- [X] T011 [US3] (dotnet-developer) MCP: `AccessTokenService.CreateAsync` e `ValidateAsync` exigem plano com MCP; `PersonalAccessTokenHandler` / `UseRejectInvalidPersonalAccessToken` respondem 403 `PLAN_LIMIT_REACHED` (`limit: mcp`); `backend/Viralt.Mcp/Api/ViraltApiClient.cs` repassa o código e a mensagem
- [X] T012 [US3] (dotnet-developer) Tarefas: `CampaignEntryService.Insert/Update` chamam `EnsureEntryTypeAllowed(campaign.UserId, type)` (Gratuito bloqueia 2, 53–57; update que mantém o tipo existente é permitido); `entry_types_catalog` (MCP) informa `requiresPaidPlan`
- [X] T013 [US3] (dotnet-developer) Selo: extensão GraphQL `showViraltBadge` (público `campaign(slug)` + admin) com DataLoader em `backend/Viralt.GraphQL/Types/`; `EmailNotificationService.BuildParticipantMail` passa `showViraltBadge`, e-mails ao organizador passam `true`; `_layout.html`/`.txt` pt/en/es envolvem a linha "Viralt" em `{{#showViraltBadge}}`; textos MCP (`Program.cs`, `BrandTools.cs`) citam limites do plano
- [X] T014 [P] [US3] (react-developer) `Components/PlanLimitNotice.tsx` + tratamento de 403 `PLAN_LIMIT_REACHED` nos serviços do painel (mensagem + "Ver planos"); contadores e aviso de limite em marcas e campanhas; `/team` no Gratuito (estado vazio) e times suspensos em memberships; `/account/access-tokens` sem MCP; passo de tarefas do construtor com selo "Plano pago" e ações 2/53–57 desabilitadas no Gratuito; `MadeWithBrand` em `PublicCampaignPage` e `WidgetPage` só com `showViraltBadge`; testes
- [X] T015 [P] [US3] (qa-developer) Testes de cada limite nos serviços/controllers (campanha incl. duplicar e membro criando, marca, convite/aceite, suspensão de membros e volta, token MCP na criação e por requisição, tipos de tarefa incl. update mantendo tipo, selo em GraphQL e e-mail) + MCP

## Phase 4: User Story 1 - Tabela de preços (P1)

**Goal**: visitante compara os 4 planos e escolhe um.
**Independent Test**: `quickstart.md` §1.

- [X] T016 [US1] (dotnet-developer) `GET api/Billing/plans` (anônimo, catálogo + `payments { enabled, methods, minimumChargeBrl }`) em `backend/Viralt.API/Controllers/BillingController.cs`; ferramenta MCP `billing_plans_list`
- [X] T017 [US1] (react-developer) `types/billing.ts`, `Services/billingService.ts`, `Contexts/BillingContext.tsx` (provider após `TeamProvider`), `hooks/useBilling.ts`; `Pages/HomePage/PricingSection.tsx` (`#planos`, entre Features e FinalCta; fallback estático) e link "Planos" no cabeçalho público; botões conforme login/plano atual com `returnUrl` para o checkout; i18n pt/en/es; testes

## Phase 5: User Story 2 - Assinar um plano pago (P1)

**Goal**: assinar Basic/Business/Enterprise por cartão, PIX ou boleto e ter o plano liberado.
**Independent Test**: `quickstart.md` §3.

- [X] T018 [US2] (dotnet-developer) Adaptador `IAsaasAppService`/`AsaasAppService` (skill `dotnet-asaas`: clientes, cobranças PIX/boleto/cartão com tokenização, QR Code, linha digitável, PDF, assinatura, `GET payments/{id}`, tratamento de 400/401/403/404/429/5xx) em `backend/Viralt.Infra.Interfaces/AppServices/` e `backend/Viralt.Infra/AppServices/`, cliente nomeado no `Startup`
- [X] T019 [US2] (dotnet-developer) `SecretProtector` (AES-GCM, chave `Security:SecretEncryptionKey`) e regras de dados do pagador (CPF/CNPJ com DV, máscara) em `backend/Viralt.Domain/Services/`; atributo `[SensitivePayload]` em `backend/Viralt.API/Auth/` (ou Filters) conforme a skill
- [X] T020 [US2] (dotnet-developer) `BillingService`: cliente do pagador (um por usuário, `notificationDisabled`), `POST subscription` (nova assinatura e upgrade com crédito proporcional, trava de clique duplo), cartão salvo (salvar/usar/substituir), `GET/PUT profile`, `GET/DELETE saved-card`, `GET orders/{id}/payment`, `boleto.pdf` (proxy), `POST orders/{id}/cancel`; `PaymentApplyService` aplica só após `GET payments/{id}` (situação e valor; divergência → `review`) e atualiza `plan_key/plan_renews_at` + invalida cache; mensagens fixas da skill
- [X] T021 [US2] (dotnet-developer) `PaymentWebhookController` `POST api/webhooks/payments` (anônimo, token em tempo constante, `payment_events` idempotente, sempre 200 após registrar) + `PaymentWebhookService`; endpoints de cobrança no `BillingController` com `InteractiveSession` onde o contrato pede; MCP `billing_subscription_get` + `Excluded` para as demais rotas de cobrança
- [X] T022 [US2] (dotnet-developer) E-mails pt `payment-confirmed`, `payment-pending`, `payment-overdue`, `plan-downgraded`, `subscription-canceled` em `backend/Viralt.Infra/EmailTemplates/pt/` + `EmailTemplateIds`, `IEmailNotificationService`, samples e README
- [X] T023 [US2] (react-developer) `Pages/CheckoutPage/` (`/account/plan/checkout?plan=`: resumo/prévia, dados do pagador, `CreditCardForm` com "Salvar este cartão", `SavedCardOption`, `PixPanel` com QR + copia e cola + validade, `BoletoPanel` com linha + PDF, polling até confirmar, erros por código), sem nenhum dado de cartão em storage/log; testes
- [X] T024 [P] [US2] (qa-developer) Testes da skill (`references/testes.md`): adaptador (respostas e erros do provedor mockados), aplicação só após conferência, valor divergente, clique duplo, webhook (token errado 401, idempotência, eventos), cartão salvo, upgrade proporcional, mensagens fixas, e o **teste de vazamento** (nenhum dado de cartão/id/nome do provedor em respostas, logs, banco e e-mails)

## Phase 6: User Story 4 - Gerenciar assinatura e histórico (P2)

**Goal**: ver plano, uso, próxima cobrança e histórico; trocar, cancelar e voltar ao Gratuito.
**Independent Test**: `quickstart.md` §4 e §5.

- [X] T025 [US4] (dotnet-developer) `GET api/Billing/subscription` (plano efetivo, uso × limites), `GET plan/preview`, `PUT plan` (downgrade/gratuito agendado; upgrade → 402 `payment_required`), `DELETE subscription` (fim do período), `PUT subscription/card`, `GET orders` paginado; MCP `billing_orders_list`
- [X] T026 [US4] (dotnet-developer) `PaymentReconciliationService` (hosted service na API, modelo `AccessTokenExpiryNoticeService`): conferir pendentes/vencidos no provedor, aplicar troca agendada e cancelamento no fim do período, avisos de atraso (1º e 2º), volta ao Gratuito após a tolerância com e-mail `plan-downgraded`; seguro com várias réplicas (UPDATE condicional)
- [X] T027 [US4] (react-developer) `Pages/AccountPlanPage/` (`/account/plan`: plano atual, barras de uso, próxima cobrança, cartão salvo trocar/remover, trocar de plano com prévia, cancelar com confirmação, histórico com "Ver pagamento"), item "Plano" no menu do painel; testes
- [X] T028 [P] [US4] (qa-developer) Testes de subscription/preview/plan/cancel/orders e da conciliação (troca agendada, cancelamento, atraso, volta ao Gratuito e retorno ao pagar)

## Phase 7: Polish

- [X] T029 (analyst) `docs/PLANOS.pt-BR.md` (planos, limites, pagamento, inadimplência, MCP, configuração) e atualização de `README.md`, `docs/MCP.pt-BR.md` (59 ferramentas), `docs/MARCAS.pt-BR.md`, `docs/TIMES.pt-BR.md`, `docs/EMAILS.pt-BR.md`
- [X] T030 (devops-engineer) Variáveis/segredos: `Asaas__*`, `Payments__*`, `Security__SecretEncryptionKey` no `docker-compose.yml` (`VIRALT_*` locais), `.env.example`, configmap/secret k8s e `.github/workflows/deploy-prod.yml` com a checagem de chave de produção da skill; remover `Brands__MaxPerUser`/`Teams__MaxMembers`; sem criar secrets reais nem aplicar no cluster
- [X] T031 (main) `CLAUDE.md`: parágrafo de planos/pagamento, 59 ferramentas MCP, provider chain com `BillingProvider`, rotas `/account/plan*`
- [X] T032 (main) Build e testes completos (`dotnet build`, `dotnet test Viralt.Tests`, `dotnet test Viralt.Mcp.Tests`, `npm test`, `npm run build`)
- [ ] T033 (main) Validação local do `quickstart.md` §1–§6 com Asaas sandbox (backup do banco antes; depende das chaves sandbox no `.env`)

## Dependencies

- T001 antes de T014, T017, T023, T027 (frontend usa o design).
- Phase 2 (T003–T006) antes de tudo no backend; T007 em paralelo após T006.
- US3 (T008–T013) independe do pagamento: entrega os limites com todos no Gratuito.
- US1 depende de T003/T016. US2 depende de T018–T022. US4 depende de US2.
- Polish por último; T033 depende das chaves sandbox.

## Parallel Examples

- Backend US3 (T008–T013) ‖ frontend T017 (preços) com o contrato.
- T018 (adaptador) ‖ T019 (protector) ‖ T022 (e-mails).
- Testes (T007, T015, T024, T028) assim que o código correspondente existir.

## Implementation Strategy

1. MVP: Setup + Foundational + US3 + US1 (limites e tabela de preços, todos no Gratuito).
2. US2 (assinar) → plano pago funcionando no sandbox.
3. US4 (gerenciar + conciliação) → ciclo completo.
4. Polish, docs, config e validação local.

**Atenção ao lançamento**: com US3 em produção, todas as contas ficam no Gratuito (inclusive a do dono
do projeto, com 2 marcas e time). Ativar um plano manualmente para uma conta é um UPDATE no banco de
produção e só com confirmação explícita.
