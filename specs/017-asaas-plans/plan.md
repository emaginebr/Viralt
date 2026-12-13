# Implementation Plan: Planos pagos com assinatura e tabela de preços

**Branch**: `017-asaas-plans` | **Date**: 2026-12-12 | **Spec**: [spec.md](spec.md)
**Input**: Feature specification from `/specs/017-asaas-plans/spec.md`

## Summary

Quatro planos por conta (Gratuito R$ 0, Basic R$ 49,90, Business R$ 99,90, Enterprise R$ 199,90) com
limites de campanhas, marcas, time, redes sociais ("visitar" no Gratuito), MCP e selo "Feito com
Viralt"; tabela de preços na página principal; assinatura mensal paga por PIX, boleto ou cartão no
próprio site seguindo a skill `pagamento-asaas` (adaptador `dotnet-asaas`, provedor invisível,
webhook idempotente + conciliação, cartão salvo cifrado). Limites aplicados num serviço de domínio
único (`IPlanLimitService`) nos pontos que já existem (criação de campanha/marca, convite/aceite,
acesso de membros, tokens MCP, tipos de tarefa); contas atuais começam no Gratuito sem perder dados.

## Technical Context

**Language/Version**: C# / .NET 8 (backend); TypeScript 5 + React 18 (frontend)
**Primary Dependencies**: ASP.NET Core, EF Core 9 (Npgsql), HotChocolate 14.3, FluentValidation,
ModelContextProtocol.AspNetCore, `IHttpClientFactory` (Asaas REST v3 via skill `dotnet-asaas`),
`System.Security.Cryptography.AesGcm`; Vite 6, Tailwind 4, Radix, sonner, i18next — nenhuma
dependência nova
**Storage**: PostgreSQL — colunas `users.plan_key/plan_renews_at/cpf_cnpj/gateway_customer_id`;
tabelas `subscriptions`, `orders`, `payment_events`, `user_saved_cards` (migration `Plans`)
**Testing**: xUnit + Moq (`Viralt.Tests`, `Viralt.Mcp.Tests`), Vitest (frontend); validação local
com Asaas sandbox
**Target Platform**: API e frontend no cluster Kubernetes (`viralt.site`)
**Project Type**: web (backend + frontend) + servidor MCP
**Performance Goals**: plano efetivo resolvido com cache de 30 s (sem consulta extra por requisição
além da primeira); PIX/cartão liberam o plano em até 1 min após a confirmação (SC-003)
**Constraints**: nenhum dado de cartão completo, CVV, token ou id/nome do provedor em respostas,
logs, banco (exceto token cifrado) e frontend; aplicação de pagamento só após conferir no provedor;
sem redirecionamento ao provedor
**Scale/Scope**: ~10 endpoints de cobrança, 1 webhook, 1 hosted service, 5 e-mails, 3 ferramentas MCP,
3 telas novas + seção da home

## Constitution Check

| Regra | Situação |
|---|---|
| Skills obrigatórias (`dotnet-architecture`, `dotnet-fluent-validation`, `dotnet-graphql`, `react-architecture`, `dotnet-mailersend` para e-mails) + `pagamento-asaas`/`dotnet-asaas` | ✅ previstas nas tarefas |
| Clean Architecture (DTO/Domain/Infra.Interfaces genérico/Infra/Application) | ✅ `PlanCatalog` (DTO), serviços no Domain, adaptador em Infra/AppServices |
| Convenções de banco (snake_case, `bigint` identity, `timestamp without time zone`, `fk_*` ClientSetNull) | ✅ data-model |
| Sem serviço intermediário (Princípio X): integrações diretas em `Viralt.Infra/AppServices` | ✅ `AsaasAppService` direto |
| Segredos só em env/secret; nunca no repositório | ✅ `VIRALT_PAYMENT_*`, `VIRALT_SECRET_ENCRYPTION_KEY` |
| Regra MCP: todo endpoint novo de organizador → ferramenta ou `Excluded` justificado | ✅ contracts/mcp-tools.md |
| E-mails só por templates | ✅ 5 templates pt |
| Frontend: Tailwind + tokens + `Components/ui/`, i18n pt/en/es | ✅ |
| Agentes: ux-designer → dotnet-developer → react-developer → qa-developer → analyst → devops | ✅ |
| Commits `fix:` | ✅ |

Sem violações. Reavaliado após o design: sem mudanças.

## Project Structure

### Documentation (this feature)

```text
specs/017-asaas-plans/
├── plan.md  research.md  data-model.md  quickstart.md
├── contracts/ (api-billing.md, mcp-tools.md, ui.md)
└── tasks.md (/speckit.tasks)
```

### Source Code (repository root)

```text
backend/
├── Viralt.DTO/Billing/          PlanCatalog, PlanLimits, BillingCodes, Payment*Info, Subscription*Info
├── Viralt.DTO/Settings/         AsaasSettings, PaymentSettings, SecuritySettings (BrandSettings removido, TeamSettings sem MaxMembers)
├── Viralt.Domain/Models/        Subscription, Order, PaymentEvent, UserSavedCard; User (+plan)
├── Viralt.Domain/Services/      PlanService, PlanLimitService, BillingService, PaymentApplyService,
│                                PaymentWebhookService, SecretProtector; ajustes em Campaign/Brand/
│                                TeamInvite/Access/AccessToken/CampaignEntry/EmailNotification
├── Viralt.Infra.Interfaces/     ISubscriptionRepository, IOrderRepository, IPaymentEventRepository,
│                                ISavedCardRepository, AppServices/IAsaasAppService
├── Viralt.Infra/                Repositories, AppServices/AsaasAppService, Context, Migrations/Plans,
│                                EmailTemplates/pt/{payment-confirmed,payment-pending,payment-overdue,
│                                plan-downgraded,subscription-canceled}, _layout com {{#showViraltBadge}}
├── Viralt.API/Controllers/      BillingController, PaymentWebhookController
├── Viralt.API/Services/         PaymentReconciliationService (hosted)
├── Viralt.API/Auth/             PersonalAccessTokenHandler (403 PLAN_LIMIT_REACHED mcp), SensitivePayload
├── Viralt.GraphQL/              ViraltBadgeExtension (público + admin)
└── Viralt.Mcp/Tools/            BillingTools (3) + ToolRouteMap

frontend/src/
├── types/billing.ts  Services/billingService.ts  Contexts/BillingContext.tsx  hooks/useBilling.ts
├── Pages/HomePage/PricingSection.tsx
├── Pages/AccountPlanPage/  Pages/CheckoutPage/ (CreditCardForm, SavedCardOption, PixPanel, BoletoPanel)
├── Components/PlanLimitNotice.tsx  (erros PLAN_LIMIT_REACHED)
└── ajustes: Header (Planos/Plano), BrandsPage, CampaignSearchPage, TeamPage, AccessTokensPage,
    construtor (entries), PublicCampaignPage, WidgetPage

deploy/k8s/viralt/  secret/configmap: Asaas__*, Payments__*, Security__* ; .github/workflows/deploy-prod.yml
(checagem da chave de produção)
docs/  PLANOS.pt-BR.md (+ README, MCP, MARCAS, TIMES, EMAILS); docs/design/pricing.md
```

**Structure Decision**: web app existente (backend + frontend + MCP); nenhum projeto novo.

## Complexity Tracking

Sem violações da constitution.
