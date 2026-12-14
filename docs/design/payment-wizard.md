# Wizard de pagamento e páginas de ação (feature 018, T001)

Entrega do `ux-designer` para `specs/018-payment-wizard-dashboard` (contrato `contracts/ui-routes.md`).
**Sem token novo e sem `Modal`**: usa o `theme.css` atual e os componentes de `Components/ui/` e
`Components/billing/`. Mockup: [`mockups/payment-wizard.html`](./mockups/payment-wizard.html)
(quadros A–N). Base visual: [`pricing.md`](./pricing.md) §4 e [`account-plan.md`](./account-plan.md);
este documento **substitui** `pricing.md` §3.6 (`PlanChangeModal`), §3.7 (cancelar com modal) e o
checkout de 3 etapas de §4.1, e substitui `ChangePlanModal`, `ChangeCardModal` e `PaymentModal`.

Direção visual: **bento minimalista com leitura de extrato** (a mesma de `/account/plan`). Um
trilho de progresso no topo, um painel de passo à esquerda e o resumo do pedido à direita, sempre
visível. Fontes Fredoka (títulos) e Figtree (texto). Ícones FontAwesome. Nada de cor fora dos tokens.

## 1. Regra inegociável: nenhum modal

- Proibido neste fluxo: `Modal`, `ConfirmModal`, `useConfirm`/`ConfirmProvider`, `Dialog`/`Popover`
  sobrepostos, `window.confirm`, drawer. Confirmar é **um passo ou uma página**.
- Permitido: `Alert` em linha, `toast` do sonner (só para sucesso/erro rápido **depois** da ação, nunca
  como confirmação), `DropdownMenu` sem ação destrutiva.
- Cada passo e cada ação tem URL própria; o botão Voltar do navegador sempre funciona.
- Teste de regressão sugerido (Vitest): renderizar cada página e afirmar `queryByRole('dialog')` nulo.

## 2. Rotas e componentes

| Rota | Página (`Pages/`) | Passos |
|---|---|---|
| `/account/plan/checkout` | `AccountPlanCheckoutPage` | `plan` · `payer` · `method` · `payment` · `done` (query `plan`, `step`, `method`, `order`) |
| `/account/plan/change` | `AccountPlanChangePage` | `choose` · `confirm` (`?plan=`, `?plan=x&step=confirm`) |
| `/account/plan/card` | `AccountPlanCardPage` | `card` · `done` (`?step=card\|done`) |
| `/account/plan/payer` | `AccountPlanPayerPage` | página única (`?return=`) |
| `/account/plan/cancel` | `AccountPlanCancelPage` | página única de confirmação |

Todas: `RequireAuth`; `PageContainer variant="wide"` (max-w-6xl); `PageHeader` com `Breadcrumb`
(Painel › Meu plano › {página}); título `h1` com `tabIndex={-1}`; título do documento
"{página} | {site}". Link "Voltar para meu plano" (`Button variant="ghost" size="sm"` com `faArrowLeft`,
para `/account/plan`) dentro do `PageHeader.actions` (≥ sm) ou acima do título (< sm).

Componentes novos (`Components/billing/`):

| Componente | Props | Função |
|---|---|---|
| `CheckoutStepper` | `steps: {key,label}[]`, `current: number`, `completed: number` (qtd. concluída), `label: string` | trilho de progresso (§3) |
| `OrderSummary` | `plan`, `preview?`, `method?`, `order?`, `payer?`, `onEditPayer?` | cartão de resumo lateral (§4) |
| `WizardPanel` | `title`, `description?`, `children`, `footer` | `Card` do passo; `h2` recebe o foco (`tabIndex={-1}`) |
| `WizardActions` | `back?`, `next?`, `nextLabel`, `loading`, `nextDisabled` | rodapé de ações do passo (§5) |
| `PlanChoiceGrid` | `plans`, `current`, `scheduled`, `selected`, `onSelect` | grade de escolha de plano (§8) |

Reusados sem mudança de contrato: `PlanCard`, `PlanFeatureList`/`planFeatureItems`, `PayerForm`,
`CreditCardForm`, `SavedCardOption`, `CardBrandIcon`, `PixPanel`, `BoletoPanel`,
`OrderPaymentView` (QR/linha digitável + polling), `planFormat`, `billingFormat`, `billingErrors`.
Do `ui/`: `Card`, `Button`, `Alert`, `Badge`, `Radio` (`variant="card"`), `Checkbox`, `Field`,
`Input`, `Select`, `Skeleton`, `Spinner`, `PageContainer`/`PageHeader`, `Breadcrumb`.

