# Planos e pagamentos

> Planos do Viralt (Gratuito, Basic, Business e Enterprise), preços e limites, tabela de preços, contratação em wizard de 5 passos com PIX, boleto ou cartão, páginas de ação sem modais, cartão salvo, troca de plano e cancelamento, mensalidade gerada com antecedência ("Vence em {data}", pagamento adiantado), inadimplência com tolerância, conciliação, e-mails, MCP, endpoints, códigos de erro, configuração e o passo manual de cadastrar o webhook.

**Created:** 2026-12-13
**Last Updated:** 2026-12-14

---

## Sumário

1. [Conceito](#conceito)
2. [Planos e preços](#planos-e-preços)
3. [Limites](#limites)
4. [Para o organizador](#para-o-organizador)
5. [Contratação e pagamento](#contratação-e-pagamento)
6. [Cartão salvo](#cartão-salvo)
7. [Troca de plano e cancelamento](#troca-de-plano-e-cancelamento)
8. [Renovação, inadimplência e tolerância](#renovação-inadimplência-e-tolerância)
9. [Webhook e conciliação](#webhook-e-conciliação)
10. [E-mails](#e-mails)
11. [MCP](#mcp)
12. [Endpoints](#endpoints)
13. [Códigos de erro](#códigos-de-erro)
14. [Dados](#dados)
15. [Configuração](#configuração)
16. [Passo manual: cadastrar o webhook](#passo-manual-cadastrar-o-webhook)
17. [Referência para desenvolvimento](#referência-para-desenvolvimento)

---

## Conceito

Desde a feature 017, toda conta do Viralt tem um **plano**. O plano define quantas campanhas e marcas a conta pode ter, se ela pode montar um time, quais tarefas de rede social pode usar, se tem acesso ao servidor MCP e se as páginas públicas mostram o selo "Feito com Viralt".

- O catálogo é **fixo no código** (`backend/Viralt.DTO/Billing/PlanCatalog.cs`): a tabela de preços, as verificações de limite e as cobranças leem do mesmo lugar. Preço muda com deploy; nenhum valor vem do navegador.
- Os limites são sempre os do **dono** (a conta dona da marca/campanha), nunca os de quem está agindo. Um membro de time que cria campanha na marca do dono consome o limite do dono.
- Assinatura **mensal** (o único ciclo desta entrega), paga com **PIX, boleto ou cartão de crédito**, tudo dentro do Viralt, sem redirecionar para outro site.
- Contas existentes no lançamento começaram no **Gratuito**. Nada é apagado nem despublicado quando a conta está acima de um limite: só fica bloqueado **criar** acima dele.
- O provedor de pagamento (Asaas) é um detalhe de infraestrutura: nenhuma rota, campo, mensagem ou e-mail mostrado ao usuário cita o nome dele, seus ids ou endereços.

---

## Planos e preços

| Plano (`key`) | Preço mensal | Campanhas | Marcas | Time | Tarefas de rede social | MCP | Selo "Feito com Viralt" |
|---|---|---|---|---|---|---|---|
| Gratuito (`free`) | R$ 0,00 | 1 | 1 | Não (só o dono) | Limitadas | Não | Sim |
| Basic (`basic`) | R$ 49,90 | 10 | 3 | Ilimitado | Todas | Não | Não |
| Business (`business`, **destaque**) | R$ 99,90 | Ilimitadas | 10 | Ilimitado | Todas | Sim | Não |
| Enterprise (`enterprise`) | R$ 199,90 | Ilimitadas | Ilimitadas | Ilimitado | Todas | Sim | Não |

A tabela de preços fica na página principal (seção "Planos", `frontend/src/Pages/HomePage/PricingSection.tsx`) e lê `GET api/Billing/plans`. Com o pagamento desligado (sem chave do provedor), os planos continuam visíveis com o aviso "Pagamento indisponível no momento" e nada é cobrado.

---

## Limites

Toda recusa por limite responde **`403`** com o mesmo formato:

```json
{
  "sucesso": false,
  "code": "PLAN_LIMIT_REACHED",
  "limit": "campaigns",
  "current": 1,
  "max": 1,
  "requiredPlan": "basic",
  "mensagem": "Seu plano permite 1 campanha(s). Faça upgrade para criar mais."
}
```

`requiredPlan` é o plano mais barato que libera a ação (o painel usa para o botão de upgrade).

| `limit` | Onde é verificado | Mensagem |
|---|---|---|
| `campaigns` | `POST api/Campaign/insert` e `duplicate/{id}` (conta as campanhas do dono da marca, em qualquer situação) | "Seu plano permite {max} campanha(s). Faça upgrade para criar mais." |
| `brands` | `POST api/Brand/insert` | "Seu plano permite {max} marca(s). Faça upgrade para criar mais." |
| `team` | `api/Team/invite-email`, `invite-link` e aceite de convite (plano do dono do time) | "O plano Gratuito não inclui time. Faça upgrade para convidar pessoas e trabalhar em equipe." (ou, para quem aceita: "O plano do dono deste time não inclui time. Peça ao dono para fazer upgrade.") |
| `mcp` | `POST api/AccessToken/insert` e **toda** requisição feita com token de acesso pessoal | "O MCP está disponível nos planos Business e Enterprise." |
| `social` | `api/CampaignEntry/insert` / `update` com tipo bloqueado no Gratuito | "No plano Gratuito, use apenas 'Visitar perfil' no Instagram e os métodos de visitar link. Faça upgrade para usar seguir, curtir, comentar, marcar amigos, compartilhar e publicar." |

Detalhes por limite:

- **Campanhas e marcas**: excluir uma campanha ou marca libera a vaga. O painel mostra o uso a partir da API (`count`/`max` em `api/Brand/list`, `usage`/`limits` em `api/Billing/subscription`), nunca de um número fixo.
- **Tarefas de rede social**: no Gratuito ficam bloqueados os tipos de Instagram acima de "visitar" — `PlanCatalog.PaidSocialEntryTypes` = {2 seguir, 53 curtir, 54 comentar, 55 marcar amigos, 56 compartilhar, 57 publicar}. Visitar link (`LinkTypes`) e 52 (visitar perfil) continuam liberados. Uma tarefa já existente com tipo bloqueado pode ser editada mantendo o tipo; só não se pode **mudar para** um tipo bloqueado. A conclusão pelo participante não muda.
- **Time**: nos planos pagos o time é **ilimitado** (não existe mais `Teams:MaxMembers` nem `TEAM_FULL`). Se o dono volta ao Gratuito, os membros **perdem o acesso** às marcas dele enquanto durar o Gratuito, sem perder o vínculo nem as permissões; tudo volta quando ele paga de novo. Veja [`TIMES.pt-BR.md`](TIMES.pt-BR.md#time-e-plano).
- **MCP**: sem plano com MCP, criar token é recusado e tokens já criados param de funcionar (`403` `PLAN_LIMIT_REACHED`, `limit: mcp`, no lugar do `401` genérico). Voltam a funcionar sozinhos quando a conta passa para Business ou Enterprise. Veja [`MCP.pt-BR.md`](MCP.pt-BR.md#plano-e-pagamentos).
- **Selo "Feito com Viralt"**: no Gratuito, a página pública, o widget e os e-mails aos participantes mostram o selo com link para o site. O GraphQL público e o admin expõem `showViraltBadge: Boolean!` na campanha (plano do dono); a prévia do construtor segue o mesmo valor.

O plano **efetivo** é calculado na leitura (`PlanService.ResolveEffective`): vale o `plan_key` da conta enquanto for `free` ou enquanto `plan_renews_at + Payments:GraceDays` estiver no futuro; depois disso, a conta é tratada como Gratuito. Há um cache de 30 s por conta, invalidado sempre que um pagamento ou uma troca de plano é aplicado.

---

## Para o organizador

Resumo do que o organizador vê, sem detalhes técnicos:

- **Onde**: menu da conta > **Plano e pagamentos** (`/account/plan`). Ali ficam o plano atual, o uso (campanhas, marcas, membros) contra os limites, a próxima cobrança (data e valor), a forma de pagamento, o cartão salvo, os dados de cobrança e o histórico de pagamentos.
- **Contratar**: escolha o plano na página principal ou em "Trocar de plano"; a contratação é um passo a passo em 5 etapas (`/account/plan/checkout`): **Plano** → **Dados de cobrança** → **Forma de pagamento** → **Pagamento** → **Concluído**, com o resumo do pedido sempre visível. Escolher a forma de pagamento não cobra nada: o PIX ou o boleto só é gerado no passo **Pagamento**, ao clicar em "Gerar". Recarregar a página ou usar o Voltar do navegador mantém o passo e a cobrança já gerada. Veja [Wizard de contratação](#wizard-de-contratação).
  - **PIX**: aparece o QR Code e o "copia e cola"; o plano é liberado assim que o pagamento é identificado (a tela atualiza sozinha). O código vale 24 horas; depois disso, use "Gerar novo PIX".
  - **Boleto**: aparece a linha digitável e o botão para baixar o PDF; vence em 3 dias e o plano é liberado quando a compensação é identificada.
  - **Cartão de crédito**: a resposta é imediata. Você pode marcar "salvar cartão" para as próximas renovações.
- **Dados de cobrança**: o passo **Dados de cobrança** pede nome e CPF ou CNPJ quando ainda não há cadastro (com cadastro válido, mostra o resumo com "Editar"). Também dá para alterar em `/account/plan/payer`.
- **Sem janelas sobrepostas**: nenhuma ação de plano ou pagamento abre modal. Trocar de plano, trocar o cartão, editar os dados de cobrança, cancelar e pagar um pedido pendente são páginas próprias (veja [Páginas de ação](#páginas-de-ação)).
- **Pagar uma cobrança pendente**: o alerta da página do plano, o dashboard e a linha "Pagar" / "Ver cobrança" do histórico abrem `/account/plan/checkout?order={id}`, direto no passo **Pagamento**.
- **Próxima mensalidade**: logo depois de assinar, a cobrança da mensalidade seguinte já é gerada. Ela **não** é um pagamento pendente: aparece no histórico como **"Vence em {data}"** (nunca "Aguardando pagamento"; ao abrir a cobrança, a tela diz "Sua mensalidade vence em {data}." em vez de "Aguardando a confirmação"), alimenta a data e o valor da próxima cobrança e pode ser paga antes do tempo com **"Pagar adiantado"**. Nenhum alerta aparece até faltarem 5 dias para o vencimento; a partir daí, a página do plano e o dashboard mostram "Sua mensalidade vence em {data}" com o link para pagar. Veja [Mensalidade gerada com antecedência](#mensalidade-gerada-com-antecedência).
- **Cancelar uma cobrança**: "Cancelar cobrança" só aparece na primeira cobrança de uma assinatura ou de um upgrade ainda pendente. A mensalidade não se cancela sozinha: para parar de pagar, cancele a assinatura em `/account/plan/cancel`.
- **Fazer upgrade**: você paga só a diferença: o valor dos dias que ainda restavam no plano atual vira desconto (com um valor mínimo de cobrança). O novo plano vale assim que o pagamento é confirmado.
- **Fazer downgrade ou cancelar**: o plano atual continua até o fim do período já pago; a troca acontece na data da renovação. Até lá, dá para desfazer ("Desfazer mudança" em `/account/plan/change`). O cancelamento é confirmado na página `/account/plan/cancel`.
- **Se a renovação não for paga**: os recursos continuam liberados por 7 dias de tolerância, com aviso por e-mail. Depois disso, a conta volta ao Gratuito. Nada é apagado: campanhas, marcas e configurações ficam guardadas e os limites do Gratuito valem só para novas ações.

---

## Contratação e pagamento

```mermaid
sequenceDiagram
    autonumber
    participant P as Painel (CheckoutPage)
    participant API as Viralt API
    participant PR as Provedor de pagamento
    participant DB as PostgreSQL

    P->>API: GET api/Billing/plan/preview?planKey= (passo plan)
    API-->>P: valor, crédito proporcional, mínimo aplicado
    P->>API: PUT api/Billing/profile (passo payer, se preciso)
    Note over P: passo method: só escolhe, nada é cobrado
    P->>API: POST api/Billing/subscription { planKey, payment } (passo payment, botão Pagar ou Gerar)
    API->>PR: cliente + assinatura/cobrança
    API->>DB: subscriptions + orders (pending)
    alt cartão
        PR-->>API: aprovado / recusado
        API->>PR: relê a cobrança (situação e valor)
        API->>DB: aplica o plano (uma vez só)
        API-->>P: 201 status paid (ou 402 payment_refused)
    else PIX / boleto
        API-->>P: 201 status pending + QR Code / linha digitável
        loop polling
            P->>API: GET api/Billing/orders/{id}/payment
        end
        PR-->>API: aviso no webhook (ou conciliação)
        API->>PR: relê a cobrança
        API->>DB: aplica o plano
    end
```

Regras:

- **Uma ação de cobrança por vez** por conta (trava compartilhada entre réplicas). Uma segunda assinatura com primeiro pagamento pendente responde `409` `subscription_pending` com `pendingOrderId`; repetir o mesmo plano e a mesma forma de pagamento PIX/boleto responde `409` `payment_pending` com o pagamento já gerado no corpo.
- **Dados do pagador**: no primeiro PIX ou boleto sem CPF/CNPJ cadastrado, a API responde `400` `billing_profile_required`; o painel pede nome e CPF/CNPJ (`PUT api/Billing/profile`) e repete. O nome vai para `users.billing_name` (sem ele, usa-se o nome da conta). No cartão, `creditCardHolder` preenche os dados que faltarem.
- **Corpo de `POST api/Billing/subscription`**:

```json
{
  "planKey": "business",
  "payment": {
    "method": "credit_card",
    "creditCard": { "holderName": "", "number": "", "expiryMonth": "", "expiryYear": "", "ccv": "" },
    "creditCardHolder": { "name": "", "email": "", "cpfCnpj": "", "postalCode": "", "addressNumber": "", "phone": "" },
    "saveCard": true,
    "useSavedCard": false
  }
}
```

  `method`: `pix`, `boleto` ou `credit_card`. Com `useSavedCard: true`, `creditCard` e `creditCardHolder` não são enviados.
- **Resposta** (`201`, também a do polling): `payment { orderId, status, method, amount, listAmount, prorationCredit, dueDate, pix { qrCodeImage, copyPaste, expiresAt }, boleto { digitableLine, pdfUrl }, card { brand, last4 }, message, cardSaved, cardSavedMessage }`. `status`: `not_charged`, `pending`, `paid`, `refused`, `expired`, `canceled`, `refunded`, `review`.
- **Boleto em PDF**: `pdfUrl` aponta sempre para a própria API (`GET api/Billing/orders/{id}/boleto.pdf`, autenticado, `Cache-Control: private, no-store`); o endereço do provedor nunca chega ao navegador.
- **Polling**: `GET api/Billing/orders/{id}/payment` consulta o provedor no máximo a cada 30 s por pedido.
- **Pedido pendente**: `POST api/Billing/orders/{id}/cancel` cancela uma primeira cobrança ou um upgrade pendente; renovações só são canceladas junto com a assinatura (`400`).
- **O plano só é liberado** depois que a API relê a cobrança no provedor e confere situação e valor; o corpo do aviso nunca é confiável. Valor diferente do pedido leva o pedido para `review` sem liberar o plano.
- **Dados sensíveis**: número do cartão, CVV e dados do titular nunca são gravados nem registrados em log; rotas com cartão ou CPF/CNPJ têm `[SensitivePayload]`. CPF/CNPJ aparece mascarado nas respostas.

### Wizard de contratação

Desde a feature 018, `/account/plan/checkout` (`Pages/CheckoutPage`) é um wizard de 5 passos. O estado fica **só na URL** (nada em `localStorage`/`sessionStorage`; os dados do cartão ficam apenas no formulário). Especificação visual em [`design/payment-wizard.md`](design/payment-wizard.md).

| Parâmetro | Valores | Observação |
|---|---|---|
| `plan` | `basic`, `business`, `enterprise` | Ausente com `order`: vem do pedido |
| `step` | `plan`, `payer`, `method`, `payment`, `done` | Corrigido pela guarda de passos |
| `method` | `saved_card`, `credit_card`, `pix`, `boleto` | Escolhido no passo `method` |
| `order` | id do pedido | Existe depois de gerar a cobrança ou ao pagar um pedido pendente |

| # | Passo | Conteúdo | Ações |
|---|---|---|---|
| 1 | `plan` | Plano, preço, recursos e prévia (crédito da troca, valor a pagar agora) | Continuar; "Trocar plano" → `/account/plan/change` |
| 2 | `payer` | Nome e CPF/CNPJ; com cadastro válido, resumo com "Editar" | Voltar; Continuar (salva com `PUT api/Billing/profile`) |
| 3 | `method` | Cartão salvo (se houver), novo cartão, PIX, boleto. **Nada é cobrado** | Voltar; Continuar |
| 4 | `payment` | Cartão novo: formulário + "Pagar". Cartão salvo: confirmação + "Pagar". PIX/boleto: botão "Gerar", que chama `POST api/Billing/subscription` e troca a URL para `order={id}` (com `replace`); depois aparece o QR Code ou a linha digitável, com polling | Voltar (só antes de gerar a cobrança); "Cancelar cobrança" só com `canCancel`; em renovação, link "Cancelar assinatura" → `/account/plan/cancel` |
| 5 | `done` | Sucesso, novo plano e próxima renovação | "Ir para o painel"; "Ver meu plano" |

Regras:

- **PIX e boleto só nascem no passo `payment`**: navegar entre passos nunca cria cobrança. Recarregar a página com `order` reabre a mesma cobrança, sem gerar outra.
- Cada avanço entra no histórico do navegador (o Voltar do navegador volta um passo). A **guarda de passos** (`resolveStep`, `Pages/CheckoutPage/wizardState.ts`) corrige com `replace` um acesso direto a um passo adiantado: sem plano válido → `/account/plan/change`; sem dados de cobrança → `payer`; sem forma de pagamento → `method`; `payment` de PIX/boleto sem `order` → `method`; pedido pago → `done`.
- `?order={id}` sem `plan` entra direto em `payment`, com os passos 1 a 3 marcados como concluídos. Pedido expirado ou cancelado volta para `method`, sem `order`.
- O resumo do pedido fica ao lado (telas largas) ou acima (telas estreitas). O stepper marca o passo atual com `aria-current="step"` e o foco vai para o título a cada passo.

### Páginas de ação

Nenhuma ação de plano ou pagamento usa modal nem diálogo de confirmação: cada uma é uma página com breadcrumb (Painel › Meu plano › {página}) e link "Voltar para meu plano". Ao terminar, voltam para `/account/plan` com um aviso de sucesso.

| Rota | O que faz |
|---|---|
| `/account/plan/checkout?order={id}` | Pagar um pedido pendente (o wizard abre no passo `payment`) |
| `/account/plan/change` (`?plan=`) | Grade de planos com o atual marcado. Plano maior → wizard. Plano menor ou Gratuito → confirmação na mesma página (`?plan=x&step=confirm`) com a data em que passa a valer. Com mudança agendada, o plano atual mostra "Desfazer mudança" |
| `/account/plan/card` (`?step=card\|done`) | Trocar o cartão da assinatura em 2 passos: cartão + titular → concluído |
| `/account/plan/payer` (`?return=`) | Editar nome e CPF/CNPJ; ao salvar, volta para `return` (padrão `/account/plan`) |
| `/account/plan/cancel` | Confirmação do cancelamento: até quando o plano vale e o que se perde; "Cancelar assinatura" / "Manter plano" |

Links antigos `/account/plan?plan=x` redirecionam (com `replace`) para `/account/plan/change?plan=x`.

---

## Cartão salvo

- Com consentimento (`saveCard: true`), a conta guarda **um** cartão: só a referência do provedor, cifrada com `Security__SecretEncryptionKey`, mais bandeira e 4 últimos dígitos (`user_saved_cards`). O número do cartão nunca é guardado.
- Se não for possível salvar, a compra segue normalmente e a resposta traz `cardSaved: false` com `cardSavedMessage`.
- `GET api/Billing/saved-card` mostra `{ brand, last4, createdAt }` (ou `card: null`); `DELETE` remove. Assinaturas ativas continuam com o cartão que já usam.
- `PUT api/Billing/subscription/card` troca o cartão das próximas cobranças de uma assinatura no cartão (cartão digitado ou o salvo).
- Trocar o CPF/CNPJ em `PUT api/Billing/profile` **apaga** o cartão salvo.
- Sem cartão salvo, `useSavedCard: true` responde `400` `saved_card_unavailable`.

---

## Troca de plano e cancelamento

| Ação | Como | Efeito |
|---|---|---|
| Upgrade (plano mais caro) | `POST api/Billing/subscription` com o novo `planKey` | Cobra `max(preço novo − crédito, Payments:MinimumChargeBrl)`. Crédito = valor pago × dias restantes ÷ 30 (truncado); zero se a conta estiver inadimplente. Na confirmação, o novo plano vale na hora e abre um período novo de 30 dias. A renovação seguinte já sai com o preço cheio |
| Prévia | `GET api/Billing/plan/preview?planKey=` | `changeKind` (`upgrade`/`downgrade`/`same`), `listAmount`, `prorationCredit`, `prorationDays`, `totalAmount`, `minimumApplied`, `effectiveAt`, `nextChargeAmount`, `nextChargeDate`. Calculada no servidor |
| Downgrade | `PUT api/Billing/plan { planKey }` com plano mais barato pago | Agendado (`scheduledPlanKey`) para o fim do período; a próxima cobrança sai com o preço novo |
| Voltar ao Gratuito | `PUT api/Billing/plan { planKey: "free" }` | Cancelamento no fim do período (`cancelAtPeriodEnd: true`) |
| Desfazer | `PUT api/Billing/plan` com o **plano atual** | Desfaz a troca agendada ou o cancelamento ("Manter assinatura") |
| Plano mais caro por `PUT plan` | — | `402` `payment_required` (upgrade exige pagamento) |
| Cancelar | `DELETE api/Billing/subscription` | Nada mais é cobrado; o plano vale até `planRenewsAt`. A mensalidade seguinte já gerada e não paga é removida no provedor e marcada como cancelada. Sai o e-mail `subscription-canceled` |

Assinatura cancelada (pelo `DELETE` ou pelo Gratuito agendado) **não tem tolerância**: no fim do período pago a conciliação marca a assinatura como `canceled`, devolve a conta ao Gratuito e envia `plan-downgraded`.

```mermaid
stateDiagram-v2
    [*] --> pending: POST subscription
    pending --> active: 1º pagamento aplicado
    pending --> failed: recusado / expirado / cancelado
    active --> overdue: renovação vencida sem pagamento
    overdue --> active: pagamento aplicado
    active --> canceled: cancelamento no fim do período
    active --> replaced: upgrade aplicado (nova assinatura)
    canceled --> [*]
    failed --> [*]
    replaced --> [*]
```

---

## Renovação, inadimplência e tolerância

- **Cartão**: o provedor cobra a renovação automaticamente no cartão da assinatura.
- **PIX/boleto**: a cobrança da renovação é gerada e o organizador recebe `payment-pending` com o link da página do plano.
- **Pagamento em dia** (inclusive adiantado): continua o período (o novo fim é contado a partir do fim anterior), e sai `payment-confirmed`.
- **Vencida sem pagamento**: a assinatura fica `overdue` (`overdue: true` em `GET subscription`), sai `payment-overdue` com a data limite da tolerância e, `Payments:OverdueSecondNoticeDays` (3) dias depois, um lembrete (`reminder`). Os recursos continuam liberados por `Payments:GraceDays` (7) dias depois de `plan_renews_at`.
- **Tolerância esgotada**: o plano efetivo vira Gratuito na hora (cálculo na leitura, sem depender de job); a conciliação grava a volta e envia **um** `plan-downgraded`. Nada é apagado ou despublicado.
- **Voltou a pagar**: quando um pagamento é aplicado, o plano volta e os membros do time recuperam o acesso (o vínculo e as permissões nunca foram apagados).

### Mensalidade gerada com antecedência

Desde a feature 019. O provedor gera a cobrança da mensalidade seguinte (pedido `renewal` pendente) logo depois da criação ou do pagamento da assinatura, bem antes do vencimento. Não é cobrança em dobro: é a próxima mensalidade. Para não confundir o organizador, a situação dessa renovação é **derivada na leitura** a partir do vencimento (sem status novo nem migration), com a janela `Payments:RenewalNoticeDays` (padrão **5** dias):

```mermaid
stateDiagram-v2
    direction LR
    [*] --> AVencer: renovação gerada (pendente)
    AVencer --> VenceEmBreve: hoje + RenewalNoticeDays >= vencimento
    VenceEmBreve --> EmAtraso: vencimento passou sem pagamento
    AVencer --> Paga: "Pagar adiantado"
    VenceEmBreve --> Paga: pagamento
    EmAtraso --> Paga: pagamento na tolerância
    EmAtraso --> Gratuito: tolerância esgotada
    AVencer: Vence em {data} (upcoming)
    VenceEmBreve: Vence em breve
    EmAtraso: Em atraso (overdue)
```

| Situação | Regra | O que o organizador vê | API |
|---|---|---|---|
| **A vencer** | Renovação pendente com vencimento **> hoje + `RenewalNoticeDays`** | Nenhum alerta. Histórico com o rótulo "Vence em {data}" (nunca "Aguardando pagamento"; o mesmo rótulo vale dentro da janela até o vencimento) e a ação "Pagar adiantado"; o card da próxima cobrança mostra data, valor e "Pagar adiantado" | `upcoming: true`; **fora** de `pendingOrderId`; alimenta `nextDueDate`, `nextChargeAmount` e `nextChargeOrderId` |
| **Vence em breve** | Pendente, vencimento dentro da janela e ainda não vencido | Aviso "Sua mensalidade vence em {data}" na página do plano e no dashboard, com o link para pagar (nunca "Pagamento pendente") | `upcoming: false`; entra em `pendingOrderId`; continua em `nextChargeOrderId` |
| **Em atraso** | Vencimento passou sem pagamento | Fluxo de atraso e tolerância de sempre (acima), sem mudança de regra | `overdue: true` |

Regras:

- **Pagar adiantado**: abre `/account/plan/checkout?order={nextChargeOrderId}` no passo **Pagamento**. O pagamento estende o período como uma renovação paga em dia.
- **"Cancelar cobrança" só com `canCancel`**: o servidor marca `canCancel: true` apenas em pedido pendente que **não** é renovação (a primeira cobrança de uma assinatura ou de um upgrade). O frontend não repete a regra, só lê o campo. Uma renovação não se cancela isoladamente (`POST api/Billing/orders/{id}/cancel` → `400`): no passo **Pagamento** de uma renovação aparece o link "Cancelar assinatura" para `/account/plan/cancel`. Qualquer recusa ao cancelar aparece na tela com a mensagem do servidor.
- **Cancelar a assinatura** remove no provedor a mensalidade seguinte ainda não paga e a marca como cancelada; um **upgrade** cancela as renovações pendentes da assinatura anterior.
- Contas que já tinham a renovação antecipada passam a ver o comportamento novo no primeiro acesso depois do deploy, sem ação do organizador e sem perder a mensalidade seguinte.

---

## Webhook e conciliação

### Webhook

`POST api/webhooks/payments` (anônimo, fora do envelope do painel) recebe os avisos do provedor:

- Autenticado pelo header `asaas-access-token`, comparado em tempo constante com `Asaas__WebhookToken`. Token ausente ou errado → `401` sem processar.
- Corpo de até 256 KB; nunca é gravado nem registrado em log (logs só com ids e resultado).
- Idempotente: cada evento é registrado em `payment_events` (id do evento único); duplicados respondem `200` sem processar. Respostas não-2xx pausariam a fila do provedor, por isso um aviso autenticado sempre recebe `200` depois de registrado.
- Só eventos `PAYMENT_*` com id de cobrança são processados. O pedido é achado pelo id da cobrança ou pela assinatura, e a cobrança é **relida no provedor** antes de qualquer efeito.

### Conciliação

O `PaymentReconciliationService` (hosted service da API) cobre avisos perdidos e o ambiente local sem URL pública:

| Rodada | Quando | O que faz |
|---|---|---|
| Frequente | 1 min depois da subida e a cada **10 min** | Relê no provedor os pedidos pendentes há mais de 5 min, aplica trocas agendadas e cancelamentos no fim do período, devolve ao Gratuito as contas com tolerância esgotada |
| Diária | A partir das **06:00 UTC** | Cobranças do provedor sem pedido local, reaplica data e valor da próxima cobrança, envia o 2º aviso de atraso |

Cada item roda no próprio escopo e com o próprio tratamento de erro, em lotes de 200. Todo efeito é protegido no banco (aplicação condicional em `orders.applied_at`, transições de status condicionais, volta ao Gratuito e lembrete marcados uma vez), então várias réplicas e reinícios nunca repetem uma troca de plano nem um e-mail.

---

## E-mails

Todos ao **organizador**, em pt, com os modelos de `backend/Viralt.Infra/EmailTemplates/pt/` (veja [`EMAILS.pt-BR.md`](EMAILS.pt-BR.md#plano-e-pagamento)). O link de cada um abre `/account/plan`. Os e-mails não citam o provedor.

| Modelo | Quando |
|---|---|
| `payment-confirmed` | Pagamento confirmado: primeira cobrança, upgrade ou renovação |
| `payment-pending` | Cobrança de renovação por PIX/boleto gerada |
| `payment-overdue` | Renovação vencida sem pagamento; lembrete após 3 dias |
| `plan-downgraded` | Conta voltou ao Gratuito no fim da cobertura paga |
| `subscription-canceled` | Assinatura cancelada pelo dono |

O provedor é configurado com as notificações dele desligadas: só o Viralt envia e-mail. Falha de envio é registrada e nunca desfaz o pagamento.

---

## MCP

Três ferramentas **só de leitura** (veja [`MCP.pt-BR.md`](MCP.pt-BR.md#plano-e-pagamentos)):

| Ferramenta | Rota |
|---|---|
| `billing_plans_list` | `GET api/Billing/plans` |
| `billing_subscription_get` | `GET api/Billing/subscription` (inclui `nextChargeOrderId`; `pendingOrderId` sem renovações a vencer) |
| `billing_orders_list` | `GET api/Billing/orders` (cada pedido com `upcoming` e `canCancel`) |

Contratar, pagar, trocar plano, cancelar, dados de cobrança, cartão salvo, PDF do boleto e cancelamento de pedido ficam fora do MCP (sessão do painel; listados em `ToolRouteMap.Excluded`). Como todo uso de token exige plano com MCP, essas ferramentas só funcionam em contas Business ou Enterprise.

---

## Endpoints

Todas as rotas agem só sobre a **conta de quem chama** (pedido de outra conta → `404`) e exigem e-mail confirmado (feature 016), exceto as anônimas. "Interativo" = sessão do painel (JWT); token de acesso pessoal recebe `403` `INTERACTIVE_SESSION_REQUIRED`. Rotas marcadas com **RL** usam a policy de rate limit **`payment`** (10 por minuto por IP; o limitador roda antes da autenticação).

| Método | Rota | Auth | RL | Descrição |
|---|---|---|---|---|
| GET | `api/Billing/plans` | anônimo | | `{ plans: [{ key, name, price, highlight, limits: { campaigns, brands, team, allSocialActions, mcp, viraltBadge } }], payments: { enabled, methods, minimumChargeBrl } }` (`null` = ilimitado) |
| GET | `api/Billing/subscription` | JWT ou token | | `subscription { planKey, planName, planRenewsAt, status, billingCycle, nextDueDate, nextChargeAmount, nextChargeOrderId, paymentMethod, card { brand, last4, createdAt }, scheduledPlanKey, cancelAtPeriodEnd, overdue, pendingOrderId, usage { campaigns, brands, members }, limits }`. Com renovação pendente já gerada, `nextDueDate`/`nextChargeAmount` vêm dela e `nextChargeOrderId` aponta para ela; `pendingOrderId` não traz renovação a vencer |
| GET | `api/Billing/plan/preview?planKey=` | JWT ou token | | Prévia da troca (veja acima) |
| POST | `api/Billing/subscription` | interativo | RL | Nova assinatura ou upgrade → `201` com `payment` |
| PUT | `api/Billing/plan` | interativo | RL | Downgrade / Gratuito agendado; plano atual desfaz |
| DELETE | `api/Billing/subscription` | interativo | RL | Cancela; vale até `planRenewsAt` |
| PUT | `api/Billing/subscription/card` | interativo | RL | Troca o cartão das próximas cobranças |
| GET | `api/Billing/profile` | interativo | | `{ name, cpfCnpj }` (mascarado) |
| PUT | `api/Billing/profile` | interativo | RL | Salva nome e CPF/CNPJ; CPF/CNPJ novo apaga o cartão salvo |
| GET / DELETE | `api/Billing/saved-card` | interativo | | Cartão salvo `{ brand, last4, createdAt }` ou `null` / remove |
| GET | `api/Billing/orders?skip&take` | JWT ou token | | `{ items: [{ orderId, kind, planKey, amount, paymentMethod, status, dueDate, paidAt, createdAt, upcoming, canCancel }], hasMore }` (`take` padrão 20, máximo 100) |
| GET | `api/Billing/orders/{orderId}/payment` | JWT ou token | | Situação + PIX/boleto (polling); `payment` traz `kind` (`subscription`, `upgrade`, `renewal`), `upcoming` e `canCancel` |
| GET | `api/Billing/orders/{orderId}/boleto.pdf` | JWT ou token | | PDF do boleto servido pela API |
| POST | `api/Billing/orders/{orderId}/cancel` | interativo | RL | Cancela pedido pendente com `canCancel` (renovação → `400`: cancele a assinatura) |
| POST | `api/webhooks/payments` | header `asaas-access-token` | | Avisos do provedor |

Mudanças em rotas existentes:

- `api/Brand/list`: `max` = limite de marcas do plano (`null` = ilimitado).
- `api/Team` (GET): `maxMembers` = `null` (ilimitado) e `teamIncluded: bool`.
- `api/Team/memberships`: cada time traz `ownerPlan` e `suspended: bool` (dono sem time no plano → membro sem acesso).
- GraphQL público `campaign(slug)` e admin `campaigns`/`campaignById`: `showViraltBadge`.

---

## Códigos de erro

| HTTP | `code` | Quando |
|---|---|---|
| 400 | — | Dado inválido, plano inexistente, mesmo plano, valor abaixo do mínimo |
| 400 | `billing_profile_required` | Primeiro PIX/boleto sem nome e CPF/CNPJ: chame `PUT api/Billing/profile` |
| 400 | `saved_card_unavailable` | `useSavedCard` sem cartão salvo |
| 402 | `payment_refused` | Cartão recusado (o plano não muda) |
| 402 | `payment_required` | `PUT api/Billing/plan` para plano mais caro |
| 403 | `PLAN_LIMIT_REACHED` | Ação acima do limite do plano (com `limit`, `current`, `max`, `requiredPlan`) |
| 403 | `EMAIL_NOT_CONFIRMED` / `INTERACTIVE_SESSION_REQUIRED` | Regras existentes |
| 409 | `payment_pending` | Já existe cobrança pendente do mesmo plano e forma (o corpo traz o `payment`) |
| 409 | `subscription_pending` | Outra assinatura aguarda o primeiro pagamento (`pendingOrderId`) ou há pagamento em andamento |
| 429 | — | Policy `payment` (10/min por IP) |
| 503 | `payments_unavailable` | Pagamento desligado (sem chave do provedor) |

As mensagens são fixas (`BillingMessages`): mensagens do provedor nunca chegam ao usuário.

Removidos pela feature: `BRAND_LIMIT_REACHED` (virou `PLAN_LIMIT_REACHED` com `limit: brands`) e `TEAM_FULL` (time ilimitado nos pagos).

---

## Dados

Migration única **`Plans`**.

```mermaid
erDiagram
    users ||--o{ subscriptions : "uma não cancelada por vez"
    users ||--o{ orders : "histórico"
    subscriptions ||--o{ orders : "1ª cobrança, renovações, upgrade"
    users ||--o| user_saved_cards : "um cartão"
    orders ||--o{ payment_events : "avisos (por id da cobrança)"
```

| Tabela / coluna | Conteúdo |
|---|---|
| `users.plan_key` | `free` (padrão), `basic`, `business`, `enterprise` |
| `users.plan_renews_at` | Fim da cobertura paga (`null` no Gratuito) |
| `users.cpf_cnpj`, `users.billing_name` | Dados do pagador (CPF/CNPJ só dígitos, DV validado, mascarado nas respostas e logs) |
| `users.gateway_customer_id` | Cliente no provedor (nunca exposto) |
| `subscriptions` | Plano, ciclo `monthly`, status (`pending`, `active`, `overdue`, `canceled`, `replaced`, `failed`), valor, forma de pagamento, período atual, próxima cobrança, `scheduled_plan_key`, `cancel_at_period_end` |
| `orders` | `kind` (`subscription`, `renewal`, `upgrade`), plano, valor, forma, situação, vencimento, dados de PIX/boleto, `applied_at` (aplicação única), `paid_at` |
| `payment_events` | Id do evento (único), evento, id da cobrança, recebimento, processamento e resultado; sem o corpo |
| `user_saved_cards` | Referência cifrada, bandeira, 4 últimos dígitos |

Removidos: `Brands:MaxPerUser` / `BrandSettings` e `Teams:MaxMembers` (com as variáveis `BRANDS_MAX_PER_USER` / `TEAMS_MAX_MEMBERS`).

Ativar manualmente um plano numa conta é um `UPDATE` em `users.plan_key` / `plan_renews_at`, feito só com confirmação explícita do responsável.

---

## Configuração

Sem a chave do provedor, o pagamento fica **desligado**: a API sobe normalmente, `payments.enabled = false`, a tabela mostra "Pagamento indisponível no momento" e as rotas que cobram respondem `503` `payments_unavailable`.

| Configuração da API | Variável local (`.env`) | Produção | Descrição |
|---|---|---|---|
| `Asaas__Environment` | fixo `Sandbox` no `docker-compose.yml` | derivado da chave pela pipeline (Secret `viralt-api-secrets`) | Ambiente do provedor. A API recusa chave que não combine com o ambiente |
| `Asaas__ApiKey` | `VIRALT_PAYMENT_API_KEY` | secret `VIRALT_PAYMENT_API_KEY` | Chave da API (**secret**; `$aact_hmlg_…` no Sandbox, `$aact_prod_…` em produção) |
| `Asaas__WebhookToken` | `VIRALT_PAYMENT_WEBHOOK_TOKEN` | secret `VIRALT_PAYMENT_WEBHOOK_TOKEN` | Token do webhook (**secret**, obrigatório com a chave; `openssl rand -hex 32`) |
| `Security__SecretEncryptionKey` | `VIRALT_SECRET_ENCRYPTION_KEY` | secret `VIRALT_SECRET_ENCRYPTION_KEY` | Chave de cifragem do cartão salvo (**secret**, base64 de 32 bytes; `openssl rand -base64 32`). Trocá-la torna ilegíveis os cartões salvos |
| `Asaas__ApiUrl`, `Asaas__UserAgent`, `Asaas__TimeoutSeconds` | `PAYMENT_*` (opcionais) | configmap (`ApiUrl` omitido) | Endereço (vazio = padrão do ambiente), User-Agent (`Viralt`) e timeout (30 s) |
| `Payments__PixExpirationHours` | `PAYMENTS_PIX_EXPIRATION_HOURS` | `24` | Validade do PIX |
| `Payments__BoletoDueDays` | `PAYMENTS_BOLETO_DUE_DAYS` | `3` | Vencimento do boleto |
| `Payments__PlanPeriodDays` | `PAYMENTS_PLAN_PERIOD_DAYS` | `30` | Período usado no crédito proporcional |
| `Payments__GraceDays` | `PAYMENTS_GRACE_DAYS` | `7` | Tolerância depois de `plan_renews_at` |
| `Payments__RenewalNoticeDays` | `PAYMENTS_RENEWAL_NOTICE_DAYS` | `5` | Janela de aviso da mensalidade: renovação pendente com vencimento além de hoje + N dias aparece como "Vence em {data}" (sem alerta); dentro dela aparece "Sua mensalidade vence em {data}". Mínimo 0 |
| `Payments__OverdueSecondNoticeDays` | `PAYMENTS_OVERDUE_SECOND_NOTICE_DAYS` | `3` | Dias até o lembrete de atraso |
| `Payments__MinimumChargeBrl` | `PAYMENTS_MINIMUM_CHARGE_BRL` | `5.00` | Valor mínimo de um upgrade |

- **Local** (Docker via WSL2): use **somente** as chaves do Sandbox nas variáveis `VIRALT_*` do `.env` (veja `.env.example`). Sem URL pública, o webhook não chega: a conciliação e o polling confirmam os pagamentos.
- **Produção**: os secrets ficam no environment `production` do GitHub e viram o Secret `viralt-api-secrets` no cluster (`.github/workflows/deploy-prod.yml`). São opcionais (sem eles, pagamento desligado), mas, se existirem, a pipeline **falha** quando `VIRALT_PAYMENT_API_KEY` não começa com `$aact_prod_` nem `$aact_hmlg_` (com a do Sandbox, as cobranças em produção são de teste), quando falta `VIRALT_PAYMENT_WEBHOOK_TOKEN` e quando `VIRALT_SECRET_ENCRYPTION_KEY` existe mas não é base64 de 32 bytes. Sem `VIRALT_SECRET_ENCRYPTION_KEY`, a pipeline só avisa: o pagamento funciona, mas salvar o cartão fica indisponível. As mensagens citam o nome do secret, nunca o valor.
- ⚠️ Nunca versione chave, token ou chave de cifragem, e nunca use a chave do Sandbox em produção (nem a de produção localmente). Criar os secrets de produção exige a confirmação do responsável pela conta.

---

## Passo manual: cadastrar o webhook

O webhook **não** é criado pelo código nem pela pipeline. Depois do primeiro deploy com `VIRALT_PAYMENT_API_KEY` e `VIRALT_PAYMENT_WEBHOOK_TOKEN`, o responsável pela conta do provedor cadastra no painel do Asaas (produção), em Integrações > Webhooks:

| Campo | Valor |
|---|---|
| URL | `https://viralt.site/api/webhooks/payments` |
| Token de autenticação | O mesmo valor do secret `VIRALT_PAYMENT_WEBHOOK_TOKEN` |
| Versão da API | v3 |
| Eventos | Cobranças (`PAYMENT_*`) |
| Fila | Ativa |
| E-mail de erro | Um e-mail da equipe (o provedor avisa quando a fila é pausada) |

Conferência:

1. Um `POST` sem o header (`curl -X POST https://viralt.site/api/webhooks/payments`) deve responder `401`.
2. Um pagamento de teste deve aparecer como `200` no histórico de envios do webhook e liberar o plano.
3. Se a fila for pausada por erros, corrija a causa e reative-a no painel; enquanto isso, a conciliação de 10 em 10 minutos continua aplicando os pagamentos.

Para testar com o Sandbox fora do ambiente local, cadastre um webhook no Sandbox com uma URL pública da API e o valor de `VIRALT_PAYMENT_WEBHOOK_TOKEN`.

---

## Referência para desenvolvimento

| Assunto | Onde |
|---|---|
| Catálogo, códigos e DTOs | `backend/Viralt.DTO/Billing/` (`PlanCatalog`, `BillingCodes`, `PlanLimitKinds`, `PaymentInfo`, `SubscriptionInfo`) |
| Configuração | `backend/Viralt.DTO/Settings/PaymentSettings.cs`, `AsaasSettings.cs` |
| Plano efetivo | `backend/Viralt.Domain/Services/PlanService.cs` |
| Limites | `backend/Viralt.Domain/Services/PlanLimitService.cs` (chamado por `CampaignService`, `BrandService`, `TeamService`/`TeamInviteService`, `AccessTokenService`, `CampaignEntryService`, `AccessService`) |
| Cobrança | `backend/Viralt.Domain/Services/BillingService.cs` |
| Aplicação do pagamento | `backend/Viralt.Domain/Services/PaymentApplyService.cs` |
| Webhook | `backend/Viralt.API/Controllers/PaymentWebhookController.cs`, `backend/Viralt.Domain/Services/PaymentWebhookService.cs` |
| Conciliação | `backend/Viralt.API/Services/PaymentReconciliationService.cs`, `backend/Viralt.Domain/Services/PaymentReconciliationService.cs` |
| Endpoints | `backend/Viralt.API/Controllers/BillingController.cs`; policy `payment` em `backend/Viralt.Application/Startup.cs` |
| Token com plano sem MCP | `backend/Viralt.API/Auth/PersonalAccessTokenHandler.cs` |
| E-mails | `backend/Viralt.Infra/EmailTemplates/pt/payment-*`, `plan-downgraded`, `subscription-canceled`; `EmailNotificationService` |
| MCP | `backend/Viralt.Mcp/Tools/BillingTools.cs`, `ToolRouteMap.cs` |
| Frontend | `frontend/src/Pages/HomePage/PricingSection.tsx`, `Pages/AccountPlanPage/`, `Pages/CheckoutPage/` (wizard: `useCheckoutWizard.ts`, `wizardState.ts`, `steps/`), `Pages/PlanChangePage/`, `Pages/CardChangePage/`, `Pages/PayerEditPage/`, `Pages/CancelSubscriptionPage/`, `Components/billing/` |
| Design do wizard e das páginas de ação | `docs/design/payment-wizard.md`, `specs/018-payment-wizard-dashboard/` |
| Especificação | `specs/017-asaas-plans/` (spec, plan, data-model, `contracts/api-billing.md`, quickstart) |
| Skills | `pagamento-asaas` (desenho), `dotnet-asaas` (integração) |
