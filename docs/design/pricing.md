# Planos, assinatura e pagamentos (feature 017, T001)

Especificação de design da feature `specs/017-asaas-plans` (US1–US4, FR-001..FR-019), seguindo
`contracts/ui.md`, `contracts/api-billing.md` e a skill `pagamento-asaas` (`references/frontend.md`).
Destino: `react-developer` (Tailwind 4 + tokens do `theme.css` + `frontend/src/Components/ui/`).
**Não é código React.** Mockup: [`mockups/pricing.html`](./mockups/pricing.html).

- **Sem token novo.** Só o `theme.css` vigente (`tokens.md`): neutros, papéis (`primary`,
  `secondary`, `accent`, `link`), estados (`success`, `warning`, `danger`, `info` + `*-subtle`) e as
  utilidades `brand-edge`, `shadow-pop`, `bg-brand-gradient`. Nenhum hex no `.tsx`.
- **Componentes existentes**: `PageContainer`/`PageHeader`, `Card*`, `Button`, `Badge`, `Alert`,
  `Field`/`FieldLabel`/`FieldHint`/`FieldError`, `Input`, `Checkbox`, `Radio`/`RadioGroup`, `Table`,
  `Modal`, `useConfirm`, `DropdownMenu`, `Skeleton`, `Spinner`, toasts `sonner`, FontAwesome.
- **Componentes novos** (em `Components/billing/`, nomes sem o provedor):
  `PlanCard` (§2.2), `PlanFeatureList` (§2.3), `UsageMeter` (§3.3), `SavedCardSummary` (§3.5),
  `PlanChangeModal` (§3.6), `PaymentHistory` (§3.8), `CheckoutStepper` (§4.1), `OrderSummary` (§4.2),
  `PaymentMethodPicker` (§4.4), `CreditCardForm` (§4.5), `PixPanel` (§4.7), `BoletoPanel` (§4.8),
  `PaymentWaiting` (§4.9), `PlanLimitNotice` (§5.1), `UsageCounter` (§5.2), `PaidPlanBadge` (§5.5).
- **Regra de ouro**: o nome do provedor de pagamento **nunca** aparece (texto, `alt`, `title`,
  classe, nome de arquivo, comentário, chave i18n). Ver textos neutros em §7.
- **Status: pronto para implementação** (sem etapa de aprovação).

---

## 1. Direção visual

**"Passe de temporada"**: cada plano é um passe com o que ele libera escrito por extenso. Mesma
linguagem da home (cartões `surface`, títulos Fredoka, texto Figtree) e do painel. Três sotaques:

1. **Destaque único**: só o plano recomendado (Business) usa `brand-edge` + `shadow-pop` + selo âmbar
   "Recomendado". Nenhum outro gradiente na página de planos.
2. **Inclui/não inclui em texto**: ✓ (`text-success`) e — (`text-muted-foreground`) são decorativos;
   o texto de cada linha diz o valor ("10 marcas", "Sem MCP"), e um prefixo `sr-only`
   ("Incluído:" / "Não incluído:") dá o estado ao leitor de tela. Nunca só cor ou ícone.
3. **Dinheiro em números tabulares**: todo valor em `tabular-nums`, formatado com
   `Intl.NumberFormat('pt-BR', { style: 'currency', currency: 'BRL' })` (en/es mantêm BRL).

Prioridades (`ui-ux-pro-max`): acessibilidade (rótulos, `aria-live` no polling, foco após cada etapa)
→ toque (≥ 44 px, tiles de forma de pagamento inteiros clicáveis) → confiança (resumo sempre visível,
valores e datas explícitos, nada de redirecionamento) → layout → cor → movimento (nenhuma animação
nova além do `Spinner`; tudo com `motion-safe:`).

---

## 2. Home — seção `#planos` (`PricingSection`)

Entre `Features` e `FinalCta`. Dados de `GET api/Billing/plans` (catálogo; `null` = ilimitado).
Enquanto carrega: 4 `SkeletonCard` na mesma grade. Erro de rede: esconde a seção inteira (a home não
pode quebrar).

### 2.1 Estrutura

```html
<section id="planos" aria-labelledby="plans-title" class="scroll-mt-20 border-t border-border">
  <div class="mx-auto w-full max-w-6xl px-4 py-16 sm:px-6 lg:px-8">
    <h2 id="plans-title" class="font-display text-3xl font-bold">Planos</h2>
    <p class="mt-2 max-w-prose text-lg text-muted-foreground">…subtítulo…</p>
    <ul role="list" class="mt-10 grid gap-6 md:grid-cols-2 lg:grid-cols-4"> <li>PlanCard</li> ×4 </ul>
    <p class="mt-6 text-sm text-muted-foreground">…nota de cobrança…</p>
  </div>
</section>
```

- Grade: 1 coluna < `md`, 2×2 em `md`, 4 colunas em `lg`. `items-stretch` (padrão) para os botões
  alinharem no rodapé (`mt-auto`). Ordem fixa: Gratuito, Basic, Business, Enterprise.
- No `lg`, o Business **não** muda de tamanho (sem `scale`): o destaque é só borda + sombra + selo,
  para não desalinhar a grade.
- `scroll-mt-20` compensa o cabeçalho `sticky` (h-16).

### 2.2 `PlanCard`

| Prop | Tipo | Nota |
|---|---|---|
| `plan` | `PlanInfo` | `key`, `name`, `price`, `highlight`, `limits` |
| `state` | `'visitor' \| 'current' \| 'upgrade' \| 'downgrade' \| 'unavailable'` | calculado na seção |
| `headingLevel` | `3` | `h3` com o nome |

Classes:

- Base: `flex h-full flex-col rounded-lg border border-border bg-surface p-6`.
- Recomendado (`highlight`): `brand-edge shadow-pop rounded-lg p-6` (sem `border`), selo
  `Badge variant="points"` "Recomendado" ao lado do nome (`flex items-center justify-between gap-2`).
- Plano atual (logado): `ring-2 ring-secondary ring-offset-2 ring-offset-background` +
  `Badge variant="info"` "Seu plano" no lugar do selo (o "Recomendado" some se for o atual).
- Nome: `font-display text-xl font-semibold`. Frase curta abaixo (`text-sm text-muted-foreground`,
  2 linhas no máx.): ver i18n `plans.tagline.{key}`.
- Preço: `<p class="mt-4 font-display text-4xl font-bold tabular-nums">R$ 99,90<span
  class="text-base font-normal text-muted-foreground">/mês</span></p>`; leitor de tela lê
  "R$ 99,90 por mês" (`/mês` com `aria-hidden` + `sr-only` "por mês"). Gratuito: "R$ 0" + "para
  sempre" no lugar de "/mês".
