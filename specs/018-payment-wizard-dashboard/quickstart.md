# Quickstart: validação da feature 018

Pré-requisitos: ambiente local (`docker-compose` via WSL, ou API + `npm run dev`) com a chave Sandbox em `.env` e uma conta confirmada com ao menos 2 campanhas e participantes.

## 1. Wizard de assinatura (US1)

1. Com uma conta Free, abra `/#planos` e escolha Basic. A URL deve ser `/account/plan/checkout?plan=basic&step=plan` e o stepper deve mostrar 5 passos.
2. Clique em Continuar e chegue a `step=payer`. Preencha os dados do pagador e clique em Continuar para ir a `step=method`.
3. Escolha PIX e Continuar para ir a `step=payment&method=pix`. Clique em "Gerar PIX". A URL deve ganhar `order={id}`.
4. Recarregue a página (F5). O mesmo QR deve aparecer, sem novo pedido em `GET api/Billing/orders`.
5. Use o Voltar do navegador a partir de `method`. Deve voltar a `payer` com os dados preenchidos.
6. Abra `?plan=basic&step=payment` direto (sem `method`). Deve corrigir para `step=method`.
7. Pague no Sandbox. O wizard deve ir sozinho para `step=done`.

## 2. Sem modais (US2)

Em `/account/plan`, acione cada ação: Pagar, Ver cobrança, Trocar cartão, Trocar de plano, Editar pagador e Cancelar assinatura. Para cada uma:

- a URL muda;
- não aparece nenhum elemento `role="dialog"`. No DevTools, `document.querySelector('[role=dialog]')` deve retornar `null`;
- o Voltar do navegador retorna a `/account/plan`.

## 3. Dashboard (US3 e US4)

1. Abra `/admin`. Devem aparecer a saudação com o primeiro nome, o plano e os limites ("1 de 1" campanhas no Free, em destaque) e o alerta, se houver cobrança pendente.
2. Confira `GET api/Dashboard/overview?days=30&tz=America/Sao_Paulo`. O `totals.participants` deve ser igual à soma de `GET api/Campaign/performance/{id}` de cada campanha.
3. Troque o período para 7 e depois 90 dias. O gráfico deve ter 7 e depois 90 pontos.
4. Com uma conta sem campanhas, as estatísticas devem mostrar o estado vazio com o CTA de criar campanha.
5. Faça login como membro de time. As estatísticas devem incluir as campanhas do dono, e os limites mostrados devem ser os do próprio plano do membro.

## 4. MCP

Chame `dashboard_get_overview` com `days: 7` e confira que a resposta é igual à do REST. `dotnet test Viralt.Mcp.Tests` deve passar (60 ferramentas, cobertura de rotas).

## 5. Automatizado

- `cd backend && dotnet test Viralt.Tests && dotnet test Viralt.Mcp.Tests`
- `cd frontend && npm test && npm run build`
