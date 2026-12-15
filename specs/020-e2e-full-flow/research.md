# Research: Testes E2E do fluxo completo

## R1. Ferramenta e local do teste E2E

- **Decision**: usar Playwright para .NET (`Microsoft.Playwright`) com xUnit, no projeto
  `backend/Viralt.E2ETests`, a cargo do `qa-developer`.
- **Rationale**:
  - A constitution manda testes para `backend/`, a cargo do `qa-developer`.
  - O Playwright roda Chromium nativo no Windows e no Linux, sem Docker, e tem captura de tela e trace na falha.
  - O xUnit já é o padrão do repositório.
  - Um único `[Fact]` com as 7 etapas garante a ordem, que o xUnit não oferece entre testes. O `StepRunner`
    registra o resultado por etapa.
- **Alternatives**:
  - Playwright em TypeScript dentro de `frontend/e2e`: ficaria com o `react-developer` e fora da regra de testes da
    constitution.
  - Cypress: não tem suporte multiaba para os participantes isolados e é mais lento.
  - E2E só por API (`dotnet-test-api`): não prova as telas, e o pedido é de fluxo E2E.

## R2. Declaração do ambiente

- **Decision**: usar a seção nova `Deployment:Stage` (`Development` | `Homologation` | `Production`), lida por
  `DeploymentSettings`. Valor ausente ou inválido vale `Production`.
  - `appsettings.Development.json` → `Development`;
  - docker compose → `Homologation`;
  - cluster → `Homologation`, até a promoção.
- **Rationale**: o `ASPNETCORE_ENVIRONMENT` do cluster já é `Production` e controla outras coisas (Swagger, rotas
  `api/dev`), então mudá-lo afetaria comportamento não relacionado. Uma declaração própria e com default seguro
  deixa a promoção como uma linha no configmap.
- **Alternatives**: reusar o `ASPNETCORE_ENVIRONMENT=Staging`, que mudaria o carregamento de appsettings e as
  rotas de desenvolvimento; inferir pelo modo de pagamento do Asaas, que acopla duas decisões diferentes.

## R3. Informação pública do ambiente

- **Decision**: `GET api/environment` anônimo → `{ "stage": "homologation", "payments": "sandbox" }`.
  - `payments` vale `disabled` quando não há chave do Asaas, `sandbox` quando `Asaas:Environment=Sandbox` e
    `production` quando ela é real.
  - Sem cache de saída especial e sem rate limit, porque é barato e não tem dados de contas.
- **Rationale**: o teste precisa recusar alvos de produção antes de criar qualquer dado (FR-013). Expor só dois
  enums não revela segredo.
- **Alternatives**: estender o `/health`, que é usado pelas probes e não deve mudar de contrato.

## R4. Atalho de confirmação de e-mail

- **Decision**: `POST api/testing/confirm-email`, com o header `X-Viralt-Test-Key` e o corpo `{ "email" }`.
  - **404 sem corpo** em qualquer destes casos: stage `Production`, `Testing:ApiKey` vazia ou chave errada. É
    indistinguível de uma rota inexistente, e a tentativa fica no log sem a chave.
  - **400 `TEST_EMAIL_DOMAIN`**: e-mail fora de `Testing:EmailDomain`.
  - **404 `USER_NOT_FOUND`**: conta inexistente.
  - **200**: confirmado; se a conta já estava confirmada, também 200 (idempotente).
  - Rate limit `[EmailRateLimit]`.
  - A confirmação reaproveita o mesmo caminho do `ConfirmEmailAsync`: grava `users.email_confirmed_at` e invalida o
    cache de 30 s do `RequireConfirmedEmailFilter`.
- **Rationale**: chave errada responder 404 evita que o endpoint seja descoberto em homologação pública. O domínio
  fixo impede confirmar contas reais.
- **Alternatives**: 401/403 para chave errada, que revelaria que o endpoint existe; ler o token no banco pelo
  teste, que exigiria acesso ao banco do cluster.

