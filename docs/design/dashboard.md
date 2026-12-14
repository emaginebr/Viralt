# Dashboard do organizador (feature 018, T002)

Entrega do `ux-designer` para `specs/018-payment-wizard-dashboard` (contrato `contracts/ui-routes.md`
§Dashboard, `contracts/api-dashboard.md`). **Sem token novo**: usa o `theme.css` atual e `Components/ui/` +
`Components/charts/`. Mockup: [`mockups/dashboard.html`](./mockups/dashboard.html) (quadros A–J).
Substitui o conteúdo de `Pages/DashboardPage/index.tsx` (rota `/admin`). Os antigos atalhos "Campanhas" /
"Nova campanha" no fim da página foram retirados (já existem na navegação e no cabeçalho de boas-vindas).

Direção visual: **bento minimalista, "painel de bordo"**. Uma saudação curta, o que exige ação (cobrança),
depois o desempenho (estatísticas gerais) e, por último, o que a conta tem (plano e limites). Números grandes em Fredoka
(`font-display tabular-nums`), texto em Figtree, cores só por token e **sempre com texto/ícone junto**.
Sem modais.

## 1. Estrutura

```
PageContainer (default, max-w-7xl)
 ├ DashboardWelcome                         (1)
 ├ BillingAlert                             (2, só se pendente/em atraso)
 ├ section "Estatísticas gerais"            (4)
 │   ├ cabeçalho: h2 + PeriodSelector
 │   ├ dl.grid StatTile × 6
 │   ├ div.grid.lg:grid-cols-12:  ChartCard (col-span-7) + TopCampaignsCard (col-span-5)
 │   └ EntryTypesCard (tabela/lista)
 └ div.grid.gap-6.lg:grid-cols-12           (3)
     ├ PlanSummaryCard   lg:col-span-5
     └ PlanLimitsCard    lg:col-span-7
```

DOM e ordem visual coincidem (sem `order`). O bloco 4 **tem estado próprio**: erro ou carregamento dele não
esconde os blocos 1 a 3. Dados dos blocos 1–3 vêm de `useBilling` (assinatura, limites, uso), `AuthContext`
(nome) e `BrandContext`/`CampaignContext` (contagens já usadas por `UsageCounter`); o bloco 4 de
`GET api/Dashboard/overview?days=&tz=`.

Componentes novos: `Components/dashboard/` (`DashboardWelcome`, `BillingAlert`, `PlanSummaryCard`,
`PlanLimitsCard`, `LimitMeter`, `FeatureAvailabilityRow`, `PeriodSelector`, `StatTile`, `TopCampaignsCard`,
`EntryTypesCard`). Reusados: `Card`, `Button`, `Alert`, `Badge`, `Skeleton`, `Spinner`, `Table`,
`PageContainer`/`PageHeader`, `ChartCard`, `DailyBarChart`, `ChartDataTable`, `RankedBarList`,
`entryActionCatalog` (nome do tipo), `planFormat`, `billingFormat`.

## 2. `DashboardWelcome`

`PageHeader`-like manual (sem breadcrumb): `h1 tabIndex={-1} class="font-display text-2xl font-bold lg:text-3xl"`
"Bem-vindo(a), {primeiro nome}" (primeira palavra de `user.name`; sem nome → "Bem-vindo(a)"). Abaixo,
`p class="mt-1 text-muted-foreground"` contextual:

| Estado | Subtítulo | Ações |
|---|---|---|
| sem campanhas (`totals.campaigns = 0`) | "Sua conta está pronta. Crie a primeira campanha e comece a juntar participantes." | `Button primary lg` "Crie sua primeira campanha" → `/campaigns/new` (com `faPlus`) |
| com campanhas | "Você tem {X} campanhas ativas e {Y} novos participantes nos últimos {N} dias." (singular tratado por i18n plural) | `Button primary` "Nova campanha" + `Button outline` "Ver campanhas" (âncora/rota da lista atual) |
| carregando estatísticas | "Carregando o resumo da sua conta…" + `Skeleton h-5 w-64` | CTA "Nova campanha" já ativa |
| estatísticas falharam | "Veja abaixo o plano e os limites da sua conta." | CTA "Nova campanha" |

