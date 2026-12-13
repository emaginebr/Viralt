# Contrato: UI

Layout pelo ux-designer em `docs/design/pricing.md` (+ mockups), sem etapa de aprovação; implementação
pelo react-developer em seguida. Textos pt/en/es; o provedor nunca aparece.

## Página principal — `#planos`
- `PricingSection` entre Features e FinalCta; link "Planos" no cabeçalho público.
- 4 cartões (Gratuito, Basic, Business em destaque "Recomendado", Enterprise): preço "R$ 49,90/mês",
  itens incluídos (✓) e não incluídos (—) na mesma ordem; empilhados no celular, 2×2 no médio, 4 lado
  a lado no largo; WCAG AA.
- Botões: Gratuito → `/account/new-account` (logado: "Plano atual" ou nada); pago → sem login:
  cadastro/login com `returnUrl=/account/plan/checkout?plan={key}`; logado: checkout; plano atual:
  "Seu plano".
- Dados de `GET api/Billing/plans`; se `payments.enabled = false`, botões pagos desabilitados com
  "Pagamento indisponível no momento".

## `/account/plan` — Plano e pagamentos (dono)
- Plano atual + uso × limites (barras campanhas/marcas, time, MCP, redes, selo).
- Próxima cobrança, forma de pagamento, cartão salvo (bandeira + final) com trocar/remover.
- Ações: trocar de plano (prévia do valor proporcional), cancelar (confirmação; vale até a data).
- Histórico de pagamentos (situação, valor, data; PIX/boleto pendente → "Ver pagamento").
- Membro de time sem conta paga própria: vê só o próprio plano; a lista de times mostra o plano do
  dono e "acesso suspenso" quando o dono está no Gratuito.

## `/account/plan/checkout?plan=` — Checkout (wizard da skill)
- Resumo do plano e do valor (prévia de upgrade), dados do pagador (nome, CPF/CNPJ; no cartão também CEP, número do endereço e celular do titular, `holderInfo`), forma de
  pagamento: cartão (`CreditCardForm`, "Salvar este cartão"), cartão salvo, PIX (QR Code + copia e
  cola + validade), boleto (linha digitável + PDF); polling até confirmar; sucesso → `/account/plan`.

## Limites no painel
- `PLAN_LIMIT_REACHED` → toast/alerta com o motivo e botão "Ver planos" (`/account/plan`).
- Lista de campanhas e de marcas: contador "1 de 1" e "Nova campanha"/"Nova marca" com aviso quando no
  limite.
- `/team`: no Gratuito, estado vazio explicando que o time é dos planos pagos.
- `/account/access-tokens`: sem MCP no plano → aviso e criação desabilitada.
- Construtor, passo de tarefas: ações Instagram 2, 53–57 com selo "Plano pago" e desabilitadas no
  Gratuito (tarefas existentes continuam editáveis).
- Menu do painel: item "Plano" (`/account/plan`).

## Páginas públicas
- `MadeWithBrand` em `/c/:slug` e `/widget/:slug` só quando `showViraltBadge`.