## R5. Domínio de testes e supressão de e-mails

- **Decision**: usar `Testing:EmailDomain`, com default `e2e.viralt.test` (o TLD `.test` é reservado pela RFC
  2606). Fora de `Production`, o ponto único de envio (`IEmailNotificationService`, antes de chamar
  `IMailerSendAppService`) não envia para destinatários desse domínio: registra "suprimido" no log e devolve
  sucesso.
- **Rationale**: evita devoluções na MailerSend e trata da mesma forma o organizador e os 15 participantes.
- **Alternatives**: uma caixa de entrada real (Mailosaur e similares), que seria um serviço intermediário, vetado
  pelo Princípio X.

## R6. Encerrar a campanha

- **Decision**:
  - **Endpoint:** `POST api/Campaign/end/{id}`, com acesso Write. Grava status 3 (Ended) e é idempotente.
  - **Efeitos:** a página pública já trata o status 3 como fechada (`EntryCompletionService.IsOpen`) e mostra os
    ganhadores.
  - **MCP:** ferramenta `campaign_end`, marcada como destrutiva.
  - **Painel:** botão "Encerrar campanha" na página da campanha, com confirmação na própria página.
- **Rationale**: não existe hoje ação de encerrar na tela, e o fluxo E2E precisa dela. Também é útil ao
  organizador.
- **Alternatives**: mudar `endTime` pelo construtor, que deixa o status inconsistente; chamar `update` com o objeto
  inteiro, que é frágil e não existe na tela.

## R7. Participantes e limites por IP

- **Decision**:
  - Cada participante usa um `BrowserContext` novo (sem cookies nem localStorage compartilhados).
  - As ações são espaçadas por `E2E__ActionDelayMs` (default 2500 ms), para ficar sob `entry` 30/min e `auth`
    10/min.
  - Se vier 429, o teste espera o `Retry-After` uma vez antes de falhar.
  - O participante 2 entra pelo `?ref=` do participante 1.
  - As combinações de tarefas são fixas e determinísticas, com pelo menos duas pontuações diferentes.
- **Rationale**: atende FR-015 e FR-019 sem mexer nos limites.

## R8. Pagamento com cartão no sandbox

- **Decision**:
  - **Dados do cartão:** vêm de `E2E__CardNumber`, `E2E__CardExpiry`, `E2E__CardCvv` e `E2E__CardHolder`, com o
    titular em CPF de teste.
  - **Cartão sugerido:** um dos cartões de teste do sandbox, que fica só na documentação e no `.env.example`
    comentado.
  - **Espera:** até 2 min pela etapa "done" do wizard (polling da própria tela).
  - **Guarda:** o teste não roda se `payments != sandbox`.
- **Rationale**: atende FR-012, FR-013 e o edge case do pagamento assíncrono.

## R9. Relatório

- **Decision**: o relatório fica em `backend/Viralt.E2ETests/TestResults/e2e/{runId}/` (no `.gitignore`).
  - `report.json` e `report.md`: alvo, runId, etapas, status, duração e mensagem.
  - `step-N.png` e `trace.zip` quando há falha.
  - Valores de `E2E__*Key`, `Card*` e `Password` são mascarados antes da escrita.
- **Rationale**: atende FR-018 e SC-005. O workflow sobe essa pasta como artefato.

## R10. Pipeline

- **Decision**: `.github/workflows/e2e.yml`, só com `workflow_dispatch`, com o input `base_url` (default
  `https://viralt.site`).
  - Instala .NET 8 e o Chromium (`playwright.ps1 install --with-deps chromium`) e roda só
    `Viralt.E2ETests`.
  - Secrets: `VIRALT_TEST_API_KEY` e `VIRALT_E2E_CARD_*`.
  - Sobe o relatório como artefato.
  - O `deploy-prod.yml` não chama o E2E. Ele só grava `Testing__ApiKey` no Secret do cluster quando
    `VIRALT_TEST_API_KEY` existe.
- **Rationale**: atende FR-020.