Layout: `flex flex-col gap-4 sm:flex-row sm:items-end sm:justify-between`. Sem campanhas, o bloco vira
`Card` `bg-primary-subtle p-6` com ícone `faRocket` em círculo `size-12 bg-primary text-primary-foreground`.
Conta com e-mail não confirmado: `RequireAuth` já redireciona; nada a fazer aqui.

## 3. `BillingAlert` (FR-017)

Mostra-se quando `subscription.status` é `pending` ou `overdue`, ou `pendingOrderId` existe. `role="alert"` não
é usado (carga inicial); `Alert` com `aria-live="polite"` padrão do componente.

| Situação | Variante | Título + texto | Ação |
|---|---|---|---|
| overdue | `danger` | "Pagamento em atraso." "Pague até {data} para continuar no {plano}. Depois a conta volta ao Gratuito, sem apagar nada." | `Button primary sm` "Pagar agora" → `/account/plan/checkout?order={id}` |
| pending (PIX/boleto gerado) | `warning` | "Pagamento pendente." "Estamos aguardando a confirmação da cobrança do {plano}." | "Ver cobrança" → idem |
| pending sem pedido legível | `warning` | mesmo texto | "Ver meu plano" → `/account/plan` |

Ordem de precedência: overdue > pending. Link sempre para o wizard (nunca modal).

## 4. `PlanSummaryCard` (`lg:col-span-5`)

`Card p-5`, `h2 class="m-eyebrow"` "Seu plano". Conteúdo:
- Nome `font-display text-2xl font-bold` + `Badge` de situação com ícone:
  | Situação | Badge | Ícone |
  |---|---|---|
  | Ativo | `success` "Ativo" | `faCircleCheck` |
  | Pendente | `info` "Pendente" | `faHourglassHalf` |
  | Em atraso | `danger` "Em atraso" | `faCircleExclamation` |
  | Cancelado ao fim do período | `warning` "Cancelado" | `faFlagCheckered` |
  | Gratuito | `neutral` "Gratuito" | `faStar` |
- Preço `text-muted-foreground`: "R$ 99,90 por mês" (Gratuito: "Sem custo").
- Linha de data (`faRotate`/`faFlagCheckered`, `text-sm tabular-nums`): "Renova em 08/01/2027" · "Vale até 08/01/2027" (cancelado) ·
  "Muda para o Basic em 08/01/2027" (troca agendada) · Gratuito sem data.
- Rodapé `mt-5 flex flex-wrap gap-3`: `Button outline` "Gerenciar plano" → `/account/plan`; `Button primary` "Fazer upgrade" →
  `/account/plan/change` (**omitido no Enterprise**; no Gratuito vira "Ver planos" → `/#planos`).
- Carregando: `Skeleton` (título h-7 w-40, linha h-4 w-56, botões h-11).

## 5. `PlanLimitsCard` (`lg:col-span-7`, FR-012/013)

`Card p-5`, `h2 m-eyebrow` "Limites do seu plano". Corpo em duas partes.

**5.1 `LimitMeter`** (uso numérico), `ul class="grid gap-5 sm:grid-cols-2"` com Campanhas, Marcas e Membros do time:

```
<li>
  <div class="flex items-baseline justify-between gap-2">
    <span class="flex items-center gap-2 text-sm font-semibold"><i icon/> Campanhas</span>
    <span class="text-sm tabular-nums">1 de 1</span>                      ou "14 · Ilimitado"
  </div>
  <div role="progressbar" aria-valuemin=0 aria-valuemax=max aria-valuenow=cur aria-label="Campanhas: 1 de 1"
       class="mt-2 h-2 rounded-full bg-muted"><div class="h-full rounded-full {cor}" style="width:100%"/></div>
  <p class="mt-1.5 text-xs">{mensagem de estado}</p>
</li>
```

| Uso | Barra | Selo/Texto (não só cor) | Extra |
|---|---|---|---|
| < 80% | `bg-primary` | nenhum | — |
| ≥ 80% e < 100% | `bg-warning` | `faTriangleExclamation text-warning` + "Quase no limite" | link "Ver planos" |
| ≥ 100% | `bg-danger` | `faCircleExclamation text-danger` + "Limite atingido" | `Button primary sm` "Fazer upgrade" → `/account/plan/change` |
| `max = null` | sem barra | texto "{n} · Ilimitado" com `faInfinity` | — |
| Membros no Gratuito (`teamIncluded=false`) | sem barra | "Indisponível no Gratuito" (ver §5.2) | — |

