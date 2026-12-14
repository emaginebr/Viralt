# Feature Specification: Cobrança de renovação antecipada tratada como próxima cobrança

**Feature Branch**: `019-fix-early-renewal-charge`
**Created**: 2026-12-14
**Status**: Draft
**Input**: User description: "Ocorreu um erro: em produção foram gerados dois PIX para pagar o Plano Basic, um foi pago e o outro não. O plano mudou para o Basic, mas o outro pagamento fica visível o tempo todo informando 'Pagamento pendente'. Mesmo clicando em cancelar o pagamento, ele não cancela."

## Diagnóstico (contexto do bug)

A contratação por PIX ou boleto cria uma assinatura mensal no provedor de pagamento.

- O provedor gera a cobrança da primeira mensalidade, que é a que o organizador paga no checkout.
- O provedor também gera, com bastante antecedência, a cobrança da **mensalidade seguinte**, que vence cerca de 30 dias depois.

O sistema hoje recebe essa segunda cobrança e a registra como um pedido de renovação **pendente**. Disso decorrem três problemas:

1. O organizador vê "dois PIX" para o mesmo plano e acha que foi cobrado em dobro.
2. A renovação pendente aciona o alerta "Pagamento pendente" na página do plano e no dashboard, semanas antes do vencimento. Esse alerta só some quando a renovação é paga.
3. O passo de pagamento oferece "Cancelar cobrança" para essa renovação, mas o servidor recusa cancelar renovações, porque elas fazem parte da assinatura. Para o usuário, o botão não funciona.

Nenhum valor foi cobrado em dobro. A segunda cobrança é a mensalidade do mês seguinte, ainda não vencida.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Assinar e não ver cobrança duplicada nem alerta falso (Priority: P1)

O organizador contrata o Basic por PIX e paga. O plano muda para Basic. Nenhum alerta de "Pagamento pendente" aparece. A próxima mensalidade aparece só como informação, com data e valor, e não como um pagamento a fazer agora.

**Why this priority**: É o bug relatado em produção. Ele confunde quem acabou de pagar e passa a impressão de cobrança em dobro.

**Independent Test**: Assine um plano por PIX no Sandbox e pague. Confira que a página do plano e o dashboard não mostram alerta de pendência e que a mensalidade seguinte aparece como "Próxima cobrança em {data}".

**Acceptance Scenarios**:

1. **Given** uma assinatura PIX recém-paga e a cobrança do mês seguinte já gerada pelo provedor, **When** o organizador abre `/account/plan` ou o dashboard, **Then** não aparece o alerta "Pagamento pendente", e o bloco de próxima cobrança mostra a data de vencimento e o valor da mensalidade seguinte.
2. **Given** a mesma situação, **When** o organizador abre o histórico de pagamentos, **Then** a mensalidade seguinte aparece identificada como "Próxima mensalidade", "Agendada" ou "A vencer", nunca como pendência em atraso, e não tem o botão "Cancelar cobrança".
3. **Given** a mesma situação, **When** o organizador consulta a assinatura pelo MCP ou pela API, **Then** `pendingOrderId` vem vazio e os campos de próxima cobrança trazem a data e o valor.

---

### User Story 2 - Pagar a renovação quando ela estiver perto de vencer (Priority: P1)

Faltando poucos dias para o vencimento da mensalidade, o organizador passa a ver o aviso de que a renovação está disponível para pagamento, com o link para pagar. O PIX ou boleto é o da cobrança já gerada; nenhuma cobrança nova é criada.

**Why this priority**: Esconder a renovação antecipada não pode impedir o pagamento em dia.

**Independent Test**: Simule uma renovação a N dias do vencimento, dentro da janela de aviso, e confira o alerta e o link de pagamento. Fora da janela, nada aparece.

**Acceptance Scenarios**:

1. **Given** uma renovação PIX ou boleto que vence em até 5 dias, **When** o organizador abre a página do plano ou o dashboard, **Then** aparece um aviso "Sua mensalidade vence em {data}" com o link para pagar.
2. **Given** uma renovação vencida e não paga, **When** o organizador abre o painel, **Then** o alerta de atraso já existente aparece, com a mesma carência e o mesmo link.
3. **Given** um organizador que quer pagar adiantado, **When** ele abre a próxima mensalidade no histórico, **Then** ele consegue pagá-la mesmo fora da janela de aviso.

---

### User Story 3 - Ação de cancelar coerente com o tipo de cobrança (Priority: P2)

O botão "Cancelar cobrança" só aparece quando o cancelamento é possível, ou seja, na primeira cobrança de uma assinatura ou de um upgrade ainda não pagos. Numa renovação, a página oferece "Cancelar assinatura", que leva à página de cancelamento, explicando que a mensalidade é parte da assinatura. Se mesmo assim o cancelamento falhar, o organizador vê a mensagem de erro, nunca um clique sem efeito.

**Why this priority**: É o terceiro sintoma relatado. Com a US1 ele deixa de aparecer no caso comum, mas o comportamento precisa ser coerente em qualquer caso.

**Independent Test**: Abra o passo de pagamento de uma renovação e de uma primeira cobrança. Só a primeira mostra "Cancelar cobrança". Force um erro no cancelamento e confira que a mensagem aparece.

**Acceptance Scenarios**:

1. **Given** um pedido de renovação pendente, **When** o organizador abre `/account/plan/checkout?order={id}`, **Then** não aparece "Cancelar cobrança" e aparece o link "Cancelar assinatura" para `/account/plan/cancel`.
2. **Given** a primeira cobrança PIX ou boleto ainda não paga, **When** o organizador confirma "Cancelar cobrança", **Then** a cobrança é cancelada no provedor, o pedido aparece como cancelado e o alerta de pendência some.
3. **Given** que o cancelamento é recusado pelo servidor, **When** o organizador confirma, **Then** a mensagem do servidor aparece na página e o pedido continua no estado anterior.

---

### User Story 4 - Corrigir as contas já afetadas em produção (Priority: P1)

As contas de produção que já têm uma renovação antecipada registrada como pendente passam a exibir o estado correto, sem nenhuma ação do organizador e sem cancelar a mensalidade seguinte no provedor.

**Why this priority**: O organizador que relatou o bug continua vendo o alerta até que os dados existentes sejam tratados.

**Independent Test**: Depois do deploy, a conta afetada não mostra mais "Pagamento pendente", e a próxima cobrança mostra a data e o valor corretos.

**Acceptance Scenarios**:

1. **Given** uma conta com renovação pendente gerada antes da correção e que vence daqui a mais de 5 dias, **When** a nova versão está no ar, **Then** o painel mostra a próxima cobrança e nenhum alerta de pendência.

### Edge Cases