- Divisor `my-5 h-px bg-border` e então `PlanFeatureList`.
- Rodapé `mt-auto pt-6` com a ação (§2.4).

### 2.3 `PlanFeatureList` (mesma ordem em todos os cartões)

`<ul class="flex flex-col gap-3 text-sm">`, cada `<li class="flex gap-2.5">`:
ícone `size-5 shrink-0` + texto. Incluído: `faCheck text-success`; não incluído: `faMinus
text-muted-foreground` e texto `text-muted-foreground`. Prefixo `sr-only` "Incluído:" / "Não incluído:".

| # | Item | Gratuito | Basic | Business | Enterprise |
|---|---|---|---|---|---|
| 1 | Campanhas | ✓ 1 campanha | ✓ 10 campanhas | ✓ Campanhas ilimitadas | ✓ Campanhas ilimitadas |
| 2 | Marcas | ✓ 1 marca | ✓ 3 marcas | ✓ 10 marcas | ✓ Marcas ilimitadas |
| 3 | Time | — Sem time (só você) | ✓ Time ilimitado | ✓ Time ilimitado | ✓ Time ilimitado |
| 4 | Redes sociais | ✓ Redes sociais: só "visitar" | ✓ Todas as ações de redes sociais | ✓ idem | ✓ idem |
| 5 | MCP | — Sem MCP | — Sem MCP | ✓ MCP para assistentes de IA | ✓ idem |
| 6 | Selo | — Selo "Feito com Viralt" nas páginas | ✓ Sem o selo "Feito com Viralt" | ✓ idem | ✓ idem |

- Item 4 no Gratuito é ✓ com o qualificador (é parcial, não ausente). Sem tooltip (ruim no toque):
  o texto já explica e o detalhe fica na nota abaixo da grade (§2.5).
- Os textos vêm dos `limits` (`null` → "ilimitadas"; número → plural via i18next `count`).

### 2.4 Ação por estado (`Button` `fullWidth size="lg"`)

| Estado | Gratuito | Plano pago |
|---|---|---|
| Visitante | `outline` "Começar grátis" → `/account/new-account` | Business: `primary` "Assinar o Business"; demais: `outline` "Assinar o {plano}" → `/account/new-account?returnUrl=/account/plan/checkout?plan={key}` (o cadastro tem "Já tenho conta" que preserva o `returnUrl`) |
| Logado, plano acima do atual | — | `primary` (Business) / `outline` "Fazer upgrade" → `/account/plan/checkout?plan={key}` |
| Logado, plano abaixo do atual | sem botão; texto `text-sm text-muted-foreground` "Para voltar ao Gratuito, cancele em Plano e pagamentos." | `outline` "Mudar para o {plano}" → `/account/plan?change={key}` (abre §3.6) |
| Plano atual | caixa estática (não é botão) `flex min-h-11 items-center justify-center gap-2 rounded-md bg-surface-2 font-semibold` com `faCircleCheck text-success` "Seu plano atual" | idem |
| `payments.enabled = false` | inalterado | `Button disabled` + `aria-describedby` → `<p class="mt-2 text-center text-sm text-muted-foreground">Pagamento indisponível no momento</p>` |

- `returnUrl` é validado na tela de destino (lista fechada de prefixos internos; nunca URL absoluta).
- Membro de time sem plano próprio vê os cartões como qualquer logado no Gratuito.

### 2.5 Nota abaixo da grade

"Cobrança mensal por PIX, boleto ou cartão de crédito, sem sair do Viralt. Cancele quando quiser: o
plano vale até o fim do período pago. No Gratuito, as tarefas de redes sociais usam só "visitar"
(no Instagram, "Visitar perfil")."

### 2.6 Cabeçalho público

- Link "Planos" no `nav` principal (desktop) e no menu móvel, mesmo estilo dos irmãos
  (`inline-flex min-h-11 items-center px-3 text-sm font-medium text-muted-foreground
  hover:text-foreground`). Na home: âncora `#planos` (rolagem suave só com `motion-safe`); fora da
  home: `/#planos`. O antigo "Preços" do mockup da home passa a ser "Planos" (também no rodapé).

---

## 3. `/account/plan` — Plano e pagamentos

> **Layout revisado:** a estrutura, a grade e a apresentação desta página estão em
> [`account-plan.md`](./account-plan.md) (mockup [`mockups/account-plan.html`](./mockups/account-plan.html)),
> que substitui §3.1 e o visual de §3.2–§3.8. As regras, textos de erro e chamadas abaixo continuam valendo.

Rota em `RequireAuth`. Título: `Plano e pagamentos | {site}`. `PageContainer` (`default`) +
`py-6 lg:py-8`. Dados: `GET api/Billing/subscription`, `saved-card`, `profile`, `orders`.

### 3.1 Estrutura

```
PageHeader "Plano e pagamentos" · descrição "Seu plano, a próxima cobrança e o histórico."
[Alerta de situação §3.2 — no máximo um]
grid gap-6 lg:grid-cols-[minmax(0,2fr)_minmax(0,1fr)]
 ├ Card "Seu plano" §3.3 (uso × limites + ações)
 └ coluna: Card "Cobrança" §3.4 · Card "Cartão salvo" §3.5 · Card "Dados de cobrança" §3.5.1
Card "Histórico de pagamentos" §3.8 (largura total)
Card "Times de que você participa" §3.9 (só se houver memberships)
```

Ordem do DOM = ordem visual (sem `order`). Carregando: `SkeletonCard` por bloco.

### 3.2 Alerta de situação (prioridade de cima para baixo; mostrar só o primeiro que vale)

| Situação | `Alert` | Texto | Ação |
|---|---|---|---|
| Pagamento em atraso (`status = overdue`) | `danger` | **Pagamento em atraso.** Pague até {data limite} para continuar no {plano}. Depois disso a conta volta ao Gratuito, sem apagar nada. | `primary sm` "Pagar agora" → abre o pagamento pendente (§4.7/4.8 em `Modal`) |
| Voltou ao Gratuito por falta de pagamento | `warning` | **Sua conta voltou ao plano Gratuito em {data}.** Nada foi apagado; só fica bloqueado criar acima dos limites e o time está sem acesso. | `primary sm` "Ver planos" → `/#planos` ou foco em §3.6 |
| Primeiro pagamento pendente | `info` | **Aguardando o pagamento do {plano}.** O plano muda assim que o pagamento for confirmado. | `outline sm` "Ver pagamento" |
| Cancelada (`cancelAtPeriodEnd`) | `info` | **Assinatura cancelada.** O {plano} vale até {data}; depois a conta passa para o Gratuito. | `outline sm` "Manter assinatura"¹ |
| Troca agendada (`scheduledPlanKey`) | `info` | **Muda para o {novo} em {data}.** Até lá você continua no {atual}. | `outline sm` "Desfazer"¹ |