Membros do time: "{n} membros" ("Ilimitado" quando o plano tem time; sem limite numérico hoje). Textos de estado
`text-xs`, cores `text-warning`/`text-danger` apenas nos ícones e `text-foreground` no texto, para manter contraste.

**5.2 `FeatureAvailabilityRow`** (disponibilidade), `ul class="mt-6 divide-y divide-border rounded-md border border-border"` com 3 linhas:
Equipe (`faUserGroup`), Acesso MCP (`faPlug`), Ações sociais do Instagram (`faInstagram`, brands). Cada `li class="flex items-center gap-3 p-3"`:
- Incluído: `faCircleCheck text-success` + nome + `Badge success` "Incluído".
- Indisponível: `faLock text-muted-foreground` + nome + `Badge neutral` "Indisponível" + `text-sm text-muted-foreground`
  "Disponível a partir do {plano}" + `m-link` "Ver planos" → `/#planos`.
- O "plano necessário" é o primeiro plano de `GET api/Billing/plans` que tem o recurso (research); não fixar nomes no código.
- Instagram "incluído" só quando as ações 2/53–57 são permitidas (Basic ou superior).

`PlanLimitsCard` em < lg ocupa a largura toda, abaixo de `PlanSummaryCard`; `LimitMeter` em 1 coluna < sm.

## 6. Estatísticas gerais (FR-014)

### 6.1 Cabeçalho e `PeriodSelector`

`div class="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between"`: `h2 font-display text-xl font-semibold`
"Estatísticas gerais" + `p text-sm text-muted-foreground` "Todas as campanhas que você pode ver, próprias e de times."
O seletor: `div role="group" aria-label="Período"` com 3 `Button size="sm"`, `aria-pressed`; selecionado
`variant="secondary"`, outros `variant="outline"`; rótulos "7 dias", "30 dias", "90 dias". Padrão 30. Trocar refaz a
busca (`days`), mantém o conteúdo anterior com `aria-busy="true"` e `opacity-60` até chegar (sem esvaziar). Fuso:
`Intl.DateTimeFormat().resolvedOptions().timeZone`. Estado do período fica na URL (`?days=7|30|90`, `replace`).

### 6.2 `StatTile` × 6

`dl class="grid grid-cols-2 gap-3 lg:grid-cols-3 xl:grid-cols-6"`; cada tile `Card p-4` (grupo `div` com `dt`/`dd`):
`dd order-first font-display text-3xl font-bold tabular-nums`; `dt text-sm text-muted-foreground`; ícone decorativo
`size-9 rounded-md` com par `bg-{x}-subtle text-{x}`:

| Tile | Campo | Ícone | Par |
|---|---|---|---|
| Campanhas ativas | `totals.activeCampaigns` | `faBullhorn` | `primary` |
| Participantes | `totals.participants` | `faUsers` | `success` |
| Novos no período | `periodParticipants` | `faUserPlus` | `info` |
| Pontos | `totals.points` | `faTicket` | `warning` |
| Indicações | `totals.referrals` | `faShareNodes` | `primary` |
| Visualizações | `totals.views` | `faEye` | `info` |

Números formatados com `Intl.NumberFormat(locale)`; acima de 99 999 usar notação compacta ("124 mil") com o valor
completo em `title` e `aria-label`. Tile "Novos no período" adiciona `dd` secundário `text-xs`: "últimos {N} dias".

### 6.3 Gráfico diário

`ChartCard` (título "Novos participantes por dia", descrição "Últimos {N} dias") com `DailyBarChart` (`data` =
`daily`, rótulos i18n da feature 015) e botão `ghost sm` "Ver como tabela" que alterna para `ChartDataTable`
(equivalente em tabela, sem modal; `aria-expanded`). Sem dados no período (todos zero): em vez do gráfico,
`p` "Nenhum cadastro nos últimos {N} dias." com `faChartColumn`. `lg:col-span-7`.

### 6.4 `TopCampaignsCard` (`lg:col-span-5`)

