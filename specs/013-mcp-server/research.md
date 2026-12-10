# Research: Servidor MCP do Viralt com tokens de acesso

Nenhum item ficou como NEEDS CLARIFICATION. Abaixo, as decisões técnicas.

## R1. MCP como cliente da API (sem acesso ao banco)

- **Decision**: novo projeto `backend/Viralt.Mcp` (ASP.NET Core .NET 8) que **não referencia** Domain,
  Infra nem o banco. Cada ferramenta chama a API do Viralt por HTTP (`ViraltApi__BaseUrl`, interno:
  `http://viralt-api:8080`), repassando o token pessoal recebido do cliente MCP no cabeçalho
  `Authorization: Bearer`. Referencia só `Viralt.DTO` (contratos JSON).
- **Rationale**: garante "mesmas regras, mesmos erros, mesmos limites" (FR-016) sem duplicar nada; o
  container do MCP não recebe connection string, JWT secret, chaves do S3 ou MailerSend (menor
  superfície); a API e o painel não dependem do MCP (SC-007).
- **Alternatives**: referenciar `Viralt.Application` e chamar os serviços de domínio direto (duplicaria
  a lógica que hoje está nos controllers e nos resolvers GraphQL — dono, paginação, códigos — e exigiria
  os secrets no container do MCP); MCP dentro da API (contraria "projeto e container separado").

## R2. SDK do MCP e transporte

- **Decision**: SDK oficial C# `ModelContextProtocol.AspNetCore`, transporte **Streamable HTTP** em
  `/mcp`, modo **stateless** (`WithHttpTransport(o => o.Stateless = true)` + `app.MapMcp("/mcp")`),
  ferramentas por atributos (`[McpServerToolType]`, `[McpServerTool(Name, ReadOnly, Destructive,
  Idempotent)]`, `[Description]`). Usar a versão estável mais recente que tenha alvo `net8.0`
  (conferir no NuGet na implementação; a linha 1.4.x tem `net8.0`; se a 2.x exigir `net9.0`, fixar
  na 1.4.x).
- **Rationale**: SDK mantido pela Microsoft/Anthropic; stateless dispensa afinidade de sessão (pode ter
  réplicas e reinícios sem perder nada) e encaixa no cluster; anotações `readOnlyHint`/
  `destructiveHint` atendem FR-020.
- **Alternatives**: SSE legado (descontinuado na especificação); stdio (exigiria instalar programa no
  computador do usuário — contraria "container separado" e as premissas da spec).

## R3. Token pessoal: formato e armazenamento

- **Decision**: valor `vrt_pat_` + 32 bytes aleatórios (`RandomNumberGenerator`) em base64url
  (43 caracteres) → 51 caracteres. Banco guarda `token_hash` = SHA-256 (hex, 64) com índice único e
  `token_prefix` = os 12 primeiros caracteres (`vrt_pat_XXXX`) para exibição. O valor só existe na
  resposta de criação.
- **Rationale**: entropia de 256 bits dispensa hash lento (PBKDF2) — busca por igualdade do hash é
  segura e rápida; prefixo fixo `vrt_pat_` permite varredura de segredos (FR-004); mesmo padrão das
  confirmações de e-mail (SHA-256) já usado no projeto.
- **Alternatives**: JWT de longa duração (não revogável sem lista negra, valor gigante); hash lento
  (custo por requisição sem ganho com segredo aleatório de 256 bits).

## R4. Autenticação do token na API

- **Decision**: a API ganha um esquema de autenticação `PersonalAccessToken` (handler
  `AuthenticationHandler`) e um **policy scheme** padrão `Smart` que escolhe pelo cabeçalho: começa
  com `Bearer vrt_pat_` → `PersonalAccessToken`; senão → `JwtBearer` (o atual, sem mudança). O handler
  calcula o SHA-256, busca o token (não revogado, não expirado, usuário existente), e cria o
  `ClaimsPrincipal` com as **mesmas claims** do JWT (`sub`, `email`, `name`) + `auth_method = pat` e
  `pat_id`. Assim `User.GetUserId()`, `[Authorize]`, o GraphQL e o escopo por dono funcionam sem
  mudança.
- **Bloqueio de rotas interativas (FR-009)**: política de autorização `InteractiveSession` (exige
  esquema `JwtBearer`) aplicada em `AuthController` (`me` PUT, `change-password`,
  `resend-confirmation`) e no novo `AccessTokenController`. `GET api/auth/me` continua aceitando token
  (ferramenta `account_get_profile`).
- **Último uso (FR-024)**: o handler atualiza `last_used_at` só se a última gravação tiver mais de
  1 minuto (`ExecuteUpdate` condicional), para não gravar a cada chamada.
- **Rationale**: revogação e expiração valem na chamada seguinte (SC-005); a regra de dono continua
  única. Ver Complexity Tracking (desvio do "só `dotnet-auth`").
- **Alternatives**: troca do token por JWT curto (revogação só valeria após a expiração do JWT, ou
  exigiria consulta ao banco do mesmo jeito); validação só no MCP (o MCP precisaria do banco e de um
  segredo para emitir JWT — contraria R1).