- Assinatura por cartão: o provedor cobra a renovação automaticamente no vencimento. Uma renovação pendente de cartão antes do vencimento também não deve gerar alerta, e o cartão nunca deve ser cobrado pelo painel antes do vencimento.
- Downgrade agendado: a renovação antecipada já pode trazer o valor do plano menor. O valor mostrado como próxima cobrança deve ser o da renovação gerada.
- Cancelamento da assinatura ao fim do período: a renovação antecipada é removida no provedor, para não ser cobrada, e deixa de aparecer como próxima cobrança.
- Upgrade com uma renovação antecipada já gerada para o plano antigo: a renovação antiga não pode ficar pendente junto com a nova assinatura. Ela deve ser removida ou substituída, como hoje o upgrade trata a assinatura anterior.
- Renovação com valor fora do catálogo (estado `review`): o comportamento atual se mantém.
- Uma nova tentativa de assinar com uma renovação antecipada registrada não deve ser bloqueada com `subscription_pending`, porque a renovação antecipada não é uma contratação em andamento.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: Uma renovação gerada antes da janela de aviso deve ser tratada como **próxima cobrança agendada**, não como pagamento pendente: sem alerta de pendência, sem `pendingOrderId` e sem bloquear outras ações de cobrança.
- **FR-002**: A janela de aviso de renovação deve ser de 5 dias antes do vencimento, configurável como as demais regras de pagamento. Dentro dela, renovações PIX e boleto não pagas geram o aviso "vence em {data}" com o link para pagar.
- **FR-003**: Depois do vencimento, a renovação não paga segue o fluxo de atraso e carência já existente, sem mudança de regra.
- **FR-004**: A página do plano, o dashboard, a API de assinatura e a ferramenta MCP `billing_subscription_get` devem mostrar a data e o valor da próxima cobrança a partir da renovação já gerada, quando ela existir.
- **FR-005**: O histórico de pagamentos deve identificar a renovação ainda não vencida com um rótulo próprio, "Vence em {data}", distinto de "Pendente" (a tela de pagamento também diz "Sua mensalidade vence em {data}." em vez de "Aguardando a confirmação"). O organizador deve conseguir abrir a renovação e pagá-la adiantado.
- **FR-006**: "Cancelar cobrança" só pode ser oferecido para pedidos que o servidor aceita cancelar: a primeira cobrança de assinatura ou upgrade, PIX ou boleto, ainda pendente. Em renovações, o passo de pagamento oferece o link para `/account/plan/cancel`.
- **FR-007**: Qualquer recusa ao cancelar uma cobrança deve aparecer para o organizador com a mensagem do servidor. Não pode haver clique sem resposta visível.
- **FR-008**: Ao cancelar a assinatura, ao fim do período ou imediatamente, uma renovação antecipada ainda não paga deve ser removida no provedor e marcada como cancelada.
- **FR-009**: Um upgrade não pode deixar pendente uma renovação antecipada da assinatura anterior.
- **FR-010**: A correção deve valer para as contas já afetadas assim que a nova versão estiver no ar, sem ação do organizador e sem remover no provedor a mensalidade seguinte de quem continua assinante.
- **FR-011**: O nome do provedor de pagamento nunca aparece nos textos novos. Os textos novos existem em pt, en e es.

### Key Entities

- **Pedido de renovação (Order, kind renewal)**: a cobrança de uma mensalidade gerada pelo provedor. Tem data de vencimento, valor, forma de pagamento e situação. Pela regra nova, a situação apresentada ao organizador depende da distância até o vencimento: "a vencer", "vence em breve" ou "em atraso".
- **Assinatura (Subscription)**: passa a expor a próxima cobrança, com data e valor, a partir da renovação já gerada quando ela existir.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Depois de assinar e pagar um plano por PIX ou boleto, 100% dos organizadores veem zero alertas de "Pagamento pendente" até a janela de aviso da mensalidade seguinte.
- **SC-002**: 100% das contas afetadas em produção deixam de exibir o alerta falso no primeiro acesso após o deploy.
- **SC-003**: Nenhum botão "Cancelar cobrança" visível resulta em recusa do servidor. Toda recusa, se ocorrer, aparece em mensagem na tela.
- **SC-004**: Renovações dentro da janela de aviso continuam com o link de pagamento, e o pagamento em dia não fica mais difícil do que hoje: no máximo 2 cliques a partir do painel.
- **SC-005**: Nenhuma mensalidade seguinte de assinante ativo é cancelada no provedor pela correção.

## Assumptions

- O provedor gera a cobrança da mensalidade seguinte logo depois da criação ou do pagamento da assinatura mensal. Isso explica os "dois PIX" relatados. Não houve cobrança em dobro.
- A janela de aviso padrão é de 5 dias, com base no boleto (vencimento de 3 dias) e no PIX (validade de 24 horas).
- O pagamento adiantado de uma renovação estende o período como já acontece hoje.
- Não há tabela nova. A classificação "a vencer, vence em breve, em atraso" é derivada da data de vencimento.
- A validação é feita no Sandbox local e, depois do deploy, na conta afetada em produção.