## 3. `CheckoutStepper`

```
<nav aria-label="Etapas do pagamento">
  <p class="sm:hidden text-sm font-semibold">Passo 2 de 5 · Dados do pagador</p>      (só < sm)
  <div class="sm:hidden h-1.5 rounded-full bg-muted" aria-hidden><div class="h-full rounded-full bg-primary" style="width:40%"/></div>
  <ol class="hidden sm:flex items-center gap-2"> … 5 <li> …
```

- `<li>` (≥ sm): `flex flex-1 items-center gap-2`; círculo `size-8 rounded-full text-sm font-semibold
  tabular-nums grid place-items-center` + rótulo `text-sm font-semibold`. Entre `sm` e `lg` só o rótulo do passo
  atual aparece (`hidden sm:inline` no atual, `hidden lg:inline` nos demais); a partir de `lg` todos aparecem.
  Conector entre passos: `h-0.5 flex-1 rounded-full`, `bg-primary` se o passo à esquerda está concluído, senão `bg-border`.
- Estados do círculo:
  | Estado | Classes | Conteúdo |
  |---|---|---|
  | concluído | `bg-primary text-primary-foreground` | `faCheck` (`aria-hidden`) |
  | atual | `bg-primary text-primary-foreground ring-2 ring-ring ring-offset-2 ring-offset-background` | número |
  | futuro | `bg-muted text-muted-foreground` | número |
- Atual: `aria-current="step"` no `<li>`. Rótulo de cada `<li>` completo para leitor de tela:
  `<span class="sr-only">Passo {n} de 5: </span>` + rótulo + (`sr-only`: ", concluído"). Status **nunca só
  por cor**: concluído tem check, atual tem número + anel + rótulo em `text-foreground`, futuro tem rótulo `text-muted-foreground`.
- Passos concluídos **não são links** (o estado vive na URL e a guarda `resolveStep` decide): voltar é
  pelo botão "Voltar" ou pelo botão do navegador.
- Rótulos (5 passos): Plano · Pagador · Forma · Pagamento · Conclusão.
- Pedido pendente (`?order=` sem `plan`): passos 1–3 concluídos, 4 atual.
- Foco: a cada mudança de `step`, o `h2` do `WizardPanel` recebe `focus()`; `aria-live="polite"` num
  `<p class="sr-only">` anuncia "Passo 3 de 5: Forma de pagamento".

## 4. Layout e `OrderSummary`

```
PageContainer wide
 ├ PageHeader (Breadcrumb, h1 "Assinar o Business", actions: Voltar para meu plano)
 ├ CheckoutStepper
 └ div.grid.gap-6.lg:grid-cols-[minmax(0,1fr)_22rem].items-start
     ├ OrderSummary  (DOM 1º; lg:col-start-2 lg:row-start-1 lg:sticky lg:top-24)
     └ WizardPanel   (lg:col-start-1 lg:row-start-1)
```

- `< lg`: o resumo vem **antes** do painel e **colapsado em linha**: `Card p-4` com plano + total
  numa linha (`flex justify-between`) e `<details>` nativo "Ver detalhes" (não é modal). Em ≥ lg fica
  aberto, `sticky` (permitido: não é `fixed`).
- Conteúdo: `Card p-5`. `h2` "Resumo do pedido" (`text-sm font-semibold uppercase tracking-wide text-muted-foreground`),
  nome do plano `font-display text-xl font-semibold` + `Badge neutral` "Mensal"; `dl` com linhas
  `flex justify-between text-sm`: "Preço do plano" · (troca para cima) "Crédito do plano atual" em
  `text-success` com sinal "−" · separador `border-t border-border` · **"Total hoje"** `font-display text-3xl font-bold tabular-nums`
  · linha `text-sm text-muted-foreground` "Próxima cobrança: R$ 99,90 em 08/01/2027".
  Após o passo 3: linha "Forma de pagamento: Visa •••• 4242 / PIX / Boleto". Após o passo 2: "Pagador: Maria Souza".