## R5. Limites de uso e bloqueio

- **Decision**: no MCP, `RateLimiter` do ASP.NET Core: janela fixa 60/min particionada pelo SHA-256 do
  token (FR-023); bloqueio por IP (`X-Forwarded-For` confiável, como na API) após 10 respostas 401 da
  API em 1 minuto → 429 por 5 minutos (`IMemoryCache`). Respostas 429 trazem `Retry-After`.
- **Rationale**: o MCP é quem vê o IP do cliente; a API vê só o IP do pod do MCP. As rotas do
  organizador na API não têm limite por IP, então o tráfego agregado do MCP não esbarra nelas.
- **Alternatives**: limitar na API (veria um IP só — o do MCP).

## R6. Leitura pelo GraphQL e escrita pela REST

- **Decision**: leituras usam as consultas existentes do schema admin em `/graphql` (`campaigns`,
  `campaignById`, `prizesByCampaign`, `winnersByCampaign`, `clientsByCampaign`, `clientById`,
  `campaignAnalytics`, `dashboardAnalytics`) e os GET REST (`CampaignEntry/list`, `Client/answers`,
  `Client/submissions`, `Client/newsletter`, `Client/export`, `Submission/listbycampaign`); escritas
  usam os POST/DELETE REST. O MCP define consultas GraphQL fixas por ferramenta (seleção de campos
  enxuta), nunca recebe GraphQL livre do assistente.
- **Paginação (FR-021)**: `skip`/`take` do `UseOffsetPaging` (padrão 50, máx 200) e, nos GET REST que
  devolvem lista inteira, paginação no próprio MCP, com `hasMore` e `nextSkip`.
- **Rationale**: reaproveita o que o painel já usa; GraphQL livre permitiria consultas pesadas.

## R7. Imagens e arquivos

- **Decision**: `image_upload_campaign` recebe `fileName` + `contentBase64` (≤ 5 MB decodificado) e
  envia como multipart para `POST api/image/campaign`; devolve `key` e `url`. Arquivo de envio moderado:
  `submission_get_file` devolve o conteúdo como recurso embutido (imagem/PDF, ≤ 10 MB) — nunca uma URL.
  Exportações CSV voltam como texto.
- **Rationale**: mantém "upload only" (feature 007) e o arquivo privado (feature 009).

## R8. Aviso de expiração por e-mail

- **Decision**: `AccessTokenExpiryNoticeService` (`BackgroundService` hospedado na API, a cada 1 hora):
  tokens ativos com `expires_at` em ≤ 7 dias e `expiry_notice_sent_at` nulo → marca com `UPDATE …
  WHERE expiry_notice_sent_at IS NULL` (garante uma vez só mesmo com duas réplicas) e envia o e-mail
  `access-token-expiring` (novo modelo em `EmailTemplates/{pt,en,es}`) pelo
  `IEmailNotificationService`. Token criado já com expiração ≤ 7 dias não recebe aviso.
- **Alternatives**: `Viralt.BackgroundService` (projeto legado sem deploy, só código comentado).

## R9. Endereço do MCP e tela de tokens

- **Decision**: produção `https://viralt.emagine.com.br/mcp` (nova regra no Ingress existente, path
  `/mcp` → serviço `viralt-mcp`; sem DNS novo); local `http://localhost:5100/mcp` (compose, serviço
  `viralt-mcp`). A API expõe o endereço por configuração (`Mcp__PublicUrl`) em
  `GET api/AccessToken/settings`, para a tela não depender de variável de build.
- **Tela**: página `/account/access-tokens` (`RequireAuth`), item "Tokens de acesso" no menu da conta;
  design pelo `ux-designer` em `docs/design/access-tokens.md` antes do código. Blocos de configuração:
  Claude Desktop (`mcp-remote` via `npx`, pois só aceita conector remoto pela interface em planos
  pagos — os dois caminhos explicados), Claude Code (`claude mcp add --transport http viralt <url>
  --header "Authorization: Bearer <token>"`), Cursor/VS Code (`mcp.json` com `url` + `headers`) e
  genérico (URL + cabeçalho).

## R10. Logs

- **Decision**: o MCP registra por chamada: prefixo do token, nome da ferramenta, status (ok/código de
  erro), duração em ms. Nunca argumentos, conteúdo de arquivos ou respostas. O `HttpClient` do MCP tem
  o log de cabeçalhos desligado.

## R11. Testes

- **Decision**: `Viralt.Tests` (qa-developer) — handler do token (válido, expirado, revogado, usuário
  removido, prefixo errado), política `InteractiveSession`, `AccessTokenService` (limite de 10,
  expiração 1 dia–1 ano, nome), serviço de aviso (uma vez só); `Viralt.Mcp.Tests` (novo) — cada
  ferramenta com `HttpMessageHandler` falso: caminho, método, corpo, mapeamento de erro, paginação,
  anotações; limitador. Teste de isolamento ponta a ponta (SC-004) e cobertura (SC-001) no quickstart
  com a stack Docker. Frontend: Vitest da página de tokens.
