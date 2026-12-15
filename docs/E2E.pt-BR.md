# Teste E2E do fluxo completo

> O teste E2E que percorre o Viralt de ponta a ponta pelo navegador (cadastro, upgrade, marca, campanha, 15 participações, sorteio e encerramento): homologação versus produção, o atalho de confirmação de e-mail só para testes, a supressão de e-mails do domínio de testes, como rodar localmente e contra o cluster, relatório, dados deixados no ambiente e o checklist de promoção a produção.

**Created:** 2026-12-14
**Last Updated:** 2026-12-14

---

## Sumário

1. [Objetivo](#objetivo)
2. [Homologação e produção](#homologação-e-produção)
3. [Atalho de confirmação de e-mail](#atalho-de-confirmação-de-e-mail)
4. [E-mails do domínio de testes](#e-mails-do-domínio-de-testes)
5. [As 7 etapas](#as-7-etapas)
6. [Variáveis do teste](#variáveis-do-teste)
7. [Rodar localmente](#rodar-localmente)
8. [Rodar contra o cluster](#rodar-contra-o-cluster)
9. [Relatório](#relatório)
10. [Dados deixados no ambiente](#dados-deixados-no-ambiente)
11. [Encerrar campanha](#encerrar-campanha)
12. [Promoção a produção](#promoção-a-produção)
13. [Referência para desenvolvimento](#referência-para-desenvolvimento)

---

## Objetivo

Os testes de unidade do backend e do frontend verificam peças isoladas. O teste E2E (feature 020) verifica o **produto inteiro**, como uma pessoa usaria: ele abre o painel e a página pública num navegador (Playwright + Chromium) e percorre as 7 etapas do fluxo principal, de uma conta nova até a campanha encerrada com ganhadores.

- Fica em `backend/Viralt.E2ETests` (projeto xUnit do backend), separado de `Viralt.Tests`.
- Roda **da máquina do desenvolvedor** ou do **GitHub Actions**, apontando para um alvo: os containers locais ou o cluster (`https://viralt.site`). Ele não roda como processo dentro do cluster.
- A única etapa feita fora da tela é a confirmação do e-mail do organizador, pelo [atalho de testes](#atalho-de-confirmação-de-e-mail).
- O deploy de produção (`deploy-prod.yml`) **não** roda o E2E e não depende dele.

---

## Homologação e produção

O site `https://viralt.site` **ainda não é produção**: até ser promovido, ele é o ambiente de **homologação**. Os pagamentos correm no Sandbox do provedor (Asaas), sem dinheiro real. Esta feature revisa a regra anterior de "cluster só produção, sem homologação" e torna a condição explícita e verificável.

### `Deployment:Stage`

Toda instância da API se declara por configuração (`backend/Viralt.DTO/Settings/DeploymentSettings.cs`):

| Valor | Onde |
|---|---|
| `Production` | `appsettings.json` (base); também o padrão da classe quando não há configuração |
| `Development` | `appsettings.Development.json` (`dotnet run` local) |
| `Homologation` | `Deployment__Stage` em `docker-compose.yml` e em `deploy/k8s/viralt/api-configmap.yaml` (cluster atual) |

O padrão seguro é `Production`: esquecer a configuração desliga o atalho de testes, nunca o liga.

### `GET api/environment`

Anônimo, sem segredo na resposta, fora do MCP (`ToolRouteMap.Excluded`):

```json
200 { "stage": "homologation", "payments": "sandbox" }
```

- `stage`: `development` | `homologation` | `production`.
- `payments`: `disabled` (sem `Asaas:ApiKey`) | `sandbox` | `production`.

Verificação rápida: `curl https://viralt.site/api/environment`.

---

## Atalho de confirmação de e-mail

Desde a feature 016, nenhuma ação autenticada funciona com o e-mail não confirmado (`EMAIL_NOT_CONFIRMED`). Para o teste não depender de abrir uma caixa de e-mail, existe um atalho **só para homologação e desenvolvimento**.

### `POST api/testing/confirm-email`

```http
POST /api/testing/confirm-email
X-Viralt-Test-Key: <Testing:ApiKey>
Content-Type: application/json

{ "email": "org-20261214101500-ab12@e2e.viralt.test" }
```

| Situação | Resposta |
|---|---|
| `Deployment:Stage` = `Production` | `404` sem corpo (como rota inexistente) |
| `Testing:ApiKey` vazia | `404` sem corpo |
| header `X-Viralt-Test-Key` ausente ou com chave diferente | `404` sem corpo |
| e-mail fora de `@{Testing:EmailDomain}` (sem diferenciar maiúsculas) | `400 { sucesso: false, code: "TEST_EMAIL_DOMAIN" }` |
| conta de organizador inexistente | `404 { sucesso: false, code: "USER_NOT_FOUND" }` |
| conta encontrada (confirmada ou não) | `200 { sucesso: true, emailConfirmed: true }` |

### Proteções

- **Estágio**: em `Production` o atalho não existe, com ou sem chave.
- **Chave de testes**: `Testing:ApiKey` é um secret (GitHub `VIRALT_TEST_API_KEY`), configurado só em homologação/desenvolvimento. Sem ela, `404`.
- **Comparação em tempo constante**: SHA-256 dos dois lados comparado com `CryptographicOperations.FixedTimeEquals`, sem vazar o tamanho da chave.
- **Domínio reservado**: só aceita e-mails de `Testing:EmailDomain` (padrão `e2e.viralt.test`, um domínio que não recebe e-mail).
- **Não revela a rota**: o controller não usa `[ApiController]`, para não responder `400` automático nem `ProblemDetails` antes de conferir a chave; também fica fora do Swagger (`IgnoreApi`) e do MCP.
- **Rate limit**: `[EmailRateLimit]` (policy `email`, 10/min por IP).
- **Log**: toda tentativa recusada gera `Warning` sem a chave; a aceita registra só o `userId`.

O efeito é o mesmo do link do e-mail: grava `users.email_confirmed_at` (se nulo) e invalida o cache do `RequireConfirmedEmailFilter`, liberando na hora a criação de marcas e campanhas.

---

## E-mails do domínio de testes

Fora de produção (`Development` e `Homologation`), um e-mail endereçado ao domínio de testes **não é enviado** à MailerSend:

- o ponto único de envio (`EmailNotificationService.SendOrSuppressAsync`) registra `Information` "E-mail suppressed for test domain" com o id do template, o tipo e o id do destinatário, **sem o endereço**;
- quem chamou recebe sucesso e o fluxo de negócio segue como se o e-mail tivesse saído (boas-vindas, confirmação, ganhadores, convites).

Em `Production` nada é suprimido. Assim, as execuções do E2E não enviam nenhum e-mail real e não gastam a cota da MailerSend.

---

## As 7 etapas

Antes da etapa 1, o teste lê `GET {ApiUrl}/api/environment` e **se recusa a rodar** (sem criar nenhum dado) se:

- `stage` = `production` → "alvo em produção: teste E2E não permitido";
- `payments` ≠ `sandbox` → "pagamentos do alvo não estão em ambiente de testes";
- o alvo não responde → "alvo inacessível".

As etapas rodam em ordem fixa. Se uma falha, as seguintes ficam `skipped`.

```mermaid
flowchart LR
    guard{"GET api/environment<br/>homologation + sandbox?"} -->|não| stop["Recusa<br/>nada é criado"]
    guard -->|sim| s1["1. Cadastro"]
    s1 --> s2["2. Upgrade Basic<br/>(cartão)"]
    s2 --> s3["3. Marca"]
    s3 --> s4["4. Campanha"]
    s4 --> s5["5. 15 participações"]
    s5 --> s6["6. Sorteio"]
    s6 --> s7["7. Encerrar"]
```

| # | Etapa | O que o teste faz | O que ele confere |
|---|---|---|---|
| 1 | Cadastro | `/register` com `org-{runId}@e2e.viralt.test`, `POST api/testing/confirm-email`, login | Painel `/admin` aberto, sem o gate de confirmação |
| 2 | Upgrade | `/account/plan/checkout?plan=basic`: dados do pagador, cartão de teste do Sandbox, pagamento | Etapa "done" em até 2 min; `/account/plan` mostra Basic e o histórico tem a cobrança paga |
| 3 | Marca | `/brands/new` com nome, logo (PNG gerado em memória, enviado por upload ao S3 real), site e perfil do Instagram | A marca aparece na lista |
| 4 | Campanha | Construtor nos 7 passos; tarefas visitar página (1), pergunta (7), código secreto (8) e visitar perfil do Instagram (52, pelo perfil da marca); prêmio com quantidade 2; slug `e2e-{runId}`; publicar | Campanha publicada |
| 5 | Participações | 15 contextos de navegador isolados em `/c/{slug}`, cada um com nome e e-mail próprios e uma combinação diferente de tarefas; o participante 2 entra pelo `?ref=` do 1 | O painel da campanha mostra 15 participantes |
| 6 | Sorteio | Página de ganhadores, método padrão, quantidade = prêmio (2) | 2 ganhadores, todos entre os e-mails da execução |
| 7 | Finalização | "Encerrar campanha" → confirmar | Badge "Encerrada"; a página pública mostra os ganhadores e não oferece cadastro nem tarefas |

**Limites de requisições.** Os 15 participantes saem do mesmo IP. O teste respeita os limites existentes (`entry` 30/min, `email` 10/min, `auth` 10/min…) com um intervalo entre ações (`E2E__ActionDelayMs`, padrão 2500 ms), sem pedir que nenhum limite seja afrouxado. Uma execução completa deve terminar em até 15 minutos.

---

## Variáveis do teste

O teste lê tudo de variáveis de ambiente; nada fica no código.

| Variável | Obrigatória | Exemplo / padrão |
|---|---|---|
| `E2E__BaseUrl` | sim (sem ela o teste fica **Skipped**) | `http://localhost:3000` (local) / `https://viralt.site` |
| `E2E__ApiUrl` | não | padrão = `E2E__BaseUrl` (local: `http://localhost:5000`) |
| `E2E__TestKey` | sim | mesmo valor de `Testing__ApiKey` do alvo |
| `E2E__EmailDomain` | não | `e2e.viralt.test` |
| `E2E__CardNumber` | sim | cartão de teste do Sandbox |
| `E2E__CardExpiry` | sim | `MM/AAAA` (ex.: `12/2030`) |
| `E2E__CardCvv` | sim | CVV do cartão de teste |
| `E2E__CardHolder` | sim | nome impresso no cartão |
| `E2E__HolderDocument` | sim | CPF de teste do titular |
| `E2E__Headless` | não | `true` |
| `E2E__ActionDelayMs` | não | `2500` |
| `E2E__Participants` | não | `15` |

Do lado da API:

| Configuração | Local (`docker-compose.yml`) | Cluster (`api-configmap.yaml` / Secret) |
|---|---|---|
| `Deployment__Stage` | `Homologation` | `Homologation` |
| `Testing__ApiKey` | `${VIRALT_TEST_API_KEY:-}` do `.env` | Secret `viralt-api-secrets`, de `VIRALT_TEST_API_KEY` |
| `Testing__EmailDomain` | `e2e.viralt.test` | `e2e.viralt.test` |

---

## Rodar localmente

Docker roda **só dentro do WSL2** (skill `wsl-docker`); não há `docker` no Windows.

1. No `.env` da raiz, preencha:
   - `VIRALT_TEST_API_KEY` com um valor aleatório de pelo menos 32 caracteres (`openssl rand -hex 32`);
   - `VIRALT_PAYMENT_API_KEY` e `VIRALT_PAYMENT_WEBHOOK_TOKEN` com os valores do **Sandbox**;
   - as chaves do S3 (`VIRALT_S3_ACCESS_KEY` / `VIRALT_S3_SECRET_KEY`). O teste usa o S3 real, nunca um S3 falso.
2. No WSL, suba o ambiente: `docker compose up -d --build`. O compose já declara `Deployment__Stage=Homologation`.
3. No Windows, compile e instale o Chromium uma vez:

   ```powershell
   cd C:\repos\Viralt
   dotnet build backend/Viralt.E2ETests
   pwsh backend/Viralt.E2ETests/bin/Debug/net8.0/playwright.ps1 install chromium
   ```

4. Rode:

   ```powershell
   $env:E2E__BaseUrl = "http://localhost:3000"; $env:E2E__ApiUrl = "http://localhost:5000"
   $env:E2E__TestKey = "<mesmo VIRALT_TEST_API_KEY>"
   $env:E2E__CardNumber = "<cartão de teste do Sandbox>"; $env:E2E__CardExpiry = "12/2030"; $env:E2E__CardCvv = "123"
   $env:E2E__CardHolder = "E2E Teste"; $env:E2E__HolderDocument = "<CPF de teste>"
   dotnet test backend/Viralt.E2ETests --logger "console;verbosity=normal"
   ```

5. Leia o relatório em `backend/Viralt.E2ETests/TestResults/e2e/{runId}/report.md`.

Para ver o navegador, use `$env:E2E__Headless = "false"`.

---

## Rodar contra o cluster

### Pré-requisitos (uma vez)

1. Cadastre os secrets **de repositório** no GitHub (Settings → Secrets and variables → Actions → *Repository secrets*; o job do E2E não usa `environment`):

   | Secret | Uso |
   |---|---|
   | `VIRALT_TEST_API_KEY` | chave do atalho; vira `Testing__ApiKey` no cluster e `E2E__TestKey` no teste |
   | `VIRALT_E2E_CARD_NUMBER` | `E2E__CardNumber` |
   | `VIRALT_E2E_CARD_EXPIRY` | `E2E__CardExpiry` (`MM/AAAA`) |
   | `VIRALT_E2E_CARD_CVV` | `E2E__CardCvv` |
   | `VIRALT_E2E_CARD_HOLDER` | `E2E__CardHolder` |
   | `VIRALT_E2E_HOLDER_DOCUMENT` | `E2E__HolderDocument` |

2. Rode o **deploy** (`deploy-prod.yml`) **depois** de cadastrar `VIRALT_TEST_API_KEY`: é o deploy que grava `Testing__ApiKey` no Secret `viralt-api-secrets`. Sem esse passo o atalho responde `404` e a etapa 1 falha.
3. Confirme que a chave de pagamentos do cluster (`VIRALT_PAYMENT_API_KEY`) é a do **Sandbox** (prefixo `$aact_hmlg_`; o deploy grava `Asaas__Environment=Sandbox` a partir dele). Com a chave de produção, `GET api/environment` responde `payments: "production"` e o teste se recusa a rodar.

### Pelo GitHub Actions

Actions → **"E2E (fluxo completo)"** (`.github/workflows/e2e.yml`) → *Run workflow*, com `base_url` = `https://viralt.site` (padrão).

- Só disparo manual (`workflow_dispatch`); o deploy não chama este workflow.
- Uma execução por vez (`concurrency: e2e`), porque cada uma cria conta, assinatura e campanha.
- O job compila `Viralt.E2ETests`, instala o Chromium (`--with-deps`), roda o teste (timeout de 30 min) e publica o relatório como artefato `e2e-report-{run_id}` (14 dias), **inclusive em falha**.
- Os secrets entram só por `env:`, nunca interpolados em `run:`.

### Da máquina

As mesmas variáveis de [Rodar localmente](#rodar-localmente), com `E2E__BaseUrl=https://viralt.site` e **sem** `E2E__ApiUrl` (a API responde no mesmo domínio).

---

## Relatório

| Item | Detalhe |
|---|---|
| Pasta | `backend/Viralt.E2ETests/TestResults/e2e/{runId}/` (no GitHub: artefato `e2e-report-{run_id}`) |
| `report.json` / `report.md` | alvo, `runId`, início, fim e cada etapa com status (`passed`, `failed`, `skipped`), duração em ms e mensagem |
| `step-{n}.png` e `trace.zip` | só na etapa que falhou: captura de tela e trace do Playwright (abra com `pwsh .../playwright.ps1 show-trace trace.zip`) |
| Console | uma linha por etapa |

**Mascaramento.** Chave de testes, número do cartão, CVV, documento e senha nunca aparecem no relatório nem no log: são trocados por `***`. A API também não registra a chave nem tokens. Quem lê o relatório deve conseguir identificar a etapa e o motivo da falha sem rodar o teste de novo.

---

## Dados deixados no ambiente

O teste **não apaga** o que cria. Cada execução gera um `runId` (data/hora + sufixo aleatório, ex.: `20261214101500-ab12`) usado em tudo, para que execuções seguidas não colidam e os dados sejam fáceis de achar:

| Dado | Como achar |
|---|---|
| Conta do organizador | `org-{runId}@e2e.viralt.test` |
| Participantes | e-mails `…{runId}…@e2e.viralt.test` |
| Campanha | slug `e2e-{runId}` (página `/c/e2e-{runId}`) |
| Marca, assinatura Basic e cobrança | dentro da conta do organizador |
| Logo da marca | no S3 real, na pasta do usuário (`campaigns/{userId}/…`) |

- A assinatura e a cobrança são do Sandbox: nenhum dinheiro real.
- Todos os e-mails estão no domínio de testes, então nenhum e-mail real sai deles fora de produção.
- Três execuções seguidas contra o mesmo ambiente devem passar sem limpeza manual entre elas.

---

## Encerrar campanha

A etapa 7 usa a ação **"Encerrar campanha"**, criada nesta feature (antes não havia como encerrar pelo painel).

### `POST api/Campaign/end/{id}`

Requer autenticação e acesso **Write** à campanha (`IAccessService`).

| Situação | Resposta |
|---|---|
| sem acesso à campanha | `404` |
| leitor (sem escrita na marca) | `403 ACCESS_WRITE_REQUIRED` |
| campanha arquivada (status 5) | `409 { code: "CAMPAIGN_ARCHIVED" }` |
| qualquer outro status | `200` com o `CampaignInfo` atualizado (`status: 3`, Encerrada); idempotente |

Não altera `endTime`, `isPublished` nem os ganhadores.

### Painel

Na página da campanha (`/campaigns/:id`), quem tem escrita vê o botão secundário "Encerrar campanha" enquanto o status não é 3 (Encerrada) nem 5 (Arquivada). A confirmação é **na própria página** (bloco "Encerrar esta campanha?" com "Encerrar" e "Voltar"), sem modal. Depois de encerrar, o badge muda para "Encerrada" e um toast confirma; erro da API aparece num `Alert`. A página pública deixa de aceitar participantes e passa a mostrar os ganhadores.

### MCP

Ferramenta `campaign_end` (destrutiva; o assistente pede confirmação). Veja [`MCP.pt-BR.md`](MCP.pt-BR.md#campanhas).

---

## Promoção a produção

Quando `viralt.site` for promovido a produção:

- [ ] No `deploy/k8s/viralt/api-configmap.yaml`, troque `Deployment__Stage: Homologation` por `Deployment__Stage: Production` (ou remova a chave: o padrão é produção).
- [ ] Troque `VIRALT_PAYMENT_API_KEY` e `VIRALT_PAYMENT_WEBHOOK_TOKEN` pelos valores de **produção** do provedor e recadastre o webhook (veja [`PLANOS.pt-BR.md`](PLANOS.pt-BR.md#passo-manual-cadastrar-o-webhook)).
- [ ] Remova o secret `VIRALT_TEST_API_KEY` do GitHub e rode o deploy, para que `Testing__ApiKey` saia do Secret do cluster.
- [ ] Verifique: `curl https://viralt.site/api/environment` → `{"stage":"production","payments":"production"}`.
- [ ] Verifique: `POST https://viralt.site/api/testing/confirm-email` → `404`, com ou sem chave.
- [ ] Remova (ou desative) o workflow "E2E (fluxo completo)"; se for mantido, ele termina na verificação inicial sem criar nada.
- [ ] Decida o destino dos dados de teste deixados em homologação (contas `@e2e.viralt.test`, campanhas `e2e-*`).
- [ ] Atualize esta documentação e o `CLAUDE.md`.

Com o estágio `Production`, o atalho some (mesmo que alguma chave sobre), a supressão de e-mails deixa de valer e o E2E se recusa a rodar.

---

## Referência para desenvolvimento

| Peça | Arquivo |
|---|---|
| Configuração | `backend/Viralt.DTO/Settings/DeploymentSettings.cs`, `backend/Viralt.DTO/Settings/TestingSettings.cs` |
| `GET api/environment` | `backend/Viralt.API/Controllers/EnvironmentController.cs` |
| Atalho de confirmação | `backend/Viralt.API/Controllers/TestingController.cs` + `AuthService.ConfirmEmailForTestingAsync` |
| Supressão de e-mails | `backend/Viralt.Domain/Services/EmailNotificationService.cs` (`SendOrSuppressAsync`, `IsSuppressed`) |
| Encerrar campanha | `CampaignController` `POST end/{id}`, `CampaignService`, MCP `CampaignTools.campaign_end` |
| Teste E2E | `backend/Viralt.E2ETests` (fora dos testes do deploy) |
| Workflow | `.github/workflows/e2e.yml`; secret do cluster em `.github/workflows/deploy-prod.yml` |
| Especificação | `specs/020-e2e-full-flow/` (`spec.md`, `contracts/`, `quickstart.md`) |