- Rodapé `text-xs text-muted-foreground` com `faLock`: texto de segurança (§12 `billing.wizard.summary.secure`).
  **Nunca** o nome do provedor.
- Skeleton enquanto `previewLoading`: 3 linhas `Skeleton h-4`, total `Skeleton h-9 w-32`. Erro do preview:
  `Alert danger` dentro do painel com "Tentar de novo" (`Button outline sm`).
- Preview via `GET api/Billing/plan/preview`. Valor 0 (crédito cobre tudo) → total "R$ 0,00" e o passo
  `method` é pulado conforme regra de negócio da API; não inventar regra no front.

## 5. `WizardActions` (rodapé de cada passo)

`div class="mt-6 flex flex-col-reverse gap-3 border-t border-border pt-6 sm:flex-row sm:items-center sm:justify-between"`.
- Esquerda: `Button variant="ghost"` com `faArrowLeft` "Voltar" (omitido no passo 1 e no `done`).
- Direita: `Button variant="primary" size="lg"` com `faArrowRight` "Continuar"; `fullWidth` abaixo de `sm`.
- Carregando: `loading` (Spinner interno, rótulo mantido), ambos desabilitados.
- O DOM coloca "Continuar" depois de "Voltar"; `flex-col-reverse` mostra "Continuar" em cima no celular.
- Alvo de toque ≥ 44 px (`min-h-11`); o botão `lg` já cumpre.
- Enter no formulário aciona "Continuar".

## 6. Passos do wizard (`/account/plan/checkout`)

Guarda `resolveStep(params, subscription, order)`: o passo pedido só vale se os anteriores estão
satisfeitos; senão `replace` para o primeiro pendente. Pedido pago → `done`; pedido expirado/cancelado → `method` sem `order`.

### 6.1 Passo 1 · `plan` — "Confira seu plano"

`WizardPanel` título "Confira seu plano", descrição "Você vai assinar o plano abaixo."
- `Card variant` interno (`rounded-lg bg-surface-2 p-5`): ícone/medalha do plano, nome `font-display text-2xl`, preço
  `R$ 99,90` + "/mês", `p text-sm text-muted-foreground` `planShortLine`, `PlanFeatureList` (todos os itens).
- Se for troca (upgrade): `Alert info` "Você está no Basic. Descontamos o que já pagou deste ciclo: crédito de R$ 29,95."
- Link `m-link` "Trocar plano" → `/account/plan/change?plan={plan}`.
- `plan` inválido, igual ao atual ou `free` → `navigate('/account/plan', { replace: true })`.
- Ação: Continuar → `payer`.

### 6.2 Passo 2 · `payer` — "Quem está pagando"

- Sem perfil: `PayerForm` completo (nome, e-mail, CPF/CNPJ, CEP, número, celular) com `FieldError` inline.
- Com perfil válido: resumo `dl` (nome, documento mascarado `***.456.789-**`, e-mail) + `Button ghost sm` "Editar"
  que **troca o resumo pelo `PayerForm` na própria página** (estado local `editing`), sem modal.
  "Cancelar edição" `ghost sm` volta ao resumo sem salvar.
- Continuar: salva o perfil (`PUT api/Billing/profile`) e vai a `method`. Erro `400` por campo: `FieldError`
  + foco no primeiro campo inválido. Foco permanece no passo.

### 6.3 Passo 3 · `method` — "Como você quer pagar"

`fieldset` + `legend` visível "Forma de pagamento"; `RadioGroup` de `Radio variant="card"`
(`grid gap-3 sm:grid-cols-2`), ícone `size-6` e `hint`:
1. (se houver) "Visa •••• 4242" `faCreditCard` + `CardBrandIcon`, hint "Cartão salvo", pré-selecionado.
2. "Cartão de crédito", `faCreditCard`, hint "Pague agora, em até 1 vez".
3. "PIX", `faPix` (brands), hint "Aprovação em instantes".
4. "Boleto", `faBarcode`, hint "Compensação em até 3 dias úteis".

- Continuar → `payment` com `method`. Sem seleção: `FieldError` "Escolha uma forma de pagamento." e foco no grupo.
- `payments.enabled=false` ou `503 payments_unavailable`: tiles `disabled`, `Alert warning` e a única ação
  é "Voltar para meu plano" (`Button outline`).
- Voltar → `payer`.

### 6.4 Passo 4 · `payment` — "Pagamento"

