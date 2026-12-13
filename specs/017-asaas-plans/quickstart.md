# Quickstart / validação: 017-asaas-plans

Local (Docker via WSL2), Asaas **sandbox** (`VIRALT_PAYMENT_API_KEY`,
`VIRALT_PAYMENT_WEBHOOK_TOKEN`, `VIRALT_SECRET_ENCRYPTION_KEY` no `.env`, preenchidos
pelo dono do projeto), migration `Plans` aplicada com `dotnet ef database update` (backup antes).
Webhook do sandbox: sem URL pública local, a conciliação/polling confirma (`GET payments/{id}`).

## 1. Tabela de preços
`/` sem login → seção Planos com 4 cartões e Business em destaque; 360 px empilhado; escolher Basic
sem login → cadastro → checkout do Basic.

## 2. Limites no Gratuito (conta nova)
1 campanha ok, 2ª → 403 `PLAN_LIMIT_REACHED` (`campaigns`); 1 marca ok, 2ª → `brands`; convite →
`team`; criar token → `mcp`; tarefa Instagram curtir (53) → `social`, "Visitar perfil" (52) e
Facebook (9) ok; página pública mostra "Feito com Viralt".

## 3. Assinar (sandbox)
- Cartão de teste aprovado → plano Basic na hora; 2ª marca ok, 4ª → `brands`; selo some.
- PIX → QR Code/copia e cola na tela; confirmar no sandbox → polling libera o plano.
- Boleto → linha digitável + PDF pela API.
- Cartão recusado → 402 `payment_refused`, plano não muda.
- Clique duplo → uma cobrança só.

## 4. Trocas
Upgrade Basic → Business: prévia com crédito proporcional, paga a diferença, MCP liberado (token
criado, `tools/list` = 59). Downgrade Business → Basic: agendado para o fim do período. Cancelar: vale
até `planRenewsAt`.

## 5. Inadimplência e time
Simular `plan_renews_at` vencido + 7 dias → conta efetiva Gratuito: nada apagado, criar acima do limite
bloqueado, membros do time → `suspended` (404 nas marcas do dono), token MCP → 403 `mcp`; voltar a
pagar → tudo volta.

## 6. Segurança
Teste de vazamento da skill: nenhum número/CVV/token de cartão, id do provedor ou nome do provedor em
banco, logs, respostas, e-mails e frontend; webhook com token errado → 401 sem processar; evento
repetido → processado uma vez.

## 7. Testes
`dotnet test Viralt.Tests`, `dotnet test Viralt.Mcp.Tests`, `npm test`, `npm run build`.
