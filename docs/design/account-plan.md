# Plano e pagamentos: redesenho do layout (`/account/plan`)

Feature 017 (planos Asaas). Esta spec **substitui o layout** de `pricing.md` §3.1 e a
apresentação de §3.2–§3.8 da página `/account/plan`. Regras de negócio, chamadas de API, erros,
modais de cartão/pagador, confirmação de cancelamento e o checkout (§4) seguem em `pricing.md`.

- Mockup: [`mockups/account-plan.html`](./mockups/account-plan.html) (quadros A–I).
- Código atual: `frontend/src/Pages/AccountPlanPage/` (`index.tsx`, `PlanSummaryCard.tsx`,
  `BillingDetailsCard.tsx`, `ChangePlanSection.tsx`, `OrderHistory.tsx`, `PaymentModal.tsx`).
- Tema: só tokens de `theme.css` (painel claro); Fredoka (`font-display`) em títulos e valores,
  Figtree no resto; componentes de `Components/ui/` e `Components/billing/`; ícones FontAwesome.

## 1. Diagnóstico do layout atual

| # | Problema | Onde |
|---|---|---|
| 1 | **Uma coluna de 1024 px para tudo.** A página empilha 4 cards em `max-w-5xl`; `pricing.md` §3.1 pedia grade `2fr/1fr`. As barras de uso ficam com ~900 px, o preço fica longe das ações e a próxima cobrança só aparece depois de rolar. | `index.tsx` (`flex flex-col gap-6`) |
| 2 | **O mesmo estado dito três vezes.** Cancelado: `Alert info` "Assinatura cancelada" + badge "Cancelado" + "vale até 08/01/2027" na linha do preço. Troca agendada: alerta no topo, mas o card do plano não mostra nada. O usuário não sabe onde olhar. | `StatusAlert` + `PlanSummaryCard` |
| 3 | **A informação mais importante para quem paga está escondida.** "Próxima cobrança" é uma linha `dl` muted dentro do segundo card, abaixo do uso; a data já aparece antes ("renova em") sem o valor. | `BillingDetailsCard` (`Row nextCharge`) |
| 4 | **Cancelar tem o mesmo peso que trocar de plano.** `ghost` ao lado de `secondary` no rodapé do card principal: a ação destrutiva fica no caminho do clique principal. | `PlanSummaryCard` `CardFooter` |
| 5 | **"Trocar de plano" abre no meio da página** e empurra cobrança e histórico para baixo. As opções são só nome + preço (`Radio variant="card"`), sem dizer o que muda; o plano atual some da lista, então não há referência de comparação. `pricing.md` §3.6 previa `Modal lg`. | `ChangePlanSection` |
| 6 | **Gratuito vê uma página de cobrança vazia.** "Próxima cobrança: Nenhuma", caixa de cartão vazia, "Dados de cobrança: Pedimos…" e nenhum caminho claro para crescer (o botão de upgrade é `secondary` "Trocar de plano"). | `BillingDetailsCard`, `PlanSummaryCard` |
| 7 | **O card "Cobrança" mistura três assuntos com três tratamentos visuais** (linhas `dl`, caixa com borda, linha solta). Em PIX/boleto ainda aparece "Trocar cartão" se existir cartão da assinatura antiga. | `BillingDetailsCard` |
| 8 | **Uso sem gradação.** Só existe "No limite"; 9 de 10 parece igual a 1 de 10. "Membros do time: Não incluído" é texto morto, sem caminho para o plano que inclui. | `UsageBar` |
| 9 | **Histórico ruim no celular.** `Table` de 6 colunas rola na horizontal a 375 px; a coluna "Ações" está vazia em quase todas as linhas; o vazio é uma linha de texto. | `OrderHistory` |
| 10 | **Esqueleto não corresponde ao layout** (2 `SkeletonCard` empilhados) → salto de layout ao carregar. | `index.tsx` (`loadingSubscription`) |
| 11 | Em **atraso**, o card de cobrança continua dizendo "Próxima cobrança R$ 99,90 em {data vencida}", contradizendo o alerta. | `BillingDetailsCard` |

