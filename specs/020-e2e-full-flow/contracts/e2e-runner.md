# Contract: execução do teste E2E

## Variáveis de ambiente

| Variável | Obrigatória | Exemplo / default |
|---|---|---|
| `E2E__BaseUrl` | sim (sem ela o teste fica **Skipped**) | `http://localhost:3000` (local) / `https://viralt.site` |
| `E2E__ApiUrl` | não | default = `E2E__BaseUrl` (local: `http://localhost:5000`) |
| `E2E__TestKey` | sim | mesmo valor de `Testing__ApiKey` do alvo |
| `E2E__EmailDomain` | não | `e2e.viralt.test` |
| `E2E__CardNumber`, `E2E__CardExpiry` (MM/AAAA), `E2E__CardCvv`, `E2E__CardHolder`, `E2E__HolderDocument` | não | cartão e CPF de teste do sandbox (padrão: dados públicos de teste do Sandbox) |
| `E2E__Headless` | não | `true` |
| `E2E__ActionDelayMs` | não | `2500` |
| `E2E__Participants` | não | `15` |

## Guarda inicial (antes da etapa 1)

`GET {ApiUrl}/api/environment`:

- `stage == production` → falha "alvo em produção: teste E2E não permitido";
- `payments != sandbox` → falha "pagamentos do alvo não estão em ambiente de testes ({payments})";
- erro de rede → falha "alvo inacessível".

Em todos esses casos nada é criado.

## Etapas (ordem fixa; uma falha marca as seguintes como `skipped`)

1. **cadastro**:
   - `/register` com `org-{runId}@{domain}`;
   - `POST api/testing/confirm-email`;
   - login;
   - espera o painel `/admin` sem o gate de confirmação.
2. **upgrade**:
   - `/account/plan/checkout?plan=basic`;
   - dados do pagador, cartão e pagamento;
   - espera a etapa "done" (≤ 2 min);
   - `/account/plan` mostra Basic e o histórico tem a cobrança paga.
3. **marca**: `/brands/new` com nome, logo (PNG gerado em memória e enviado por upload), site e perfil do Instagram
   → a marca aparece na lista.
4. **campanha**:
   - o construtor percorre os 7 passos;
   - tarefas: visitar página (tipo 1), código secreto (8), pergunta (7) e visitar perfil do Instagram (52, pelo
     perfil da marca);
   - prêmio com quantidade 2;
   - campos de cadastro padrão, aparência padrão;
   - slug `e2e-{runId}`;
   - publicar.
5. **participações**:
   - 15 contextos de navegador isolados em `/c/{slug}`;
   - cada um se cadastra (nome e e-mail distintos) e cumpre a combinação de tarefas da tabela em `TestData`;
   - o participante 2 usa o `?ref=` do 1;
   - o painel da campanha mostra 15 participantes.
6. **sorteio**:
   - a página de seleção de ganhadores sorteia 2 (quantidade do prêmio), com o método padrão;
   - os 2 ganhadores estão entre os e-mails da execução.
7. **finalização**:
   - "Encerrar campanha", depois confirmar;
   - o badge mostra "Encerrada";
   - a página pública mostra os ganhadores e não oferece cadastro ou tarefas.

## Relatório

- **Pasta:** `backend/Viralt.E2ETests/TestResults/e2e/{runId}/`.
- **Arquivos:**
  - `report.json` e `report.md`, com alvo, runId, início, fim e as etapas (status, duração em ms, mensagem);
  - `step-{n}.png` e `trace.zip` quando uma etapa falha.
- **Saída do console:** uma linha por etapa.
- **Mascaramento:** chave, cartão, CVV, documento e senha nunca aparecem; são substituídos por `***`.
