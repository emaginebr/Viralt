# Quickstart: validar o MCP e os tokens

Pré-requisitos: stack Docker local (WSL2) com `viralt-db`, `viralt-api` (5000), `viralt-app` (3000) e
`viralt-mcp` (5100) — `docker compose up -d --build` em `/mnt/c/repos/Viralt`; conta
`demo@viralt.local` / `Demo1234!`. Scripts em node (nunca python) no scratchpad.

## 1. Tokens no painel

1. Entrar, abrir Conta → Tokens de acesso. Conferir "Como usar" com `http://localhost:5100/mcp`.
2. Criar "teste" com 30 dias → valor `vrt_pat_…` (51 caracteres) aparece uma vez; os blocos já trazem o
   valor. Fechar e recarregar → só `vrt_pat_XXXX`.
3. Tentar data passada e > 1 ano → recusado. Criar até 10 ativos → 11º recusado.

## 2. MCP direto (sem assistente)

```bash
npx @modelcontextprotocol/inspector   # Transport: Streamable HTTP, URL http://localhost:5100/mcp,
                                      # Header Authorization: Bearer <token>
```

- `tools/list` mostra todas as ferramentas do contrato com anotações (leitura / destrutiva).
- `campaigns_list` → só campanhas da conta demo.
- Sem cabeçalho → 401; token inventado → 401 `TOKEN_INVALID`.

## 3. Fluxo completo pelo MCP (SC-003)

`campaign_create` → `entry_create` ×3 (site, pergunta, diária) → `prize_create` ×2 →
`campaign_set_published` → abrir `http://localhost:3000/c/{slug}`; inscrever 2 participantes na página;
`participants_leaderboard`; `winners_draw` (1); `winner_notify`; conferir no painel.

## 4. Isolamento (SC-004)

Criar 2ª conta com campanha; com o token da conta demo chamar cada ferramenta que recebe id usando ids
da 2ª conta → `NOT_FOUND` em todas, nada alterado.

## 5. Revogação, expiração e bloqueio (SC-005)

- Revogar no painel → próxima chamada 401.
- Ajustar `expires_at` no banco para o passado → 401; situação "Expirado" na lista.
- `expires_at` = agora + 6 dias → em até 1 h chega o e-mail de aviso (ver logs/MailerSend), só uma vez.
- 61 chamadas em 1 min com o mesmo token → 429 com `Retry-After`; 10 tokens inválidos → IP bloqueado.
- Token no `PUT api/auth/me` e `api/AccessToken/list` → 403 `INTERACTIVE_SESSION_REQUIRED`.

## 6. Segredo (SC-006)

`grep` do valor do token em logs da API e do MCP e no dump da tabela → nenhuma ocorrência.

## 7. Independência (SC-007)

`docker compose stop viralt-mcp` → painel e página pública funcionando; `start` de novo.

## 8. Assistente real

Claude Code: `claude mcp add --transport http viralt http://localhost:5100/mcp --header
"Authorization: Bearer <token>"` → pedir "liste minhas campanhas" e "crie uma campanha de teste".

## 9. Testes automatizados

```bash
cd backend && dotnet test Viralt.Tests && dotnet test Viralt.Mcp.Tests
cd frontend && npm test && npm run build
```