## 2. Direção: "Extrato de assinatura" (bento minimalista)

Uma grade de blocos (bento) com leitura de extrato bancário: **cada bloco responde a uma pergunta**,
na ordem em que o usuário pergunta.

1. *O que eu tenho e o que acontece a seguir?* → **Plano** (com linha do tempo) + **Próxima cobrança**.
2. *Quanto eu uso e como eu pago?* → **Uso do plano** + **Pagamento** (cartão + dados de cobrança).
3. *O que já paguei?* → **Histórico de pagamentos**.
4. *Quero sair.* → **Cancelar assinatura**, isolado no fim.

Princípios: o estado da assinatura aparece **num lugar só** (a linha do tempo do card do plano);
números grandes em Fredoka `tabular-nums`; uma ação principal por bloco; destrutivo por último;
o gradiente da marca só como filete de 4 px no topo do card do plano (assinatura visual, sem
competir com o `brand-edge` do plano recomendado na tabela de preços).

## 3. Estrutura e grade

```
PageContainer className="max-w-6xl"            (default: px-4 py-6 sm:px-6 lg:px-8 lg:py-8)
PageHeader "Plano e pagamentos" · "Seu plano, a próxima cobrança e o histórico."
div.grid.gap-4.md:gap-6.lg:grid-cols-12
 ├ StatusAlert            lg:col-span-12   (0 ou 1; só atraso / pagamento pendente / rebaixado)
 ├ PlanHeroCard           lg:col-span-7
 ├ NextChargeCard         lg:col-span-5    (Gratuito: UpgradeCard no mesmo slot)
 ├ UsageCard              lg:col-span-7
 ├ PaymentMethodCard      lg:col-span-5
 ├ OrderHistory           lg:col-span-12
 └ CancelSubscriptionSection lg:col-span-12 (só plano pago e não cancelado)
ChangePlanModal (Modal lg) · PaymentModal · Modais de cartão e pagador
```

| Faixa | Layout |
|---|---|
| < 768 (`base`) | uma coluna, `gap-4`; botões de ação `w-full` dentro dos cards (exceto pares lado a lado ≥ 576 via `sm:flex-row`); histórico em **lista** |
| 768–1023 (`md`) | uma coluna, `gap-6`, padding dos cards `md:p-6`; tiles de uso em 3 colunas; histórico em **tabela** |
| ≥ 1024 (`lg`) | 12 colunas: 7 + 5, 7 + 5, 12, 12. Cards da mesma linha com a mesma altura (`grid` estica; conteúdo com `flex flex-col` e ações em `mt-auto`) |

DOM = ordem visual em todas as larguras (sem `order`). Sem `fixed`/`sticky`.

**Carregando**: o mesmo grid com `Skeleton` nos slots (`h-72` 7/5, `h-48` 7/5, `h-64` 12) dentro
de `SkeletonGroup` (`aria-busy`), em vez de dois `SkeletonCard` (quadro I).

## 4. Componentes

Todos os blocos são `Card as="section"` com `aria-labelledby` no título, exceto o cancelamento.
Padding: `p-5 md:p-6` (o `CardContent` atual). Espaço interno entre grupos: `gap-4` (`gap-5` no
hero). Títulos de bloco: `font-display text-xl font-semibold` (h2). Rótulos curtos ("Seu plano",
"Próxima cobrança"): `text-xs font-semibold uppercase tracking-wide text-muted-foreground`.

### 4.1 `StatusAlert` (mantido, reduzido)

Agora só aparece quando há **algo a fazer já**; cancelamento e troca agendada passam para a linha
do tempo (§4.2), com as mesmas ações "Manter assinatura"/"Desfazer troca".

| Situação | Alert | Ação |
|---|---|---|
| Atraso (`overdue` ou `status = overdue`) | `danger` (role alert), texto atual | `primary sm` "Pagar agora" (só se `pendingOrderId`) |
| Primeiro pagamento pendente (`pendingOrderId` sem atraso) | `info`, texto atual | `outline sm` "Ver pagamento" |
| Voltou ao Gratuito por falta de pagamento (`pricing.md` §3.2) | `warning` | `primary sm` "Ver planos" → abre o `ChangePlanModal` |

