# Contrato de UI: rotas e telas (feature 018)

Todas as rotas ficam dentro de `RequireAuth`. **Nenhuma `Modal` do `Components/ui` pode ser usada nessas telas.** O `ConfirmProvider` também não pode ser usado: a confirmação é sempre uma página ou um passo.

## Wizard: `/account/plan/checkout`

Query: `plan`, `step`, `method`, `order` (data-model.md).

| # | step | Conteúdo | Ações |
|---|---|---|---|
| 1 | `plan` | plano escolhido, preço, recursos, preview (crédito da troca, valor a pagar agora) | Continuar; "Trocar plano" → `/account/plan/change` |
| 2 | `payer` | `PayerForm`; com perfil válido, resumo com "Editar" inline | Voltar, Continuar (salva o perfil) |
| 3 | `method` | opções: cartão salvo (se houver), novo cartão, PIX, boleto | Voltar, Continuar |
| 4 | `payment` | cartão: `CreditCardForm` + Pagar; salvo: confirmação + Pagar; PIX/boleto: "Gerar" → `OrderPaymentView` (QR/linha, polling) | Voltar (só antes de gerar a cobrança); "Cancelar cobrança" (pedido pendente) |
| 5 | `done` | sucesso, novo plano, próxima renovação | "Ir para o painel", "Ver meu plano" |

- O `CheckoutStepper` tem 5 passos e `aria-current="step"`. O foco vai para o título a cada passo.
- O resumo do pedido (`OrderSummary`) fica sempre visível ao lado (≥ lg) ou acima (< lg).
- `?order={id}` sem `plan` entra direto em `payment`, com o stepper marcando 1 a 3 como concluídos.

## Páginas de ação

| Rota | Substitui | Conteúdo |
|---|---|---|
| `/account/plan/change` (`?plan=`) | `ChangePlanModal` | grade de planos (atual marcado). Um plano maior vai para o wizard. Um plano menor ou `free` vai para o passo de confirmação na mesma página (`?plan=x&step=confirm`), com a data de vigência e o botão "Confirmar". O plano atual com mudança agendada mostra "Desfazer mudança". |
| `/account/plan/card` (`?step=card\|done`) | `ChangeCardModal` | wizard de 2 passos: cartão + titular → concluído. Ao terminar, volta para `/account/plan` com toast. |
| `/account/plan/payer` (`?return=`) | modal do pagador | `PayerForm`; ao salvar, volta para `return` (padrão `/account/plan`) |
| `/account/plan/cancel` | confirmação de cancelamento | explica até quando o plano vale e o que se perde; "Cancelar assinatura" / "Manter plano" |

Todas as páginas têm um `Breadcrumb` (Painel › Meu plano › {página}) e um link "Voltar para meu plano".

## `/account/plan`

- Os botões e links levam às rotas acima. Não sobra nenhum estado de modal.
- `?plan=x` redireciona (`replace`) para `/account/plan/change?plan=x`.
- O alerta de pagamento pendente e a linha "Pagar" / "Ver cobrança" do histórico levam a `/account/plan/checkout?order={id}`.

## Dashboard: `/admin` (DashboardPage)

A página é montada nesta ordem:

1. **Boas-vindas**:
   - "Bem-vindo(a), {primeiro nome}" e um subtítulo contextual;
   - sem campanhas: "Crie sua primeira campanha" (CTA);
   - com campanhas: "Você tem X campanhas ativas e Y novos participantes nos últimos N dias".
2. **Alerta de cobrança**: aparece quando `status` é pending ou overdue, ou quando há `pendingOrderId`. Tem link para o wizard com `order`.
3. **Plano e limites**:
   - nome do plano, situação e próxima renovação, com link "Gerenciar plano" e "Fazer upgrade" (se não for Enterprise);
   - campanhas e marcas como "X de Y", com barra; ≥ 80% em warning, ≥ 100% em destructive com CTA; `null` aparece como "Ilimitado";
   - membros do time;
   - time, MCP e ações sociais do Instagram como incluído ou indisponível, com o plano necessário e link para `/#planos`.
4. **Estatísticas gerais**:
   - seletor 7/30/90 dias;
   - cartões de totais: campanhas ativas, participantes, novos no período, pontos, indicações, visualizações;
   - gráfico diário de cadastros (`Components/charts`, com tabela de dados equivalente);
   - tabela por tipo de tarefa (nome do tipo via `entryActionCatalog`);
   - top 5 campanhas com link para `/campaigns/{id}`.
5. **Atalhos** existentes.

Estados:
- Skeleton por bloco.
- Um erro nas estatísticas não esconde os blocos 1 a 3 e mostra "Tentar novamente".
- O fuso enviado é o do navegador, `Intl.DateTimeFormat().resolvedOptions().timeZone`.

i18n: todas as chaves novas em pt, en e es.
