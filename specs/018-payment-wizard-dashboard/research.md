# Research: feature 018

## R1. Estado do wizard na URL

- **Decision**: o wizard guarda `step`, `plan`, `method` e `order` na query string de `/account/plan/checkout`:
  - `step`: `plan`, `payer`, `method`, `payment` ou `done`.
  - Cada avanço faz `navigate` com push. O Voltar do navegador volta um passo.
  - Os dados vêm do servidor a cada carga: o preview do plano, o perfil do pagador, o cartão salvo e o pedido via `orders/{id}/payment`.
- **Rationale**: atende o FR-003 sem estado persistido no cliente. Um recarregamento no passo `payment` com `order` reabre a mesma cobrança, então não há nova cobrança (FR-005).
- **Alternatives**:
  - Rota por passo (`/checkout/payer`): mais rotas, sem ganho.
  - `sessionStorage`: arrisca vazar dados de cartão e falha entre abas.

## R2. Guarda de passos

- **Decision**: uma função pura `resolveStep(requested, context)` decide o passo real a partir do contexto:
  - sem plano válido, vai para `/account/plan/change`;
  - sem perfil de pagador válido, vai para `payer`;
  - sem `method`, vai para `method`;
  - `payment` sem `order` com PIX/boleto, vai para `method`;
  - pedido pago, vai para `done`.

  A correção usa `replace`, para não poluir o histórico.
- **Rationale**: trata a edge case de acesso direto a um passo adiantado. É testável em Vitest sem a interface.
- **Alternatives**: validar em cada passo, o que espalha a regra.

## R3. Cartão no passo "Pagamento"

- **Decision**:
  - No passo `method`, o usuário escolhe entre cartão salvo, novo cartão, PIX e boleto. Nada é cobrado nesse passo.
  - No passo `payment`:
    - cartão novo: mostra o formulário e o botão "Pagar";
    - cartão salvo: mostra a confirmação;
    - PIX/boleto: mostra o botão "Gerar PIX/boleto". Ele chama `POST api/Billing/subscription` e troca a URL para `order={id}` com `replace`, e então aparece a cobrança.
  - Os dados do cartão ficam só no estado local do formulário.
- **Rationale**: nenhuma cobrança nasce só por navegar. Recarregar a página mantém o pedido.
- **Alternatives**: gerar o PIX ao escolher o método, o que cria cobranças órfãs ao voltar.

## R4. Páginas no lugar das modais

- **Decision**: as modais da página do plano viram páginas:

  | Antes (modal) | Depois (rota) |
  |---|---|
  | `PaymentModal` | `/account/plan/checkout?order={id}` (o wizard entra em `payment`; o plano vem do pedido) |
  | `ChangePlanModal` | `/account/plan/change` (com `?plan=` para pré-selecionar) |
  | `ChangeCardModal` | `/account/plan/card` |
  | Modal de pagador | `/account/plan/payer?return=` |
  | Confirmação de cancelamento | `/account/plan/cancel` |

  O link antigo `/account/plan?plan=x` passa a redirecionar para `/account/plan/change?plan=x`.
- **Rationale**: cumpre o FR-001 e o FR-007. Os componentes de conteúdo (`OrderPaymentView`, `CreditCardForm`, `PayerForm`, `PlanCard`) são reusados.

## R5. Agregação do dashboard

- **Decision**: o endpoint novo é `GET api/Dashboard/overview?days={7|30|90}&tz={IANA}`, no `DashboardOverviewService` do Domain.
  - **Owners**: vêm de `IAccessService.ReadableOwnerIds(userId)`.
  - **Período**: vai de hoje − (days−1) até hoje, no fuso `tz`.
    - Um `tz` inválido usa o padrão de `CampaignTimeZone.ResolveTimeZone`.
    - Um `days` fora da lista dá 400 `INVALID_PERIOD`.
  - **Consultas agrupadas no banco** (repositórios):
    1. Totais gerais: campanhas ativas e totais, participantes, pontos (`SUM(total_entries)`), indicações e views (`SUM(view_count)`).
    2. Cadastros no período: lista de `(campaignId, createdAt)` com `created_at >= início UTC − 1 dia`. A conversão para o dia local é feita em memória, como na feature 015.
    3. Conclusões aprovadas no período por `entry_type`: count, soma de pontos e participantes distintos. Ficam de fora os participantes desqualificados e os status pendente/rejeitado (mesma regra de `SummarizeApprovedCompletions`).
    4. Top 5 campanhas pelos cadastros no período, derivado da consulta 2, com título e slug.
- **Rationale**: são poucas consultas, independentes do número de campanhas (SC-006). As regras de contagem são as da feature 015 (FR-016).
- **Alternatives**:
  - Chamar `CampaignPerformanceService` por campanha: N+1 e fusos misturados.
  - Estender o GraphQL `dashboardAnalytics`: o resto das métricas da feature 015 é REST, e o MCP já mapeia rotas REST.

## R6. Plano e limites no dashboard

- **Decision**: o dashboard reusa `GET api/Billing/subscription` (via `BillingContext.loadSubscription`), que já traz:
  - `planKey`, `status`, `planRenewsAt`, `overdue` e `pendingOrderId`;
  - `usage`: campaigns, brands e teamMembers;
  - `limits`.

  O "plano necessário" de cada recurso indisponível é o primeiro plano do catálogo (`GET api/Billing/plans`) que tem o recurso.
- **Rationale**: nenhum backend novo para plano e limites. A fonte é a mesma da página do plano.

## R7. Gráficos

- **Decision**: reusar `Components/charts/` (SVG próprio + tabela de dados) da feature 015.
- **Rationale**: a constitution não permite biblioteca de gráficos nova. A acessibilidade já está resolvida nesses componentes.