Varia por `method`; sempre mostra no topo uma linha de contexto `text-sm text-muted-foreground`
"{forma} · Total hoje R$ 99,90" com `m-link` "Trocar forma" (só **antes** de gerar cobrança; leva a `method`).

| `method` | Antes da cobrança | Depois |
|---|---|---|
| `credit_card` | `CreditCardForm` (campos locais, nunca em URL/Context/storage; limpos ao enviar e ao desmontar) + `Checkbox` "Salvar este cartão" **desmarcado**; botão `primary lg` "Pagar R$ 99,90" | em análise: `PaymentWaiting` (polling) → `done` |
| `saved_card` | texto "Vamos cobrar no Visa •••• 4242." + `m-link` "Usar outro cartão" (vai a `method`) + `primary lg` "Pagar R$ 99,90 com Visa •••• 4242" | idem |
| `pix` | `Button primary lg` "Gerar PIX" | `OrderPaymentView`: QR, copia e cola (`Button outline` "Copiar código" com `aria-live`), validade, `PaymentWaiting` |
| `boleto` | `Button primary lg` "Gerar boleto" | `OrderPaymentView`: linha digitável + copiar + `Button outline` "Baixar boleto" (`orders/{id}/boleto.pdf`), vencimento, `PaymentWaiting` |

- Ao gerar a cobrança, `order={id}` entra na URL (`replace`). Recarregar reabre a mesma cobrança, sem duplicar (FR-005).
- Depois de gerada: **sem "Voltar"** e sem "Trocar forma". Aparece `Button variant="ghost"` "Cancelar cobrança"
  que leva à **sub-visão de confirmação na própria página**: o conteúdo do painel é trocado por
  `Alert warning` "Cancelar esta cobrança?" + texto "O código/boleto deixa de valer. Você pode gerar outro a qualquer momento." +
  `Button danger` "Cancelar cobrança" e `Button outline` "Manter cobrança" (estado local `confirmingCancel`, foco no título).
  Confirmado: `POST orders/{id}/cancel` → `method` sem `order`, toast `success`. Não é modal.
- `PaymentWaiting` (como `pricing.md` §4.9): `role="status" aria-live="polite"`, `rounded-lg bg-info-subtle p-4`,
  Spinner + texto; polling 3 s por até 30 min; timeout → `Alert info` + botão "Ir para meu plano".
- Pago detectado: `navigate('?step=done', {replace:true})`, toast `success`.
- Erros: `402 payment_refused` → `Alert danger` no topo do painel (foco nele) "Pagamento recusado…", campos limpos;
  com `saved_card`, volta para `credit_card`. `400 saved_card_unavailable` → `Alert info` + `credit_card`.
  `409 subscription_pending` → `Alert info` com link "Ver cobrança pendente" (`?order=`). Rede → toast `danger`, botão volta.
- Cartão novo salvo ou não: nunca registrar número/CVV em log.

### 6.5 Passo 5 · `done` — "Pagamento confirmado"

`Card` centrado (sem rótulo de passo no botão Voltar): círculo `size-16 rounded-full bg-success-subtle`,
`faCircleCheck text-success text-3xl`, `h2` (foco) "Pagamento confirmado", texto "Sua conta agora está no {plano}.",
`dl` "Próxima renovação {data}" e "Valor R$ 99,90", `PlanFeatureList` só com os itens novos, botões
`primary` "Ir para o painel" (`/campaigns`) e `outline` "Ver meu plano" (`/account/plan`). Toast `success` uma vez.
Recarregar `done` sem pedido pago → guarda leva a `plan`.

## 7. `/account/plan/payer` (dados do pagador)

`WizardPanel` "Dados de cobrança" com `PayerForm` e `WizardActions` (Voltar = `return`/plano; "Salvar dados").
Ao salvar: `navigate(return ?? '/account/plan')` + toast `success`. Sem cartão nem plano no resumo lateral:
layout de coluna única `max-w-2xl`.

## 8. `/account/plan/change` (troca de plano)

