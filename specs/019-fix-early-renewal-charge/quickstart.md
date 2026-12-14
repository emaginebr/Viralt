# Quickstart: validação da feature 019

1. Sandbox local: assine o Basic por PIX e pague pelo painel do Sandbox. Depois que a cobrança da mensalidade seguinte chegar pelo webhook:
   - `/account/plan` e `/admin` não mostram "Pagamento pendente";
   - a próxima cobrança mostra a data, cerca de 30 dias depois, e o valor;
   - no histórico, a cobrança aparece como "Vence em {data}", com "Pagar adiantado" e sem "Cancelar cobrança".
2. Altere o vencimento da renovação no banco local para daqui a 3 dias. O aviso "Sua mensalidade vence em {data}" deve aparecer com o link de pagamento.
3. Abra `/account/plan/checkout?order={renovação}`. Não deve aparecer "Cancelar cobrança", e deve aparecer "Cancelar assinatura".
4. Produção, depois do deploy: a conta afetada não mostra mais o alerta, e a renovação aparece "Vence em {data}".