`Card p-5`, `h3` "Campanhas em destaque". `ol class="divide-y divide-border"`; cada `li class="flex items-center gap-3 py-3"`:
posição `size-7 rounded-full bg-muted text-sm font-semibold tabular-nums`, bloco `min-w-0 flex-1`
com `Link` (`text-link font-semibold truncate`, → `/campaigns/{id}`) e `text-xs text-muted-foreground`
"{periodParticipants} novos · {totalParticipants} no total", e `Badge` de status ("Publicada"/"Rascunho"/"Encerrada").
Vazio: "Suas campanhas com mais cadastros aparecem aqui." + CTA "Nova campanha".

### 6.5 `EntryTypesCard` — tarefas mais concluídas

`Card`, `h3` "Desempenho por tipo de tarefa", descrição "Conclusões aprovadas nos últimos {N} dias."
- ≥ md: `Table` com colunas Tarefa · Conclusões · Pontos · Participantes · Campanhas (numéricas à direita, `tabular-nums`,
  `scope="col"`; nome do tipo via `entryActionCatalog` com ícone da rede e `Badge` opcional "Instagram"). Ordem vinda da API.
- < md: lista de cartões `ul`, cada um com o nome e uma `dl` 2×2 (Conclusões, Pontos, Participantes, Campanhas); sem rolagem horizontal.
- Vazio: "Ainda não há tarefas concluídas neste período." Sem campanhas: dica "Crie uma campanha e adicione tarefas para ver o desempenho."

## 7. Estados da página

| Estado | Comportamento |
|---|---|
| Carregando (1ª vez) | Boas-vindas com nome (vem do contexto, imediato); `Skeleton` nos cards do bloco 3 e do bloco 4 no mesmo grid |
| Erro nas estatísticas | `Alert danger` no lugar do conteúdo do bloco 4: "Não foi possível carregar as estatísticas." + `Button outline sm` "Tentar novamente"; blocos 1–3 intactos |
| Erro no plano/cobrança | `Alert warning` no lugar do bloco 3 com "Tentar novamente" |
| Conta Free no limite | Campanhas 1 de 1 `danger` + `Button primary sm` "Fazer upgrade"; Equipe/MCP/Instagram "Indisponível" |
| Conta sem campanhas | Boas-vindas com CTA grande; tiles em 0; gráfico e tabelas com estados vazios; `TopCampaignsCard` com CTA |
| Enterprise | sem "Fazer upgrade"; tudo "Incluído"/"Ilimitado" |
| Membro de time (sem ser dono) | Estatísticas das campanhas legíveis; plano e limites são **da própria conta do usuário** (como hoje) |
| Atualizando período | conteúdo anterior com `aria-busy` + `opacity-60`; `Spinner sm` ao lado do seletor |

Foco inicial: `h1` com `tabIndex={-1}` focado ao montar. `prefers-reduced-motion`: barras de limite e gráfico sem `transition`.

## 8. Responsivo

| Largura | Layout |
|---|---|
| ≥ 1280 | bloco 3 em 5/7; tiles 6 por linha; gráfico 7 + destaque 5; tabela completa |
| 1024–1279 | bloco 3 em 5/7; tiles 3 por linha; gráfico 7 + destaque 5 |
| 768–1023 | bloco 3 em 1 coluna; tiles 3 por linha; gráfico e destaque em 1 coluna; tabela completa |
| < 768 (375) | tudo em 1 coluna; tiles 2 por linha; tarefas em cartões; botões do `PlanSummaryCard` em coluna (`fullWidth`) |

Alvos ≥ 44 px (`min-h-11`); sem rolagem horizontal em 375 px; contraste só por pares do `tokens.md` §5.

## 9. Textos (chaves `dashboard.*`, pt / en / es)