Passo `choose` (sem `step`): `PlanChoiceGrid` `grid gap-4 sm:grid-cols-2 xl:grid-cols-4`, uma `Radio variant="card"`
por plano (Gratuito, Basic, Business, Enterprise): nome, preço/mês `tabular-nums`, `planShortLine`, e **linha de diferença**
em relação ao atual ("+ Equipe e MCP" / "− Marcas: 10 → 3"). O plano atual é marcado (`Badge primary` "Plano atual",
`aria-disabled`, selecionável apenas para "Desfazer mudança" quando há troca agendada).
`?plan=` pré-seleciona. Painel de prévia `dl` abaixo da grade (`aria-live="polite"`): "Hoje você paga", "A partir de {data}",
"Crédito".
- Ação: "Continuar". Plano maior → `/account/plan/checkout?plan=x`. Menor ou `free` → `?plan=x&step=confirm`.
- Passo `confirm` (downgrade/cancelamento para Free): `WizardPanel` "Confirmar troca para o {plano}":
  `Alert warning` "A troca vale em 08/01/2027. Até lá você continua no {atual}." + lista `ul` do que muda
  (`faXmark text-danger` perdido / `faCheck text-success` mantido) + `Alert info` "Nada é apagado. Acima dos
  limites do novo plano só fica bloqueado criar." Botões: `Button primary lg` "Confirmar troca" (`PUT api/Billing/plan`)
  e `Button ghost` "Voltar". Sucesso: `/account/plan` + toast "Troca agendada para 08/01/2027".
- Plano atual com troca agendada: `Alert info` no topo "Troca para o Basic agendada para 08/01/2027" + `Button outline`
  "Desfazer mudança" (executa `PUT plan` com o plano atual; sem confirmação, é reversível) → `/account/plan` + toast.

## 9. `/account/plan/card` (troca de cartão)

Wizard de 2 passos com `CheckoutStepper` (`Cartão` · `Concluído`), coluna única `max-w-2xl`:
1. `card`: `CreditCardForm` + dados do titular; sem `Checkbox` de salvar (trocar **é** salvar); texto
   "Este cartão vai substituir o Visa •••• 4242 e será usado nas próximas cobranças." Botão `primary lg` "Salvar cartão"
   (`PUT api/Billing/subscription/card`). `402`/`400`: `Alert danger` no topo, campos limpos.
2. `done`: `Card` de sucesso "Cartão atualizado", "Agora você paga com Mastercard •••• 1111." + `primary` "Voltar para meu plano".
   Ao carregar `done` (ou clicar), vai a `/account/plan` com toast `success`. Sem assinatura/sem cartão suportado → `Alert info` + link.

## 10. `/account/plan/cancel` (cancelar assinatura)

Página única, `max-w-2xl`, `WizardPanel` "Cancelar assinatura do {plano}":
- `Alert warning` "Seu {plano} continua ativo até 08/01/2027. Depois a conta volta ao Gratuito e não há novas cobranças."
- Duas colunas (`grid gap-4 sm:grid-cols-2`): "O que você perde" (`faXmark text-danger`) e "O que fica" (`faCheck text-success`),
  vindos de `planFeatureItems` (atual × Free). Marcas/campanhas acima do limite Free: "Nada é apagado; só fica bloqueado criar."
- Ações: `Button variant="primary" size="lg"` "Manter meu plano" (volta a `/account/plan`, ação segura em destaque)
  e `Button variant="danger"` "Cancelar assinatura" (`DELETE api/Billing/subscription`). Sucesso: `/account/plan` + toast
  "Assinatura cancelada. Vale até 08/01/2027."
- Plano já cancelado/Free: redireciona a `/account/plan` (`replace`).

## 11. Estados transversais e acessibilidade

| Estado | Tratamento |
|---|---|
| Carregando assinatura/preview | `Skeleton` no mesmo grid; `aria-busy="true"` no painel |
| Erro de carga | `Alert danger` + "Tentar de novo"; link "Voltar para meu plano" |
| Sessão expirada (401) | `apiHelpers` leva ao login; ao voltar, retoma a URL com o estado |
| `EMAIL_NOT_CONFIRMED` | tratado por `RequireAuth` |
| `prefers-reduced-motion` | sem animação de transição entre passos; barra/spinner sem `transition` |
| Teclado | ordem: breadcrumb → título → stepper (não focável) → painel → ações → resumo; foco visível `outline-2 outline-ring` |
| Contraste | só pares do `tokens.md` §5 (texto `foreground`/`muted-foreground` sobre `surface`/`surface-2`/`background`) |
| Responsivo | 375 px sem rolagem horizontal; alvos ≥ 44 px; resumo colapsado em linha < lg |
| Copiar PIX/boleto | `aria-live="polite"` "Código copiado" |
| Anúncio de passo | `aria-live` em `sr-only` (§3) |