Em `md+` o texto e o botão ficam lado a lado (`md:flex md:items-center md:gap-4`); no celular o
botão vai abaixo, `w-full`. Se o `Alert` não aceitar esse arranjo pelo `action`, use `action` como
está (botão abaixo do texto) — não criar variante nova só por isso.

### 4.2 `PlanHeroCard` (novo; substitui a metade de cima de `PlanSummaryCard`)

- Filete `div.h-1.bg-brand-gradient` (aria-hidden) no topo; card com `overflow-hidden`.
- Rótulo "Seu plano" (aria-hidden) + `h2` com o nome: `font-display text-4xl font-bold leading-tight`,
  com prefixo `sr-only` "Seu plano: ". Badge de status ao lado (`subscriptionBadge`, sem mudança).
- Preço: `font-display text-2xl font-semibold` + "/mês" (`aria-hidden`, `sr-only` "por mês") +
  " · cobrança mensal" em `text-muted-foreground`. Gratuito: "R$ 0 · sem cobrança".
- **Linha do tempo** (`rounded-md bg-surface-2 p-4`, `<ol>` com `h3 sr-only` "O que acontece a
  seguir"): nó 1 "Hoje · você está no {plano}"; nó 2 = **o único lugar que descreve o estado**:

| Estado | Ícone (círculo `size-6`, fundo `*-subtle`) | Título | Texto | Ação |
|---|---|---|---|---|
| Ativo, cartão | `faRotate` primary | Renova em {data} | {valor} no cartão {bandeira} •••• {final}. Faltam {n} dias. | — |
| Ativo, PIX/boleto | `faRotate` primary | Renova em {data} | A cobrança chega por e-mail antes do vencimento. | — |
| Troca agendada | `faArrowDownWideShort` info | Muda para o {novo} em {data}. | Até lá você continua no {atual}, com tudo liberado. | `outline sm` "Desfazer troca" |
| Cancelado | `faFlagCheckered` warning | Volta ao Gratuito em {data} | Nada é apagado. Acima dos limites do Gratuito, só fica bloqueado criar. | `outline sm` "Manter assinatura" |
| Atraso | `faHourglassHalf` danger | Pague até {data limite} | Depois dessa data a conta volta ao Gratuito. | — (está no alerta) |
| Gratuito | sem linha do tempo | | | |

  "Faltam {n} dias" = dias de calendário até `planRenewsAt` no fuso do navegador (omitir se ≤ 0).
  Botão da linha: abaixo do texto no celular; à direita em `sm+`.
- Gratuito: no lugar da linha do tempo, `PlanFeatureList` do plano atual em `grid sm:grid-cols-2`
  (✓ / — com `sr-only` "Incluído:/Não incluído:", já existente).
- Ações (`mt-auto flex flex-col gap-3 sm:flex-row`): pago → `secondary` "Trocar de plano"
  (`faArrowRightArrowLeft`); Gratuito → `primary` "Fazer upgrade" (`faRocket`) + `outline`
  "Comparar planos" (`/#planos`). Ambos abrem/levam ao `ChangePlanModal` / tabela pública.
- **Cancelar sai daqui** (vai para §4.7).

### 4.3 `NextChargeCard` (novo; parte de cima de `BillingDetailsCard`)

- Rótulo h2 "Próxima cobrança" (estilo rótulo). Valor `font-display text-4xl font-bold tabular-nums`;
  abaixo "em **{data}**" (`text-muted-foreground`, data em `text-foreground`).
- `dl` com borda superior (`border-t border-border pt-4`): "Forma de pagamento" → cartão:
  `CardBrandIcon` + "Visa •••• 4242" (`aria-hidden`) + `sr-only` `cardSrLabel`; PIX/Boleto: rótulo.
- PIX/boleto: hint "O boleto (ou PIX) também chega por e-mail."
- Ação: só com cartão → `outline sm` "Trocar cartão" (abre o mesmo Modal de cartão de §4.5).
  Sem botão em PIX/boleto (corrige #7).
- Estados:
  - **Troca agendada**: valor e data da próxima cobrança vindos da API; hint "Primeira cobrança do {novo}."
  - **Cancelado**: "Nenhuma" em `font-display text-3xl text-muted-foreground` + "O {plano} vale até {data}. Não há mais cobranças."
  - **Atraso**: card `border-2 border-danger`; rótulo "Cobrança em aberto"; badge `danger` "Venceu em {nextDueDate}"; valor; "Pague até **{data limite}**". Sem botão próprio (a ação está no `StatusAlert`; não repetir).
- **Gratuito → `UpgradeCard`** no mesmo slot: círculo `size-11 bg-accent-subtle text-accent-foreground`
  com `faBolt`; h2 "Precisa de mais espaço?"; "No {próximo plano}, por {preço}/mês:"; lista com
  **só os itens que melhoram** em relação ao atual (`planFeatureItems` do alvo filtrado pelos que
  diferem do atual); hint "Pague com PIX, boleto ou cartão. Cancele quando quiser."; `outline`
  "Assinar o {plano}" → `checkoutUrl(key)`. Próximo plano = primeiro de `PLAN_KEYS` acima do atual.
  Se `payments.enabled` for falso, o botão fica `disabled` e aparece o `Alert warning` atual de
  indisponibilidade.

### 4.4 `UsageCard` (novo; metade de baixo de `PlanSummaryCard`)

- h2 "Uso do plano"; à direita, `link` "Aumentar limites" (abre o modal) **só** se algum item
  estiver no limite.
- `ul.grid.gap-3.sm:grid-cols-3` (no `lg` o card tem ~680 px: 3 tiles de ~210 px). Tile =
  `li rounded-md border border-border p-4 flex flex-col gap-2` (manter `data-testid="usage-{key}"`):
  1. Ícone + rótulo (`faBullhorn` Campanhas, `faStore` Marcas, `faUserGroup` Membros do time).
  2. Número `font-display text-3xl font-semibold tabular-nums` + "de {max}" / "ilimitado" /
     "não incluído" em `text-muted-foreground` (traço "—" quando não incluído).
  3. Barra `h-2 rounded-full bg-surface-2` com `role="progressbar"` (atributos atuais); ilimitado
     e não incluído mostram só o trilho (`aria-hidden`).
  4. Linha de situação — **o texto diz o estado, a cor só repete**:

| Situação | Barra | Texto |
|---|---|---|
| < 80 % | `bg-primary` | "Restam {n}" (muted) |
| ≥ 80 % e < 100 % | `bg-warning` | `faGaugeHigh` "Resta {n}" / "Restam {n}" (`text-warning font-semibold`) |
| ≥ 100 % | `bg-warning` | `faTriangleExclamation` "No limite" |
| Ilimitado | trilho | "Sem limite no seu plano" |
| Não incluído | trilho | link "Disponível a partir do {plano}" (abre o modal pré-selecionando esse plano) |

`aria-valuetext` = "{atual} de {max}" + ", no limite" quando for o caso.

### 4.5 `PaymentMethodCard` (novo; parte de baixo de `BillingDetailsCard`)

- h2 "Pagamento". Dois blocos separados por `border-t` (sem caixa dentro de caixa):
  1. "Cartão salvo" (h3 `text-sm font-semibold`, `data-testid="saved-card"`): com cartão → chip
     do cartão + `outline sm` "Trocar" + `ghost sm` "Remover" (só `savedCard`), e abaixo a nota
     `faLock` `text-xs` (só quando há cartão). Sem cartão → caixa `border border-dashed
     border-input rounded-md p-3` com `faCreditCard` muted + texto atual `noSavedCard`
     (Gratuito: "Nenhum cartão. Você pode salvar um ao assinar.").
  2. "Dados de cobrança" (`data-testid="payer-profile"`, em `mt-auto` para alinhar com o
     `UsageCard`): "{nome} · {doc mascarado}" (`truncate`) + `ghost sm` "Editar" (`faPen`).
- Modais de cartão e pagador: os mesmos de hoje (`CreditCardForm`, `PayerForm`). O estado
  `cardModal` sobe para `index.tsx` (ou um hook local `useCardChange` na pasta da página) porque
  `NextChargeCard` e `PaymentMethodCard` abrem o mesmo modal.

### 4.6 `OrderHistory` (mantido; apresentação nova)

- h2 "Histórico de pagamentos".
- `md+`: `Table` envolvida em `hidden md:block`, 5 colunas visíveis (Data · Descrição · Forma ·
  Valor · Situação) + coluna de ações com cabeçalho **`sr-only`** "Ações" e botão `outline sm`
  "Ver pagamento" só nas pendentes PIX/boleto. Data como `rowHeader` muted; descrição semibold;
  valor `numeric` semibold. `caption` `sr-only` (não repetir o h2 visualmente).
- `< md`: `<ul class="md:hidden" aria-label="Histórico de pagamentos">`; cada `li`
  (`border-b border-border px-5 py-4 last:border-0`): linha 1 descrição (semibold) × valor
  (direita, `tabular-nums`); linha 2 "{data} · {forma}" muted × badge; ação `w-full` quando houver.
  Mesmo padrão de `access-tokens.md` (só uma das duas fica visível; `display:none` tira a outra
  da árvore de acessibilidade).
- Vazio: círculo `size-14 bg-surface-2` com `faReceipt`, h3 "Nenhum pagamento ainda", texto
  "Quando você assinar um plano, cada cobrança aparece aqui com a forma de pagamento e a situação."
  (Passar como `empty` da `Table` e renderizar o mesmo bloco no lugar da lista.)
- "Carregar mais": rodapé `border-t p-4 md:px-6`, `outline sm`, `w-full md:w-auto`.
- Falha: `Alert danger` atual.

### 4.7 `CancelSubscriptionSection` (novo)

`section` **sem** `Card` de fundo (só `rounded-lg border border-border p-5 md:p-6`), última da
página, `md:flex md:items-center md:justify-between`: h2 `text-base font-semibold` "Cancelar
assinatura" + texto "Você continua no {plano} até o fim do período já pago. Depois a conta passa
para o Gratuito, sem apagar campanhas nem marcas." + `Button variant="outline"` com
`className="border-danger text-danger hover:bg-danger-subtle"` (mesmo tratamento do "Revogar" de
`access-tokens.md`) "Cancelar assinatura". Clique → o mesmo `useConfirm` `danger` de hoje.
Só para plano pago com `!cancelAtPeriodEnd`.

### 4.8 `ChangePlanModal` (substitui `ChangePlanSection` inline)

Volta ao que `pricing.md` §3.6 previa: `Modal size="lg"`, título "Trocar de plano", descrição
"Você está no {plano} ({preço}/mês)." Aberto pelos botões do hero, pelo link de uso e por
`?change={key}` (pré-seleciona; fechar remove o parâmetro, como hoje em `closeChange`).

1. `RadioGroup` (legend `sr-only` "Escolha o plano"), `grid gap-3 sm:grid-cols-2`, **os 4 planos**
   em ordem fixa; o atual `disabled` com badge `neutral` "Plano atual" (dá referência de
   comparação). Tile `Radio variant="card"`: nome (semibold), preço/mês `tabular-nums`, e uma linha
   de diferença em `text-muted-foreground` gerada dos limites — sugestão de helper
   `planShortLine(t, limits)` em `Components/billing/planFormat.ts`, ex.: "10 campanhas · 3 marcas
   · time", "Campanhas ilimitadas · 10 marcas · MCP".
2. Prévia (`rounded-lg bg-surface-2 p-4`, `aria-live="polite"`, `SkeletonText` ao carregar,
   `data-testid="change-preview"`):
   - Upgrade: `dl` "{novo} (mensal)" valor · "Crédito de {dias} dias do {atual}" `text-success`
     "−{crédito}" (só se > 0) · separador · **"Total hoje"** `text-lg font-bold` (valor em
     Fredoka). Abaixo: "Depois, {valor} todo mês a partir de {data}." + hint de valor mínimo.
   - Downgrade/Gratuito: texto atual + `Alert warning` de limites (sem mudança).
3. Rodapé do modal (`footer`): `outline` "Fechar" + `primary` "Continuar para o pagamento" /
   "Agendar mudança para o {plano}" (`flex-col-reverse` no celular, à direita em `sm+`).
   Erros e indisponibilidade de pagamento: mesmos `Alert`s, dentro do corpo.

Foco: ao abrir, Radix foca o primeiro tile habilitado (ou o pré-selecionado); ao fechar, volta
para o botão que abriu.

## 5. Acessibilidade

- Hierarquia: h1 (PageHeader) → h2 por bloco → h3 internos. O nome do plano é h2 com prefixo
  `sr-only`. O rótulo visual "Seu plano" é `aria-hidden` para não ler duas vezes.
- Estado nunca só por cor: badge com ícone + texto; tiles de uso com texto de situação; atraso
  com borda **e** rótulo "Cobrança em aberto" + badge.
- Contraste: textos sobre `*-subtle` usam a cor do tom (`text-warning` em `bg-warning-subtle`
  etc., pares já validados no tema); `text-accent-foreground` em `bg-accent-subtle`.
- Alvos de toque: todos os botões ≥ 44 px (`Button sm` já é `min-h-11`); links de texto ficam em
  linhas próprias.
- Movimento: só o pulse do `Skeleton` (já respeita `prefers-reduced-motion`); nada de animação
  na barra de uso.
- Cartão: "Visa •••• 4242" `aria-hidden` + `sr-only` "Visa terminado em 4242" (já existe).

## 6. Textos (pt) novos ou alterados

Chaves sob `billing.account` (en/es pelo `react-developer`, mesmo sentido):

| Chave | pt |
|---|---|
| `monthlyCycle` | cobrança mensal |
| `freePrice` | R$ 0 |
| `freeCycle` | sem cobrança |
| `planSrPrefix` | Seu plano: |
| `timeline.title` | O que acontece a seguir |
| `timeline.today` | Hoje |
| `timeline.todayPlan` | você está no {{plan}} |
| `timeline.renews` | Renova em {{date}} |
| `timeline.renewsCard` | {{amount}} no cartão {{card}}. |
| `timeline.renewsEmail` | A cobrança chega por e-mail antes do vencimento. |
| `timeline.daysLeft_one` / `_other` | Falta {{count}} dia. / Faltam {{count}} dias. |
| `timeline.scheduledText` | Até lá você continua no {{plan}}, com tudo liberado. |
| `timeline.undo` | Desfazer troca |
| `timeline.canceledTitle` | Volta ao Gratuito em {{date}} |
| `timeline.canceledText` | Nada é apagado. Acima dos limites do Gratuito, só fica bloqueado criar. |
| `timeline.overdueTitle` | Pague até {{date}} |
| `timeline.overdueText` | Depois dessa data a conta volta ao Gratuito. |
| `upgrade` | Fazer upgrade |
| `comparePlans` | Comparar planos |
| `upsell.title` | Precisa de mais espaço? |
| `upsell.lead` | No {{plan}}, por {{price}}/mês: |
| `upsell.note` | Pague com PIX, boleto ou cartão. Cancele quando quiser. |
| `upsell.cta` | Assinar o {{plan}} |
| `nextChargeOn` | em {{date}} |
| `openCharge` | Cobrança em aberto |
| `dueOn` | Venceu em {{date}} |
| `payUntil` | Pague até {{date}} |
| `firstChargeOf` | Primeira cobrança do {{plan}}. |
| `noMoreCharges` | O {{plan}} vale até {{date}}. Não há mais cobranças. |
| `sentByEmail.pix` / `.boleto` | O PIX também chega por e-mail. / O boleto também chega por e-mail. |
| `usage.ofMax` | de {{max}} |
| `usage.unlimitedLabel` | ilimitado |
| `usage.notIncludedLabel` | não incluído |
| `usage.remaining_one` / `_other` | Resta {{count}} / Restam {{count}} |
| `usage.unlimitedHint` | Sem limite no seu plano |
| `usage.availableFrom` | Disponível a partir do {{plan}} |
| `usage.raiseLimits` | Aumentar limites |
| `paymentTitle` | Pagamento |
| `changeCardShort` | Trocar |
| `noSavedCardFree` | Nenhum cartão. Você pode salvar um ao assinar. |
| `cancelSectionText` | Você continua no {{plan}} até o fim do período já pago. Depois a conta passa para o Gratuito, sem apagar campanhas nem marcas. |
| `billing.history.emptyTitle` | Nenhum pagamento ainda |
| `billing.history.emptyText` | Quando você assinar um plano, cada cobrança aparece aqui com a forma de pagamento e a situação. |
| `billing.change.subtitle` | Você está no {{plan}} ({{price}}). |
| `billing.change.currentBadge` | Plano atual |
| `billing.change.planMonthly` | {{plan}} (mensal) |
| `billing.change.creditLine` | Crédito de {{days}} dias do {{plan}} |
| `billing.change.totalToday` | Total hoje |
| `billing.change.thenMonthly` | Depois, {{next}} todo mês a partir de {{date}}. |

Deixam de ser usadas na página: `billing.account.billingTitle` ("Cobrança"),
`alerts.canceled*` e `alerts.scheduled*` (o texto passa para `timeline.*`; manter as chaves se
outra tela usar), `freeLine`, `renewsOn`/`validUntil` na linha de preço.

## 7. Mapeamento atual → novo

| Atual | Novo | Observação |
|---|---|---|
| `index.tsx` `PageContainer max-w-5xl` + `flex-col` | `max-w-6xl` + `grid lg:grid-cols-12` (§3) | esqueleto no mesmo grid |
| `StatusAlert` (5 casos) | `StatusAlert` (atraso, pendente, rebaixado) | cancelado/agendado → linha do tempo |
| `PlanSummaryCard` (cabeçalho + preço) | `PlanHeroCard` | + linha do tempo, + ações por estado |
| `PlanSummaryCard` → `UsageBar` | `UsageCard` + `UsageTile` | faixa ≥ 80 %, link "Disponível a partir do…"; `data-testid` mantido |
| `PlanSummaryCard` botão "Cancelar assinatura" | `CancelSubscriptionSection` | fim da página |
| `BillingDetailsCard` (próxima cobrança, forma) | `NextChargeCard` / `UpgradeCard` (Gratuito) | estado de atraso; sem "Trocar cartão" em PIX/boleto |
| `BillingDetailsCard` (cartão salvo, pagador, modais) | `PaymentMethodCard` | modal de cartão compartilhado com `NextChargeCard` |
| `ChangePlanSection` (inline) | `ChangePlanModal` (`Modal lg`) | 4 tiles com o atual desabilitado, linha de diferença, prévia em `dl`, ações no `footer` |
| `OrderHistory` (`Table` 6 col.) | `OrderHistory` (tabela `md+` / lista `< md`) | vazio ilustrado, cabeçalho de ações `sr-only` |
| `PaymentModal` | sem mudança | |
| `Components/billing/*` | reaproveitados: `PlanFeatureList`/`planFeatureItems`, `CardBrandIcon`, `CreditCardForm`, `PayerForm`, `planFormat`, `billingFormat`, `billingErrors`, `OrderPaymentView` | novo helper sugerido `planShortLine` |

Testes (`frontend/src/test/accountPlanPage.test.tsx`): manter os `data-testid` (`usage-*`,
`saved-card`, `payer-profile`, `change-preview`); os casos que procuram os alertas de cancelado e
de troca agendada passam a procurar o texto da linha do tempo, e os de "Trocar de plano" passam
a abrir um `dialog`.