¹ "Manter"/"Desfazer" chamam `PUT api/Billing/plan { planKey: <atual> }`; se o backend não suportar,
o botão não é renderizado (confirmar com `dotnet-developer`).

### 3.3 Card "Seu plano"

- Topo: nome `font-display text-3xl font-bold` + `Badge` de situação: "Ativo" `success`,
  "Em atraso" `danger`, "Cancelado" `warning`, "Aguardando pagamento" `info`, Gratuito: nenhum.
  Linha abaixo `text-muted-foreground tabular-nums`: "R$ 99,90/mês · renova em 08/01/2027"
  (Gratuito: "Sem cobrança").
- **Uso × limite** (`<h3 class="text-sm font-semibold">Uso do plano</h3>` + `dl` em
  `grid gap-5 sm:grid-cols-2`):
  - `UsageMeter` para Campanhas e Marcas; Membros do time como `UsageMeter` só se houver limite,
    senão texto "4 membros · ilimitado"; no Gratuito: "Não incluído".
  - Recursos (lista `PlanFeatureList` compacta, itens 4–6): Redes sociais, MCP, Selo.
- **`UsageMeter`** (props `label`, `current`, `max: number | null`):
  - Linha 1: `<dt>` rótulo + `<dd class="tabular-nums">3 de 10</dd>` (ilimitado: "12 · ilimitado",
    sem barra).
  - Barra: `<div role="meter" aria-valuemin="0" aria-valuemax={max} aria-valuenow={current}
    aria-label="Campanhas: 3 de 10" class="h-2 overflow-hidden rounded-full bg-muted">` + preenchimento
    `h-full rounded-full` com largura `min(100, current/max*100)%`:
    `< 80%` `bg-secondary`; `≥ 80%` `bg-warning`; `≥ 100%` `bg-danger`.
  - No/acima do limite, texto obrigatório (não só cor): `Badge variant="warning"` "No limite" ou
    `danger` "Acima do limite" (downgrade: "14 de 10 · acima do limite. Nada foi apagado; criar
    novas fica bloqueado.").
- Ações (`CardFooter flex flex-wrap gap-3`, só dono): `secondary` "Trocar de plano" (abre §3.6);
  Gratuito: `primary` "Ver planos pagos" (mesmo modal). Plano pago ativo: `ghost` com texto
  `text-danger` "Cancelar assinatura" (§3.7).

### 3.4 Card "Cobrança" (só plano pago)

`dl` em linhas `flex justify-between gap-4 py-3 border-b border-border last:border-0`:

- **Próxima cobrança**: "R$ 99,90 em 08/01/2027" (`nextChargeAmount`, `nextDueDate`); cancelada:
  "Nenhuma (assinatura cancelada)".
- **Forma de pagamento**: "Cartão de crédito", "PIX" ou "Boleto". Para PIX/boleto, hint:
  "A cobrança aparece aqui e chega por e-mail antes do vencimento."

### 3.5 `SavedCardSummary` (Card "Cartão salvo")

- Com cartão: ícone de bandeira (`faCcVisa`, `faCcMastercard`, `faCcAmex`, `faCcDinersClub`,
  `faCcDiscover`, `faCcJcb`; desconhecida/Elo/Hipercard: `faCreditCard`), `aria-hidden`, `size-8`.
  Texto `font-semibold` "Visa •••• 4242" + `text-sm text-muted-foreground` "Salvo em 12/12/2026".
  Leitor de tela: "Visa terminado em 4242" (`sr-only`; os pontos ficam `aria-hidden`).
  Ações: `outline sm` "Trocar cartão" (Modal `md` com `CreditCardForm` §4.5 sem "Salvar" — a troca
  sempre salva; `PUT api/Billing/subscription/card`) e `ghost sm` "Remover".
- Remover: confirmação **no próprio cartão** (troca o rodapé por: texto "Remover o cartão salvo? As
  assinaturas já ativas continuam cobrando no cartão delas." + `danger sm` "Remover cartão" +
  `ghost sm` "Manter"); foco vai ao texto de confirmação.
- Sem cartão: "Nenhum cartão salvo. Você pode salvar um cartão ao pagar com cartão de crédito."
- Nota fixa `text-xs text-muted-foreground` com `faLock`: "Guardamos só uma referência segura do
  cartão, a bandeira e o final. O número e o código de segurança não ficam guardados."

#### 3.5.1 Card "Dados de cobrança"

Nome + CPF/CNPJ mascarado ("***.456.789-**") e `ghost sm` "Editar" (Modal `sm` com Nome e CPF ou
CNPJ). Se mudar o documento e houver cartão salvo: `Alert warning` dentro do modal "Ao trocar o
CPF/CNPJ, o cartão salvo é removido." Sem dados: "Pedimos nome e CPF/CNPJ no primeiro pagamento."

### 3.6 `PlanChangeModal` — "Trocar de plano"

`Modal size="lg"`, título "Trocar de plano". Aberto também por `?change={key}` (pré-seleciona).

1. `RadioGroup` "Escolha o plano" com 4 tiles (`grid gap-3 sm:grid-cols-2`): tile = `label` inteiro
   clicável `flex min-h-16 items-start gap-3 rounded-lg border border-input p-4
   has-[:checked]:border-primary has-[:checked]:bg-primary-subtle` + nome, preço/mês e 1 linha de
   diferença ("Até 10 marcas · MCP"). O atual vem `disabled` com "Plano atual".
2. Prévia (`GET api/Billing/plan/preview?planKey=`, `aria-live="polite"`, `Skeleton` durante a
   carga) num bloco `rounded-lg bg-surface-2 p-4`:
   - **Upgrade**: tabela simples `dl` — "Enterprise (mensal)" R$ 199,90 · "Crédito de 18 dias do
     Business" −R$ 59,94 · separador · **"Total hoje" R$ 139,96** (`text-lg font-bold`). Abaixo: "Depois,
     R$ 199,90 todo mês a partir de 08/01/2027." Se `minimumApplied`: hint "Aplicamos o valor mínimo
     de cobrança." Botão `primary` "Continuar para o pagamento" → `/account/plan/checkout?plan=…`.
   - **Downgrade/Gratuito**: "Sem cobrança agora. Você continua no {atual} até {data} e depois passa
     para o {novo} (R$ 49,90/mês)." Se o uso passa do novo limite: `Alert warning` "Você tem 14
     campanhas e o Basic permite 10. Nada é apagado, mas criar novas fica bloqueado até ficar abaixo do
     limite." (uma linha por limite excedido; time no Gratuito: "Seus 4 membros perdem o acesso
     enquanto a conta estiver no Gratuito; os vínculos ficam guardados."). Botão `primary` "Agendar
     mudança" (`PUT api/Billing/plan`); sucesso → toast + alerta §3.2.
   - `402 payment_required` (corrida): leva ao checkout do plano.

### 3.7 Cancelar assinatura

`useConfirm` variante `danger`: título "Cancelar a assinatura?"; corpo "Você continua no {plano} até
{data}. Depois disso a conta passa para o Gratuito: nada é apagado, mas criar acima dos limites fica
bloqueado, o time perde o acesso e o selo "Feito com Viralt" volta às páginas."; confirmar
"Cancelar assinatura"; cancelar "Manter plano". Sucesso: toast "Assinatura cancelada. O {plano} vale
até {data}." e alerta §3.2.

### 3.8 `PaymentHistory`

- `Table` (≥ `md`): Data · Descrição · Forma · Valor (à direita, `tabular-nums`) · Situação · Ações.
  Descrição por `kind`: "Contratação do Business", "Renovação do Business", "Upgrade para o
  Enterprise". Forma: "PIX", "Boleto", "Cartão •••• 4242".
- Situação (`Badge`): Paga `success` · Aguardando pagamento `info` · Recusada `danger` · Expirada
  `neutral` · Cancelada `neutral` · Estornada `warning` · Em revisão `warning`.
- Pendente de PIX/boleto: `outline sm` "Ver PIX"/"Ver boleto" (Modal com §4.7/§4.8 + polling) e
  `ghost sm` "Cancelar" (`POST …/cancel`; renovação não tem "Cancelar").
- `< md`: lista de cartões `divide-y` (descrição + badge na 1ª linha; data · forma · valor na 2ª;
  ações abaixo). Paginação: `outline` "Carregar mais" (`hasMore`). Vazio: "Nenhum pagamento ainda."

### 3.9 Card "Times de que você participa"

Para cada membership: nome do dono, `Badge neutral` com o plano do dono ("Plano Business") e, se
`suspended`: `Badge warning` "Acesso suspenso" + texto "O plano de {dono} não inclui time no
momento. Seu acesso volta quando ele assinar um plano pago." Membros nunca veem dados de pagamento
do dono (FR-015).

---

## 4. `/account/plan/checkout?plan={key}` — Checkout

Rota em `RequireAuth`. `plan` inválido, igual ao atual ou Gratuito → `navigate('/account/plan',
{ replace: true })`. Título: "Assinar o {plano} | {site}". `PageContainer` (`narrow`/`max-w-5xl`).

### 4.1 Layout e `CheckoutStepper`

```
grid gap-6 lg:grid-cols-[minmax(0,1fr)_22rem]
 ├ OrderSummary (DOM 1º; lg:col-start-2 lg:row-start-1)   ← sempre visível
 └ painel da etapa (lg:col-start-1 lg:row-start-1)
```

- Stepper: `<ol aria-label="Etapas do pagamento" class="flex gap-2">` com 3 passos: 1 Seus dados ·
  2 Pagamento · 3 Confirmação. Passo = círculo `size-8 rounded-full` (`bg-secondary
  text-secondary-foreground` atual/feito com `faCheck`; `bg-muted text-muted-foreground` futuro) +
  rótulo (`sr-only` < `sm`). Atual: `aria-current="step"`. A etapa "plano" da skill é pulada (vem
  na URL); "Seus dados" é pulada se o perfil já existe (mostra resumo editável na etapa 2).
- A cada troca de etapa: foco no `h2` da etapa (`tabIndex={-1}`), sem rolagem animada.

### 4.2 `OrderSummary`

`Card` com: nome do plano + "Mensal"; linhas `dl` "Preço do plano" R$ 99,90 · (upgrade) "Crédito
proporcional" −R$ 59,94 · separador · **"Total hoje"** `text-2xl font-display font-bold` · "Próxima
cobrança: R$ 199,90 em 08/01/2027". Rodapé `text-xs text-muted-foreground` com `faLock`: "Pagamento
no próprio Viralt. Pagamentos processados por instituição de pagamento parceira, com certificação
PCI-DSS." No `< lg` fica no topo, compacto (`p-4`).

### 4.3 Etapa 1 — "Seus dados"

`Field` "Nome completo" (`autocomplete="name"`) e "CPF ou CNPJ" (`inputMode="numeric"`, máscara
progressiva 000.000.000-00 / 00.000.000/0000-00, validação de dígitos local). Hint: "Usamos estes
dados só para emitir a cobrança." `primary` "Continuar". Erro de campo inline (`FieldError`).

### 4.4 Etapa 2 — `PaymentMethodPicker`

- Resumo do pagador (se pulou a etapa 1): "Maria Souza · CPF ***.456.789-**" + `ghost sm` "Alterar".
- `RadioGroup` "Forma de pagamento" (`legend` visível), tiles como §3.6 com ícone `size-6`:
  com cartão salvo, 1º tile "Visa •••• 4242" (pré-selecionado, hint "Cartão salvo"); depois
  "Cartão de crédito" (`faCreditCard`), "PIX" (`faPix` brands; hint "Aprovação em instantes"),
  "Boleto" (`faBarcode`; hint "Compensação em até 3 dias úteis"). `grid gap-3 sm:grid-cols-2`.
- `payments.enabled = false` / `503 payments_unavailable`: tiles `disabled` e, no lugar do
  formulário, `Alert warning` "**Pagamento indisponível no momento.** Tente de novo mais tarde; seu
  plano atual continua igual." + `outline sm` "Voltar para Plano e pagamentos".
- Abaixo dos tiles, o painel da forma escolhida (§4.5/§4.6) ou o botão "Gerar PIX"/"Gerar boleto".

### 4.5 `CreditCardForm` (regras de dados sensíveis da skill)

- Campos em `useState` local; limpos após envio (sucesso ou recusa) e ao desmontar. Nunca em
  Context, storage, URL ou log.
- `grid gap-4 sm:grid-cols-2`: "Número do cartão" (`cc-number`, `inputMode="numeric"`, grupos de 4,
  ícone da bandeira detectada à direita, `aria-hidden`; col-span-2) · "Nome impresso no cartão"
  (`cc-name`, col-span-2) · "Validade" MM/AA (`cc-exp`) · "Código de segurança" (`cc-csc`, hint
  "3 ou 4 dígitos no verso"). Bloco "Dados do titular": "CEP" (`postal-code`), "Número do endereço",
  "Celular" (`tel`); `Checkbox` "O titular é o mesmo pagador" (marcado) — desmarcado revela nome,
  e-mail e CPF/CNPJ do titular.
- `Checkbox` **desmarcado por padrão**: "Salvar este cartão para as próximas compras". Com cartão já
  salvo, hint: "Este cartão vai substituir o Visa •••• 4242 salvo."
- Botão `primary lg fullWidth` "Pagar R$ 99,90" (`loading` "Processando…", desabilitado no envio).

### 4.6 Cartão salvo selecionado

Sem formulário e sem CVV: texto "Vamos cobrar no Visa •••• 4242." + `link` "Usar outro cartão"
(seleciona o tile "Cartão de crédito") + `primary lg fullWidth` "Pagar R$ 99,90 com Visa •••• 4242".
`400 saved_card_unavailable` → recarrega o cartão salvo, seleciona "Cartão de crédito" e mostra
`Alert info` "O cartão salvo não está mais disponível. Use outro cartão."

### 4.7 `PixPanel` (etapa 3, PIX)

`Card` `flex flex-col items-center gap-4 text-center sm:flex-row sm:text-left`:

- QR: `<img>` base64 da API, `size-56 rounded-lg border border-border bg-surface p-2`
  (fundo branco sempre), `alt="QR Code do PIX de R$ 99,90"`.
- Valor `font-display text-3xl font-bold`, "Válido até 12/12/2026 às 23:59".
- "PIX copia e cola": `Textarea readOnly rows={3}` `font-mono text-xs break-all` com `label` + botão
  `secondary` "Copiar código PIX" (`faCopy`; após copiar vira "Copiado" com `faCheck` por 2 s +
  toast "Código PIX copiado.").
- Passos curtos `ol text-sm`: "Abra o app do seu banco → PIX → Pagar com QR Code ou copia e cola."
- Expirado (estado final `expired`): `Alert warning` "Este PIX expirou." + `primary sm` "Gerar novo
  PIX".

### 4.8 `BoletoPanel`

Linha digitável `font-mono text-sm tabular-nums break-all rounded-md bg-surface-2 p-3`
(`aria-label="Linha digitável"`) + `secondary` "Copiar linha digitável" · "Vencimento: 15/12/2026" ·
`outline` "Baixar boleto (PDF)" (`faFilePdf`; baixa `api/Billing/orders/{id}/boleto.pdf` com o token
— `fetch` + `blob`, nunca link externo) · hint "A compensação pode levar até 3 dias úteis. O plano
muda assim que o pagamento for confirmado."

### 4.9 `PaymentWaiting` (polling)

Abaixo do PIX/boleto (e sozinho para cartão em análise): bloco `role="status" aria-live="polite"
class="flex items-center gap-3 rounded-lg bg-info-subtle p-4"` com `Spinner sm` + "Aguardando a
confirmação do pagamento… Esta página se atualiza sozinha." e linha 2 `text-sm`: "Pode fechar esta
página: o plano muda assim que o pagamento for confirmado e avisamos por e-mail." `ghost sm`
"Cancelar este pagamento" (só contratação/upgrade).

- `GET api/Billing/orders/{id}/payment` a cada 3 s por até 30 min (para em estado final, ao
  desmontar ou com a aba oculta por muito tempo).
- Timeout: troca por `Alert info` "Ainda não recebemos a confirmação. Você pode acompanhar em Plano e
  pagamentos." + `outline sm` "Ir para Plano e pagamentos".

### 4.10 Sucesso

`Card` centrado: círculo `size-16 rounded-full bg-success-subtle` com `faCircleCheck text-success
text-3xl`, `h2` (foco) "Pagamento confirmado", "Sua conta agora está no Business." + lista curta do
que foi liberado (`PlanFeatureList` só com os itens novos) + `primary` "Ir para Plano e pagamentos"
e `outline` "Criar campanha". Toast `success` "Pagamento confirmado".

### 4.11 Erros

| Caso | Tratamento |
|---|---|
| `402 payment_refused` (cartão novo) | `Alert danger` no topo da etapa 2 (foco nele): "**Pagamento recusado.** Confira os dados ou use outro cartão." (mensagem da API); campos do cartão limpos |
| `402 payment_refused` (cartão salvo) | mesmo alerta + seleciona "Cartão de crédito" e abre o formulário |
| `503 payments_unavailable` | §4.4 |
| `400` de campo | `FieldError` inline + foco no 1º campo com erro |
| `403 INTERACTIVE_SESSION_REQUIRED` / `EMAIL_NOT_CONFIRMED` | toast com a mensagem da API (o `RequireAuth` já cobre o e-mail) |
| Rede | toast `danger` "Não foi possível falar com o servidor. Tente de novo." (o botão volta) |

---

## 5. Limites no painel

### 5.1 `PlanLimitNotice` e toast `PLAN_LIMIT_REACHED`

- Resposta 403 `PLAN_LIMIT_REACHED` em ação de botão/modal → `toast.warning(mensagem da API,
  { action: { label: "Ver planos", onClick: → /account/plan } })`.
- Aviso persistente na página (quando o limite já é conhecido): `Alert variant="warning"` com título
  por `limit` e `action` `Button size="sm" variant="primary"` "Ver planos" → `/account/plan`.

| `limit` | Título | Texto (usar `mensagem` da API quando houver) |
|---|---|---|
| `campaigns` | Limite de campanhas | Seu plano permite {max} campanha(s). Faça upgrade para criar mais. |
| `brands` | Limite de marcas | Seu plano permite {max} marca(s). Faça upgrade para criar mais. |
| `team` | Time não incluído | O plano Gratuito não inclui time. Assine um plano pago para convidar pessoas. |
| `mcp` | MCP não incluído | O MCP está disponível nos planos Business e Enterprise. |
| `social` | Ação de rede social não incluída | No plano Gratuito, use apenas "Visitar perfil" no Instagram. As demais ações estão nos planos pagos. |

### 5.2 `UsageCounter` em `/campaigns` e `/brands`

- No `PageHeader`, antes de "Nova campanha"/"Nova marca": `Badge` `neutral` "1 de 1" com
  `aria-label="1 de 1 campanhas do seu plano"`; no limite: `variant="warning"`; ilimitado: não exibe.
- No limite: o botão fica `aria-disabled="true"` (focável, com `aria-describedby` no alerta) e
  abaixo do header aparece `PlanLimitNotice` (`campaigns`/`brands`). "Duplicar" nos menus de linha
  também respeita (item `disabled` + hint "Limite do plano").
- Acima do limite (após downgrade): mesma coisa, texto "14 de 10".

### 5.3 `/team` no Gratuito (`teamIncluded = false`)

- Sem membros: estado vazio em `Card` centrado: ícone `faUserGroup` em `size-14 rounded-full
  bg-muted`, `h2` "Time é dos planos pagos", texto "No Gratuito só você acessa a conta. A partir do
  Basic, convide quantas pessoas quiser e escolha em quais marcas cada uma pode editar.", `primary`
  "Ver planos". Botões de convite **não** aparecem.
- Com membros (voltou ao Gratuito): `Alert warning` "Seus {n} membros estão sem acesso enquanto a
  conta estiver no Gratuito. Os vínculos e permissões ficam guardados e voltam com o upgrade." +
  "Ver planos"; tabela de membros visível (remover continua permitido), convites ocultos.
- Planos pagos: contador `{n}/{m}` de `teams.md` §2.2 vira "{n} membros" (sem máximo).

### 5.4 `/account/access-tokens` sem MCP

`Alert info` no topo "**O MCP está disponível nos planos Business e Enterprise.** Seus tokens ficam
guardados e voltam a funcionar no upgrade, se ainda estiverem válidos." + "Ver planos". Formulário de
criação em `<fieldset disabled>` (botão "Criar token" desabilitado com `aria-describedby` no
alerta). Lista existente: `Badge warning` "Inativo no seu plano" em cada token válido.

### 5.5 Construtor — passo de tarefas (`PaidPlanBadge`)

- No picker, tiles dos tipos 2, 53, 54, 55, 56, 57 no Gratuito: `aria-disabled="true"`, fundo
  `bg-surface-2`, cursor `not-allowed`, **texto com contraste normal** (sem `opacity`), `Badge
  variant="info" icon={faLock}` "Plano pago" no canto. Clique/Enter: não adiciona; abre o mesmo
  toast `social` com "Ver planos".
- Um `Alert info` compacto no topo do grupo Instagram: "No Gratuito, use "Visitar perfil" no
  Instagram. Seguir, curtir, comentar, marcar amigos, compartilhar e publicar estão nos planos
  pagos." + `link` "Ver planos".
- Tarefas já existentes desses tipos continuam editáveis e sem selo.

### 5.6 Menu

- Dropdown da conta (`Header.tsx`, grupo "Minha conta") e sidebar do painel: item "Plano" com
  `faGem`, rota `/account/plan`, e o nome do plano à direita em `text-xs text-muted-foreground`
  ("Gratuito"). Posição: logo após "Editar conta". Ativo: mesmo estilo dos irmãos.

### 5.7 Selo nas páginas públicas

`MadeWithBrand` só quando `showViraltBadge` (já especificado em `components.md`; nada muda aqui).

---

## 6. Acessibilidade (WCAG 2.2 AA)

- Contraste: só pares validados de `tokens.md` §5. `—`/texto não incluído usam `muted-foreground`
  sobre `surface` (≥ 4,5:1). Selo "Recomendado" = `accent` + `accent-foreground`.
- Estado nunca só por cor: ✓/— com prefixo `sr-only`; barras com "3 de 10" e selos "No limite";
  situação do pagamento sempre com texto.
- Alvos ≥ 44 px (`min-h-11`), tiles de rádio inteiros clicáveis, foco `outline-ring` visível.
- `role="meter"` com `aria-valuenow/max` e `aria-label`; `role="status" aria-live="polite"` no
  polling, na prévia de troca e no "Copiado".
- Foco: `h2` de cada etapa do checkout; alerta de erro recebe foco; modais via Radix.
- Valores: "R$ 99,90 por mês" lido por extenso; "•••• 4242" lido como "terminado em 4242".
- `motion-safe:` em qualquer transição; nada pisca.

---

## 7. Chaves de i18n sugeridas (pt)

Textos neutros (nunca citar o provedor):
"Pagamentos processados por instituição de pagamento parceira, com certificação PCI-DSS." e
"Guardamos só uma referência segura do cartão, a bandeira e o final. O número e o código de
segurança não ficam guardados."

```json
{
  "nav.plans": "Planos",
  "plans.title": "Planos",
  "plans.subtitle": "Comece grátis e mude de plano quando sua marca crescer.",
  "plans.recommended": "Recomendado",
  "plans.yourPlan": "Seu plano",
  "plans.currentPlan": "Seu plano atual",
  "plans.perMonth": "/mês",
  "plans.perMonthSr": "por mês",
  "plans.forever": "para sempre",
  "plans.tagline.free": "Para testar com uma campanha.",
  "plans.tagline.basic": "Para quem faz campanhas todo mês.",
  "plans.tagline.business": "Para marcas e times que automatizam.",
  "plans.tagline.enterprise": "Para agências com muitas marcas.",
  "plans.included": "Incluído:",
  "plans.notIncluded": "Não incluído:",
  "plans.feature.campaigns_one": "{{count}} campanha",
  "plans.feature.campaigns_other": "{{count}} campanhas",
  "plans.feature.campaignsUnlimited": "Campanhas ilimitadas",
  "plans.feature.brands_one": "{{count}} marca",
  "plans.feature.brands_other": "{{count}} marcas",
  "plans.feature.brandsUnlimited": "Marcas ilimitadas",
  "plans.feature.teamNone": "Sem time (só você)",
  "plans.feature.teamUnlimited": "Time ilimitado",
  "plans.feature.socialVisitOnly": "Redes sociais: só \"visitar\"",
  "plans.feature.socialAll": "Todas as ações de redes sociais",
  "plans.feature.mcpNone": "Sem MCP",
  "plans.feature.mcp": "MCP para assistentes de IA",
  "plans.feature.badgeShown": "Selo \"Feito com Viralt\" nas páginas",
  "plans.feature.badgeHidden": "Sem o selo \"Feito com Viralt\"",
  "plans.cta.startFree": "Começar grátis",
  "plans.cta.subscribe": "Assinar o {{plan}}",
  "plans.cta.upgrade": "Fazer upgrade",
  "plans.cta.changeTo": "Mudar para o {{plan}}",
  "plans.cta.downgradeFreeHint": "Para voltar ao Gratuito, cancele em Plano e pagamentos.",
  "plans.paymentsUnavailable": "Pagamento indisponível no momento",
  "plans.note": "Cobrança mensal por PIX, boleto ou cartão de crédito, sem sair do Viralt. Cancele quando quiser: o plano vale até o fim do período pago.",

  "billing.menu": "Plano",
  "billing.title": "Plano e pagamentos",
  "billing.subtitle": "Seu plano, a próxima cobrança e o histórico.",
  "billing.status.active": "Ativo",
  "billing.status.overdue": "Em atraso",
  "billing.status.canceled": "Cancelado",
  "billing.status.pending": "Aguardando pagamento",
  "billing.renewsOn": "renova em {{date}}",
  "billing.noCharge": "Sem cobrança",
  "billing.usage.title": "Uso do plano",
  "billing.usage.of": "{{current}} de {{max}}",
  "billing.usage.unlimited": "{{current}} · ilimitado",
  "billing.usage.atLimit": "No limite",
  "billing.usage.overLimit": "Acima do limite",
  "billing.usage.campaigns": "Campanhas",
  "billing.usage.brands": "Marcas",
  "billing.usage.members": "Membros do time",
  "billing.usage.notIncluded": "Não incluído",
  "billing.alert.overdue": "Pagamento em atraso. Pague até {{date}} para continuar no {{plan}}. Depois disso a conta volta ao Gratuito, sem apagar nada.",
  "billing.alert.backToFree": "Sua conta voltou ao plano Gratuito em {{date}}. Nada foi apagado; só fica bloqueado criar acima dos limites e o time está sem acesso.",
  "billing.alert.pendingFirst": "Aguardando o pagamento do {{plan}}. O plano muda assim que o pagamento for confirmado.",
  "billing.alert.canceled": "Assinatura cancelada. O {{plan}} vale até {{date}}; depois a conta passa para o Gratuito.",
  "billing.alert.scheduled": "Muda para o {{plan}} em {{date}}. Até lá você continua no {{current}}.",
  "billing.action.payNow": "Pagar agora",
  "billing.action.viewPayment": "Ver pagamento",
  "billing.action.keep": "Manter assinatura",
  "billing.action.undo": "Desfazer",
  "billing.action.changePlan": "Trocar de plano",
  "billing.action.seePaidPlans": "Ver planos pagos",
  "billing.action.cancel": "Cancelar assinatura",
  "billing.nextCharge": "Próxima cobrança",
  "billing.nextChargeValue": "{{amount}} em {{date}}",
  "billing.nextChargeNone": "Nenhuma (assinatura cancelada)",
  "billing.paymentMethod": "Forma de pagamento",
  "billing.method.credit_card": "Cartão de crédito",
  "billing.method.pix": "PIX",
  "billing.method.boleto": "Boleto",
  "billing.method.cardLast4": "Cartão •••• {{last4}}",
  "billing.pixBoletoHint": "A cobrança aparece aqui e chega por e-mail antes do vencimento.",
  "billing.card.title": "Cartão salvo",
  "billing.card.label": "{{brand}} •••• {{last4}}",
  "billing.card.labelSr": "{{brand}} terminado em {{last4}}",
  "billing.card.savedOn": "Salvo em {{date}}",
  "billing.card.change": "Trocar cartão",
  "billing.card.remove": "Remover",
  "billing.card.removeConfirm": "Remover o cartão salvo? As assinaturas já ativas continuam cobrando no cartão delas.",
  "billing.card.removeConfirmButton": "Remover cartão",
  "billing.card.keep": "Manter",
  "billing.card.none": "Nenhum cartão salvo. Você pode salvar um cartão ao pagar com cartão de crédito.",
  "billing.card.securityNote": "Guardamos só uma referência segura do cartão, a bandeira e o final. O número e o código de segurança não ficam guardados.",
  "billing.profile.title": "Dados de cobrança",
  "billing.profile.empty": "Pedimos nome e CPF/CNPJ no primeiro pagamento.",
  "billing.profile.docChangeWarning": "Ao trocar o CPF/CNPJ, o cartão salvo é removido.",
  "billing.change.title": "Trocar de plano",
  "billing.change.choose": "Escolha o plano",
  "billing.change.planPrice": "{{plan}} (mensal)",
  "billing.change.credit": "Crédito de {{days}} dias do {{plan}}",
  "billing.change.totalToday": "Total hoje",
  "billing.change.thenMonthly": "Depois, {{amount}} todo mês a partir de {{date}}.",
  "billing.change.minimumApplied": "Aplicamos o valor mínimo de cobrança.",
  "billing.change.continue": "Continuar para o pagamento",
  "billing.change.downgradeInfo": "Sem cobrança agora. Você continua no {{current}} até {{date}} e depois passa para o {{plan}}.",
  "billing.change.overLimit": "Você tem {{current}} {{item}} e o {{plan}} permite {{max}}. Nada é apagado, mas criar novas fica bloqueado até ficar abaixo do limite.",
  "billing.change.teamLoss": "Seus {{count}} membros perdem o acesso enquanto a conta estiver no Gratuito; os vínculos ficam guardados.",
  "billing.change.schedule": "Agendar mudança",
  "billing.cancel.title": "Cancelar a assinatura?",
  "billing.cancel.body": "Você continua no {{plan}} até {{date}}. Depois disso a conta passa para o Gratuito: nada é apagado, mas criar acima dos limites fica bloqueado, o time perde o acesso e o selo \"Feito com Viralt\" volta às páginas.",
  "billing.cancel.confirm": "Cancelar assinatura",
  "billing.cancel.keep": "Manter plano",
  "billing.cancel.done": "Assinatura cancelada. O {{plan}} vale até {{date}}.",
  "billing.history.title": "Histórico de pagamentos",
  "billing.history.empty": "Nenhum pagamento ainda.",
  "billing.history.loadMore": "Carregar mais",
  "billing.history.col.date": "Data",
  "billing.history.col.description": "Descrição",
  "billing.history.col.method": "Forma",
  "billing.history.col.amount": "Valor",
  "billing.history.col.status": "Situação",
  "billing.history.kind.subscription": "Contratação do {{plan}}",
  "billing.history.kind.renewal": "Renovação do {{plan}}",
  "billing.history.kind.upgrade": "Upgrade para o {{plan}}",
  "billing.history.status.paid": "Paga",
  "billing.history.status.pending": "Aguardando pagamento",
  "billing.history.status.refused": "Recusada",
  "billing.history.status.expired": "Expirada",
  "billing.history.status.canceled": "Cancelada",
  "billing.history.status.refunded": "Estornada",
  "billing.history.status.review": "Em revisão",
  "billing.history.viewPix": "Ver PIX",
  "billing.history.viewBoleto": "Ver boleto",
  "billing.history.cancelOrder": "Cancelar",
  "billing.memberships.title": "Times de que você participa",
  "billing.memberships.ownerPlan": "Plano {{plan}}",
  "billing.memberships.suspended": "Acesso suspenso",
  "billing.memberships.suspendedHint": "O plano de {{owner}} não inclui time no momento. Seu acesso volta quando ele assinar um plano pago.",

  "checkout.title": "Assinar o {{plan}}",
  "checkout.steps.label": "Etapas do pagamento",
  "checkout.steps.payer": "Seus dados",
  "checkout.steps.payment": "Pagamento",
  "checkout.steps.done": "Confirmação",
  "checkout.summary.monthly": "Mensal",
  "checkout.summary.planPrice": "Preço do plano",
  "checkout.summary.credit": "Crédito proporcional",
  "checkout.summary.total": "Total hoje",
  "checkout.summary.next": "Próxima cobrança: {{amount}} em {{date}}",
  "checkout.summary.trust": "Pagamento no próprio Viralt. Pagamentos processados por instituição de pagamento parceira, com certificação PCI-DSS.",
  "checkout.payer.name": "Nome completo",
  "checkout.payer.doc": "CPF ou CNPJ",
  "checkout.payer.hint": "Usamos estes dados só para emitir a cobrança.",
  "checkout.payer.change": "Alterar",
  "checkout.continue": "Continuar",
  "checkout.method.legend": "Forma de pagamento",
  "checkout.method.savedCard": "Cartão salvo",
  "checkout.method.card": "Cartão de crédito",
  "checkout.method.pix": "PIX",
  "checkout.method.pixHint": "Aprovação em instantes",
  "checkout.method.boleto": "Boleto",
  "checkout.method.boletoHint": "Compensação em até 3 dias úteis",
  "checkout.unavailable": "Pagamento indisponível no momento. Tente de novo mais tarde; seu plano atual continua igual.",
  "checkout.backToPlan": "Voltar para Plano e pagamentos",
  "checkout.card.number": "Número do cartão",
  "checkout.card.name": "Nome impresso no cartão",
  "checkout.card.expiry": "Validade",
  "checkout.card.cvv": "Código de segurança",
  "checkout.card.cvvHint": "3 ou 4 dígitos no verso",
  "checkout.card.holder": "Dados do titular",
  "checkout.card.postalCode": "CEP",
  "checkout.card.addressNumber": "Número do endereço",
  "checkout.card.phone": "Celular",
  "checkout.card.holderIsPayer": "O titular é o mesmo pagador",
  "checkout.card.save": "Salvar este cartão para as próximas compras",
  "checkout.card.replaces": "Este cartão vai substituir o {{card}} salvo.",
  "checkout.card.useSaved": "Vamos cobrar no {{card}}.",
  "checkout.card.useOther": "Usar outro cartão",
  "checkout.card.savedUnavailable": "O cartão salvo não está mais disponível. Use outro cartão.",
  "checkout.pay": "Pagar {{amount}}",
  "checkout.payWith": "Pagar {{amount}} com {{card}}",
  "checkout.processing": "Processando…",
  "checkout.generatePix": "Gerar PIX",
  "checkout.generateBoleto": "Gerar boleto",
  "checkout.pix.qrAlt": "QR Code do PIX de {{amount}}",
  "checkout.pix.validUntil": "Válido até {{date}} às {{time}}",
  "checkout.pix.copyPaste": "PIX copia e cola",
  "checkout.pix.copy": "Copiar código PIX",
  "checkout.pix.copied": "Código PIX copiado.",
  "checkout.pix.howTo": "Abra o app do seu banco, escolha PIX e pague com QR Code ou copia e cola.",
  "checkout.pix.expired": "Este PIX expirou.",
  "checkout.pix.newPix": "Gerar novo PIX",
  "checkout.boleto.line": "Linha digitável",
  "checkout.boleto.copy": "Copiar linha digitável",
  "checkout.boleto.dueDate": "Vencimento: {{date}}",
  "checkout.boleto.download": "Baixar boleto (PDF)",
  "checkout.boleto.hint": "A compensação pode levar até 3 dias úteis. O plano muda assim que o pagamento for confirmado.",
  "checkout.copied": "Copiado",
  "checkout.waiting.title": "Aguardando a confirmação do pagamento… Esta página se atualiza sozinha.",
  "checkout.waiting.canClose": "Pode fechar esta página: o plano muda assim que o pagamento for confirmado e avisamos por e-mail.",
  "checkout.waiting.cancel": "Cancelar este pagamento",
  "checkout.waiting.timeout": "Ainda não recebemos a confirmação. Você pode acompanhar em Plano e pagamentos.",
  "checkout.success.title": "Pagamento confirmado",
  "checkout.success.body": "Sua conta agora está no {{plan}}.",
  "checkout.success.goToPlan": "Ir para Plano e pagamentos",
  "checkout.success.createCampaign": "Criar campanha",
  "checkout.error.refused": "Pagamento recusado. Confira os dados ou use outro cartão.",
  "checkout.error.network": "Não foi possível falar com o servidor. Tente de novo.",

  "planLimit.seePlans": "Ver planos",
  "planLimit.counter": "{{current}} de {{max}}",
  "planLimit.counterSr": "{{current}} de {{max}} {{item}} do seu plano",
  "planLimit.campaigns.title": "Limite de campanhas",
  "planLimit.campaigns.body": "Seu plano permite {{count}} campanha(s). Faça upgrade para criar mais.",
  "planLimit.brands.title": "Limite de marcas",
  "planLimit.brands.body": "Seu plano permite {{count}} marca(s). Faça upgrade para criar mais.",
  "planLimit.team.title": "Time não incluído",
  "planLimit.team.body": "O plano Gratuito não inclui time. Assine um plano pago para convidar pessoas.",
  "planLimit.mcp.title": "MCP não incluído",
  "planLimit.mcp.body": "O MCP está disponível nos planos Business e Enterprise.",
  "planLimit.social.title": "Ação de rede social não incluída",
  "planLimit.social.body": "No plano Gratuito, use apenas \"Visitar perfil\" no Instagram. As demais ações estão nos planos pagos.",
  "planLimit.duplicateDisabled": "Limite do plano",
  "planLimit.team.emptyTitle": "Time é dos planos pagos",
  "planLimit.team.emptyBody": "No Gratuito só você acessa a conta. A partir do Basic, convide quantas pessoas quiser e escolha em quais marcas cada uma pode editar.",
  "planLimit.team.suspendedMembers": "Seus {{count}} membros estão sem acesso enquanto a conta estiver no Gratuito. Os vínculos e permissões ficam guardados e voltam com o upgrade.",
  "planLimit.mcp.tokensKept": "Seus tokens ficam guardados e voltam a funcionar no upgrade, se ainda estiverem válidos.",
  "planLimit.mcp.tokenInactive": "Inativo no seu plano",
  "planLimit.paidBadge": "Plano pago",
  "planLimit.instagramHint": "No Gratuito, use \"Visitar perfil\" no Instagram. Seguir, curtir, comentar, marcar amigos, compartilhar e publicar estão nos planos pagos."
}
```

en/es: mesmas chaves, tradução fiel; preços continuam em BRL.