| Chave | pt | en | es |
|---|---|---|---|
| `welcome.title` | Bem-vindo(a), {{name}} | Welcome, {{name}} | Bienvenido(a), {{name}} |
| `welcome.titleNoName` | Bem-vindo(a) | Welcome | Bienvenido(a) |
| `welcome.empty` | Sua conta está pronta. Crie a primeira campanha e comece a juntar participantes. | Your account is ready. Create your first campaign and start gathering participants. | Tu cuenta está lista. Crea tu primera campaña y empieza a reunir participantes. |
| `welcome.summary_one` | Você tem {{count}} campanha ativa e {{participants}} novos participantes nos últimos {{days}} dias. | You have {{count}} active campaign and {{participants}} new participants in the last {{days}} days. | Tienes {{count}} campaña activa y {{participants}} nuevos participantes en los últimos {{days}} días. |
| `welcome.summary_other` | Você tem {{count}} campanhas ativas e {{participants}} novos participantes nos últimos {{days}} dias. | You have {{count}} active campaigns and {{participants}} new participants in the last {{days}} days. | Tienes {{count}} campañas activas y {{participants}} nuevos participantes en los últimos {{days}} días. |
| `welcome.loading` | Carregando o resumo da sua conta… | Loading your account summary… | Cargando el resumen de tu cuenta… |
| `welcome.fallback` | Veja abaixo o plano e os limites da sua conta. | See your plan and limits below. | Mira abajo el plan y los límites de tu cuenta. |
| `welcome.createFirst` | Crie sua primeira campanha | Create your first campaign | Crea tu primera campaña |
| `welcome.newCampaign` | Nova campanha | New campaign | Nueva campaña |
| `welcome.viewCampaigns` | Ver campanhas | View campaigns | Ver campañas |
| `billing.overdue.title` | Pagamento em atraso. | Payment overdue. | Pago atrasado. |
| `billing.overdue.text` | Pague até {{date}} para continuar no {{plan}}. Depois a conta volta ao Gratuito, sem apagar nada. | Pay by {{date}} to stay on {{plan}}. After that the account returns to Free, with nothing deleted. | Paga hasta el {{date}} para seguir en {{plan}}. Después la cuenta vuelve al plan Gratuito, sin borrar nada. |
| `billing.overdue.cta` | Pagar agora | Pay now | Pagar ahora |
| `billing.pending.title` | Pagamento pendente. | Payment pending. | Pago pendiente. |
| `billing.pending.text` | Estamos aguardando a confirmação da cobrança do {{plan}}. | We are waiting for the {{plan}} charge to be confirmed. | Estamos esperando la confirmación del cobro de {{plan}}. |
| `billing.pending.cta` | Ver cobrança | View charge | Ver cobro |
| `billing.pending.plan` | Ver meu plano | View my plan | Ver mi plan |
| `plan.title` | Seu plano | Your plan | Tu plan |
| `plan.perMonth` | {{price}} por mês | {{price}} per month | {{price}} al mes |
| `plan.free` | Sem custo | No cost | Sin costo |
| `plan.status.active` | Ativo | Active | Activo |
| `plan.status.pending` | Pendente | Pending | Pendiente |
| `plan.status.overdue` | Em atraso | Overdue | Atrasado |
| `plan.status.canceled` | Cancelado | Cancelled | Cancelado |
| `plan.status.free` | Gratuito | Free | Gratuito |
| `plan.renews` | Renova em {{date}} | Renews on {{date}} | Se renueva el {{date}} |
| `plan.validUntil` | Vale até {{date}} | Valid until {{date}} | Vale hasta el {{date}} |
| `plan.switches` | Muda para o {{plan}} em {{date}} | Switches to {{plan}} on {{date}} | Cambia a {{plan}} el {{date}} |
| `plan.manage` | Gerenciar plano | Manage plan | Gestionar plan |
| `plan.upgrade` | Fazer upgrade | Upgrade | Mejorar plan |
| `plan.seePlans` | Ver planos | See plans | Ver planes |
| `limits.title` | Limites do seu plano | Your plan limits | Límites de tu plan |
| `limits.campaigns` | Campanhas | Campaigns | Campañas |
| `limits.brands` | Marcas | Brands | Marcas |
| `limits.members` | Membros do time | Team members | Miembros del equipo |
| `limits.of` | {{current}} de {{max}} | {{current}} of {{max}} | {{current}} de {{max}} |
| `limits.unlimited` | {{current}} · Ilimitado | {{current}} · Unlimited | {{current}} · Ilimitado |
| `limits.near` | Quase no limite | Close to the limit | Cerca del límite |
| `limits.reached` | Limite atingido | Limit reached | Límite alcanzado |
| `limits.aria` | {{name}}: {{current}} de {{max}} | {{name}}: {{current}} of {{max}} | {{name}}: {{current}} de {{max}} |
| `features.team` | Equipe | Team | Equipo |
| `features.mcp` | Acesso MCP | MCP access | Acceso MCP |
| `features.instagram` | Ações sociais do Instagram | Instagram social actions | Acciones sociales de Instagram |
| `features.included` | Incluído | Included | Incluido |
| `features.unavailable` | Indisponível | Unavailable | No disponible |
| `features.from` | Disponível a partir do {{plan}} | Available from {{plan}} | Disponible desde {{plan}} |
| `stats.title` | Estatísticas gerais | Overview | Estadísticas generales |
| `stats.subtitle` | Todas as campanhas que você pode ver, próprias e de times. | All campaigns you can see, yours and your teams'. | Todas las campañas que puedes ver, propias y de equipos. |
| `stats.period` | Período | Period | Período |
| `stats.days` | {{count}} dias | {{count}} days | {{count}} días |
| `stats.activeCampaigns` | Campanhas ativas | Active campaigns | Campañas activas |
| `stats.participants` | Participantes | Participants | Participantes |
| `stats.newInPeriod` | Novos no período | New in period | Nuevos en el período |
| `stats.lastDays` | últimos {{days}} dias | last {{days}} days | últimos {{days}} días |
| `stats.points` | Pontos | Points | Puntos |
| `stats.referrals` | Indicações | Referrals | Referidos |
| `stats.views` | Visualizações | Views | Visualizaciones |
| `chart.title` | Novos participantes por dia | New participants per day | Nuevos participantes por día |
| `chart.desc` | Últimos {{days}} dias | Last {{days}} days | Últimos {{days}} días |
| `chart.table` | Ver como tabela | View as table | Ver como tabla |
| `chart.chart` | Ver como gráfico | View as chart | Ver como gráfico |
| `chart.empty` | Nenhum cadastro nos últimos {{days}} dias. | No sign-ups in the last {{days}} days. | Ningún registro en los últimos {{days}} días. |
| `top.title` | Campanhas em destaque | Top campaigns | Campañas destacadas |
| `top.row` | {{period}} novos · {{total}} no total | {{period}} new · {{total}} total | {{period}} nuevos · {{total}} en total |
| `top.empty` | Suas campanhas com mais cadastros aparecem aqui. | Your campaigns with the most sign-ups show up here. | Aquí aparecen tus campañas con más registros. |
| `types.title` | Desempenho por tipo de tarefa | Performance by task type | Rendimiento por tipo de tarea |
| `types.desc` | Conclusões aprovadas nos últimos {{days}} dias. | Approved completions in the last {{days}} days. | Finalizaciones aprobadas en los últimos {{days}} días. |
| `types.task` | Tarefa | Task | Tarea |
| `types.completions` | Conclusões | Completions | Finalizaciones |
| `types.points` | Pontos | Points | Puntos |
| `types.participants` | Participantes | Participants | Participantes |
| `types.campaigns` | Campanhas | Campaigns | Campañas |
| `types.empty` | Ainda não há tarefas concluídas neste período. | No completed tasks in this period yet. | Aún no hay tareas completadas en este período. |
| `types.hint` | Crie uma campanha e adicione tarefas para ver o desempenho. | Create a campaign and add tasks to see performance. | Crea una campaña y añade tareas para ver el rendimiento. |
| `error.stats` | Não foi possível carregar as estatísticas. | Could not load the statistics. | No se pudieron cargar las estadísticas. |
| `error.plan` | Não foi possível carregar seu plano. | Could not load your plan. | No se pudo cargar tu plan. |
| `retry` | Tentar novamente | Try again | Reintentar |
| `campaignStatus.draft` / `published` / `ended` | Rascunho / Publicada / Encerrada | Draft / Published / Ended | Borrador / Publicada / Finalizada |

## 10. Acessibilidade (checklist)

- Um `h1`; seções com `h2`; cartões internos com `h3`. `section aria-labelledby`.
- Progressbars com `aria-label` completo ("Campanhas: 1 de 1"); estado dito em texto, nunca só por cor.
- `PeriodSelector` com `aria-pressed`; mudança de período anuncia em `aria-live="polite"` "Mostrando os últimos 30 dias".
- Gráfico tem tabela equivalente; tabela com `caption` `sr-only`.
- Foco visível, alvos ≥ 44 px, `prefers-reduced-motion` respeitado, nenhuma informação só por cor.