## 12. Textos (chaves `billing.wizard.*`, pt / en / es)

| Chave | pt | en | es |
|---|---|---|---|
| `title.checkout` | Assinar o {{plan}} | Subscribe to {{plan}} | Suscribirse a {{plan}} |
| `back.plan` | Voltar para meu plano | Back to my plan | Volver a mi plan |
| `steps.label` | Etapas do pagamento | Payment steps | Pasos del pago |
| `steps.plan` | Plano | Plan | Plan |
| `steps.payer` | Pagador | Payer | Pagador |
| `steps.method` | Forma | Method | Forma |
| `steps.payment` | Pagamento | Payment | Pago |
| `steps.done` | Conclusão | Done | Conclusión |
| `steps.mobile` | Passo {{n}} de {{total}} · {{label}} | Step {{n}} of {{total}} · {{label}} | Paso {{n}} de {{total}} · {{label}} |
| `steps.completed` | , concluído | , completed | , completado |
| `summary.title` | Resumo do pedido | Order summary | Resumen del pedido |
| `summary.monthly` | Mensal | Monthly | Mensual |
| `summary.price` | Preço do plano | Plan price | Precio del plan |
| `summary.credit` | Crédito do plano atual | Credit from current plan | Crédito del plan actual |
| `summary.total` | Total hoje | Total today | Total hoy |
| `summary.next` | Próxima cobrança: {{amount}} em {{date}} | Next charge: {{amount}} on {{date}} | Próximo cobro: {{amount}} el {{date}} |
| `summary.method` | Forma de pagamento | Payment method | Forma de pago |
| `summary.payer` | Pagador | Payer | Pagador |
| `summary.details` | Ver detalhes | Show details | Ver detalles |
| `summary.secure` | Pagamento no próprio Viralt, processado por instituição de pagamento parceira com certificação PCI-DSS. | Payment happens on Viralt, processed by a partner payment institution with PCI-DSS certification. | El pago se hace en Viralt, procesado por una institución de pagos aliada con certificación PCI-DSS. |
| `actions.back` | Voltar | Back | Volver |
| `actions.next` | Continuar | Continue | Continuar |
| `plan.title` | Confira seu plano | Review your plan | Revisa tu plan |
| `plan.desc` | Você vai assinar o plano abaixo. | You are about to subscribe to the plan below. | Vas a suscribirte al plan de abajo. |
| `plan.perMonth` | /mês | /month | /mes |
| `plan.credit` | Você está no {{current}}. Descontamos o que já pagou neste ciclo: crédito de {{amount}}. | You are on {{current}}. We deduct what you already paid this cycle: {{amount}} credit. | Estás en {{current}}. Descontamos lo que ya pagaste este ciclo: crédito de {{amount}}. |
| `plan.change` | Trocar plano | Change plan | Cambiar plan |
| `payer.title` | Quem está pagando | Who is paying | Quién paga |
| `payer.desc` | Usamos estes dados na cobrança. | We use these details on the charge. | Usamos estos datos en el cobro. |
| `payer.edit` | Editar | Edit | Editar |
| `payer.cancelEdit` | Cancelar edição | Cancel editing | Cancelar edición |
| `method.title` | Como você quer pagar | How do you want to pay | Cómo quieres pagar |
| `method.legend` | Forma de pagamento | Payment method | Forma de pago |
| `method.saved` | Cartão salvo | Saved card | Tarjeta guardada |
| `method.card` | Cartão de crédito | Credit card | Tarjeta de crédito |
| `method.cardHint` | Pague agora | Pay now | Paga ahora |
| `method.pix` | PIX | PIX | PIX |
| `method.pixHint` | Aprovação em instantes | Approved within seconds | Aprobación en segundos |
| `method.boleto` | Boleto | Bank slip (boleto) | Boleto bancario |
| `method.boletoHint` | Compensação em até 3 dias úteis | Clears in up to 3 business days | Acreditación en hasta 3 días hábiles |
| `method.required` | Escolha uma forma de pagamento. | Choose a payment method. | Elige una forma de pago. |
| `method.unavailable` | Pagamento indisponível no momento. Tente de novo mais tarde; seu plano atual continua igual. | Payment is unavailable right now. Try again later; your current plan stays the same. | Pago no disponible por ahora. Inténtalo más tarde; tu plan actual no cambia. |
| `payment.title` | Pagamento | Payment | Pago |
| `payment.context` | {{method}} · Total hoje {{amount}} | {{method}} · Total today {{amount}} | {{method}} · Total hoy {{amount}} |
| `payment.switch` | Trocar forma | Change method | Cambiar forma |
| `payment.charge` | Vamos cobrar no {{card}}. | We will charge your {{card}}. | Cobraremos a tu {{card}}. |
| `payment.otherCard` | Usar outro cartão | Use another card | Usar otra tarjeta |
| `payment.saveCard` | Salvar este cartão para as próximas compras | Save this card for future purchases | Guardar esta tarjeta para próximas compras |
| `payment.pay` | Pagar {{amount}} | Pay {{amount}} | Pagar {{amount}} |
| `payment.payWith` | Pagar {{amount}} com {{card}} | Pay {{amount}} with {{card}} | Pagar {{amount}} con {{card}} |
| `payment.genPix` | Gerar PIX | Generate PIX | Generar PIX |
| `payment.genBoleto` | Gerar boleto | Generate boleto | Generar boleto |
| `payment.waiting` | Aguardando a confirmação do pagamento… Esta página se atualiza sozinha. | Waiting for payment confirmation… This page updates by itself. | Esperando la confirmación del pago… Esta página se actualiza sola. |
| `payment.waitingHint` | Pode fechar esta página: o plano muda assim que o pagamento for confirmado e avisamos por e-mail. | You can close this page: your plan changes as soon as payment is confirmed and we will email you. | Puedes cerrar esta página: el plan cambia al confirmarse el pago y te avisamos por e-mail. |
| `payment.timeout` | Ainda não recebemos a confirmação. Você pode acompanhar em Plano e pagamentos. | We have not received the confirmation yet. You can follow it in Plan and payments. | Aún no recibimos la confirmación. Puedes seguirla en Plan y pagos. |
| `payment.cancelCharge` | Cancelar cobrança | Cancel charge | Cancelar cobro |
| `payment.cancelTitle` | Cancelar esta cobrança? | Cancel this charge? | ¿Cancelar este cobro? |
| `payment.cancelText` | O código ou boleto deixa de valer. Você pode gerar outro quando quiser. | The code or slip stops being valid. You can generate another anytime. | El código o boleto deja de valer. Puedes generar otro cuando quieras. |
| `payment.keepCharge` | Manter cobrança | Keep charge | Mantener cobro |
| `payment.cancelled` | Cobrança cancelada. | Charge cancelled. | Cobro cancelado. |
| `payment.refused` | Pagamento recusado. Confira os dados ou use outro cartão. | Payment refused. Check the details or use another card. | Pago rechazado. Revisa los datos o usa otra tarjeta. |
| `payment.savedGone` | O cartão salvo não está mais disponível. Use outro cartão. | The saved card is no longer available. Use another card. | La tarjeta guardada ya no está disponible. Usa otra tarjeta. |
| `payment.pending` | Você já tem uma cobrança pendente. | You already have a pending charge. | Ya tienes un cobro pendiente. |
| `payment.seePending` | Ver cobrança pendente | View pending charge | Ver cobro pendiente |
| `payment.network` | Não foi possível falar com o servidor. Tente de novo. | Could not reach the server. Try again. | No se pudo contactar al servidor. Inténtalo de nuevo. |
| `done.title` | Pagamento confirmado | Payment confirmed | Pago confirmado |
| `done.text` | Sua conta agora está no {{plan}}. | Your account is now on {{plan}}. | Tu cuenta ahora está en {{plan}}. |
| `done.renews` | Próxima renovação | Next renewal | Próxima renovación |
| `done.amount` | Valor | Amount | Valor |
| `done.unlocked` | Agora liberado | Now unlocked | Ahora disponible |
| `done.dashboard` | Ir para o painel | Go to dashboard | Ir al panel |
| `done.plan` | Ver meu plano | View my plan | Ver mi plan |
| `change.title` | Trocar de plano | Change plan | Cambiar de plan |
| `change.current` | Plano atual | Current plan | Plan actual |
| `change.preview.today` | Hoje você paga | You pay today | Hoy pagas |
| `change.preview.from` | A partir de {{date}} | From {{date}} | Desde {{date}} |
| `change.scheduled` | Troca para o {{plan}} agendada para {{date}} | Switch to {{plan}} scheduled for {{date}} | Cambio a {{plan}} programado para {{date}} |
| `change.undo` | Desfazer mudança | Undo change | Deshacer cambio |
| `change.confirmTitle` | Confirmar troca para o {{plan}} | Confirm switch to {{plan}} | Confirmar cambio a {{plan}} |
| `change.confirmAlert` | A troca vale em {{date}}. Até lá você continua no {{current}}. | The switch takes effect on {{date}}. Until then you stay on {{current}}. | El cambio vale el {{date}}. Hasta entonces sigues en {{current}}. |
| `change.nothingDeleted` | Nada é apagado. Acima dos limites do novo plano, só fica bloqueado criar. | Nothing is deleted. Above the new plan's limits, only creating is blocked. | No se borra nada. Por encima de los límites del nuevo plan solo se bloquea crear. |
| `change.confirm` | Confirmar troca | Confirm switch | Confirmar cambio |
| `change.done` | Troca agendada para {{date}}. | Switch scheduled for {{date}}. | Cambio programado para {{date}}. |
| `card.title` | Trocar cartão | Change card | Cambiar tarjeta |
| `card.replaces` | Este cartão vai substituir o {{card}} e será usado nas próximas cobranças. | This card replaces {{card}} and is used for future charges. | Esta tarjeta reemplaza a {{card}} y se usará en los próximos cobros. |
| `card.save` | Salvar cartão | Save card | Guardar tarjeta |
| `card.doneTitle` | Cartão atualizado | Card updated | Tarjeta actualizada |
| `card.doneText` | Agora você paga com {{card}}. | You now pay with {{card}}. | Ahora pagas con {{card}}. |
| `steps.card` | Cartão | Card | Tarjeta |
| `payerPage.title` | Dados de cobrança | Billing details | Datos de cobro |
| `payerPage.save` | Salvar dados | Save details | Guardar datos |
| `payerPage.saved` | Dados de cobrança salvos. | Billing details saved. | Datos de cobro guardados. |
| `cancel.title` | Cancelar assinatura do {{plan}} | Cancel {{plan}} subscription | Cancelar suscripción de {{plan}} |
| `cancel.alert` | Seu {{plan}} continua ativo até {{date}}. Depois a conta volta ao Gratuito e não há novas cobranças. | Your {{plan}} stays active until {{date}}. Then the account returns to Free and there are no more charges. | Tu {{plan}} sigue activo hasta el {{date}}. Después la cuenta vuelve al plan Gratuito y no hay más cobros. |
| `cancel.lose` | O que você perde | What you lose | Lo que pierdes |
| `cancel.keep` | O que fica | What stays | Lo que se queda |
| `cancel.keepPlan` | Manter meu plano | Keep my plan | Mantener mi plan |
| `cancel.confirm` | Cancelar assinatura | Cancel subscription | Cancelar suscripción |
| `cancel.done` | Assinatura cancelada. Vale até {{date}}. | Subscription cancelled. Valid until {{date}}. | Suscripción cancelada. Vale hasta el {{date}}. |

Os componentes reaproveitados mantêm as chaves atuais de `billing.*`.

## 13. Mapa de implementação (para o `react-developer`)

| Antes | Depois |
|---|---|
| `AccountPlanPage/PaymentModal.tsx`, `ChangePlanModal.tsx`, `ChangeCardModal.tsx`, modal do pagador, `useConfirm` de cancelar | removidos; páginas da §2 |
| `?plan=` em `/account/plan` | `Navigate replace` para `/account/plan/change?plan=` |
| "Pagar"/"Ver cobrança" do histórico, alerta de pendência | `Link` para `/account/plan/checkout?order={id}` |
| Checkout de 3 etapas (`pricing.md` §4.1) | 5 passos desta spec |

Ordem sugerida: `CheckoutStepper` → `OrderSummary` → `WizardPanel`/`WizardActions` → páginas `plan`…`done` →
páginas de ação → remoção dos modais → testes (guarda `resolveStep`, `queryByRole('dialog')` nulo).
