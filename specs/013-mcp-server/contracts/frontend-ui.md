# Contract: tela "Tokens de acesso" (frontend)

Design visual e textos finais: `docs/design/access-tokens.md` (ux-designer, antes do código).

## Rota e navegação

- `/account/access-tokens`, dentro de `RequireAuth`; item "Tokens de acesso" no menu da conta (ao lado
  de "Editar conta" / "Trocar senha").

## Arquitetura (skill react-architecture)

- `types/accessToken.ts`: `AccessTokenInfo`, `AccessTokenInsertInfo`, `AccessTokenCreatedResult`,
  `AccessTokenListResult`, `McpSettingsInfo` (camelCase igual aos DTOs).
- `Services/accessTokenService.ts`: `getSettings`, `list`, `insert`, `revoke` (`getHeaders(true)`).
- `Contexts/AccessTokenContext.tsx` + `hooks/useAccessToken.ts`; provider registrado em `App.tsx`.
- `Pages/AccessTokenPage/` (lista, criação, "Como usar").

## Comportamento

1. Lista (tabela no desktop, cartões no celular): nome, prefixo (`font-mono`), criado em, expira em,
   último uso ("Nunca usado"), selo de situação (Ativo, Expira em breve, Expirado, Revogado), ação
   "Revogar" (só ativos) com `ConfirmProvider`. Contador "{n} de 10 ativos".
2. "Criar token" abre `Modal`: nome (1–60) e expiração por opções 7 / 30 / 90 dias / 1 ano / data
   personalizada (`input type=date`, mín. amanhã, máx. hoje + 1 ano; padrão 90 dias). Botão desabilitado
   com 10 ativos (texto explica).
3. Sucesso: o modal passa ao passo "Copie seu token": valor em campo só leitura + "Copiar", `Alert`
   "Este valor não será mostrado de novo", e os blocos de "Como usar" já preenchidos com o valor.
   Fechar o modal descarta o valor da memória.
4. "Como usar" (seção da página, sempre visível, com `Tabs`): o que é o MCP (2–3 frases + lista do que
   dá para fazer), endereço (`mcpUrl` de `getSettings`, com copiar), abas Claude Code / Claude Desktop /
   Cursor e VS Code / Outro cliente, cada uma com passo a passo e bloco `pre` + "Copiar"; exemplos de
   pedidos (≥ 5); segurança (não compartilhar, expiração curta, revogar se vazar, o token dá acesso a
   toda a conta).
5. Marcador fora do passo de criação: `SEU_TOKEN_AQUI` (traduzido por idioma).
6. Erros da API mapeados por `code` para textos i18n.

## Blocos de configuração

```bash
# Claude Code
claude mcp add --transport http viralt {mcpUrl} --header "Authorization: Bearer {token}"
```

```json
// Claude Desktop (claude_desktop_config.json)
{ "mcpServers": { "viralt": { "command": "npx",
  "args": ["-y", "mcp-remote", "{mcpUrl}", "--header", "Authorization:${VIRALT_AUTH}"],
  "env": { "VIRALT_AUTH": "Bearer {token}" } } } }
// cabeçalho via variável de ambiente: evita que o Windows quebre o argumento no espaço
// (recomendação do README do mcp-remote); funciona igual no macOS e no Linux
```

```json
// Cursor (.cursor/mcp.json) / VS Code (.vscode/mcp.json usa "servers" e "type": "http")
{ "mcpServers": { "viralt": { "url": "{mcpUrl}", "headers": { "Authorization": "Bearer {token}" } } } }
```

Outro cliente: URL `{mcpUrl}`, transporte "Streamable HTTP", cabeçalho `Authorization: Bearer {token}`.

## i18n e acessibilidade

- Chaves `access_tokens.*` em pt, en, es.
- Botões "Copiar" anunciam "Copiado" via `aria-live`; tabela com cabeçalhos; selos com texto (não só
  cor); axe 0 violações.
