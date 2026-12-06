# Research: feature 008 (formas de pontuar simples)

## R1. Ações de link (nível 1) reaproveitam o Visitar página

- **Decision**: as 35 ações de link usam o mesmo mecanismo do `VisitPage`:
  - campo `targetUrl` obrigatório, com a mesma validação (`http`/`https`, até 500 caracteres);
  - cumprimento por honra no `EntryCompletionService`, sem `entryValue`.

  No backend, um conjunto `EntryActionTypes.LinkTypes` concentra os tipos. O validador e o serviço
  checam `LinkTypes.Contains` em vez de `== VisitPage`. No frontend, cada definição do catálogo
  ganha `kind: 'link'`, `ctaKey` (texto do botão) e o `defaultLabel` já existente.
- **Rationale**: o mecanismo já existe e está testado, então liberar a ação vira só configuração.
- **Alternatives**:
  - Um handler por ação: descartado, seria duplicação.
  - Verificar se a pessoa realmente seguiu o perfil: descartado, fica no nível 4.

## R2. Campos das ações de resposta (nível 2): reaproveitar colunas existentes

`campaign_entries` já tem `entry_label` (300), `entry_value` (300), `instructions` (500) e
`target_url` (500). O `entry_value` já fica **fora** do GraphQL (`CampaignEntryType.Ignore`).

| Ação | Configuração do organizador | Colunas | Resposta do participante (`client_entries.entry_value`) |
|---|---|---|---|
| Código secreto (8) | código (obrigatório, 1–100) e dica opcional | `entry_value` = código (**privado**); `instructions` = dica | o código acertado |
| Pergunta bônus (7) | pergunta (obrigatória, até 300) | `entry_label` = pergunta | a resposta (1–300) |
| Ação personalizada (6) | instrução (obrigatória, até 500) e link opcional | `instructions`; `target_url` | — |
| Carteira de criptomoedas (22) | rede (opcional, até 60) | `entry_label` = rede | o endereço (26–128, `[A-Za-z0-9:_-]`) |
| Adicionar à agenda (49) | título opcional, início e fim opcionais | `entry_label` = título; **colunas novas** `event_start_at` e `event_end_at` | — |

- **Decision**: uma migration EF Core `AddEntryEventDates` adiciona `event_start_at` e
  `event_end_at` (`timestamp without time zone`, nulos) em `campaign_entries`. Sem esses dados, o
  evento usa `start_time`/`end_time` da campanha, e precisa existir pelo menos o fim.
- **Rationale**: aproveita as colunas que já existem, e o segredo continua fora do canal público.

## R3. Código secreto: conferência e limite de tentativas

- **Decision**: o `EntryCompletionService` compara `entryValue.Trim()` com o código salvo
  (`OrdinalIgnoreCase`, comparação em tempo constante sobre os bytes normalizados). Um erro devolve
  `code: "WRONG_CODE"`.
- **Limite**: 5 erros seguidos por (participante, tarefa) bloqueiam por 10 minutos e devolvem
  `code: "TOO_MANY_ATTEMPTS"` com `retryAfterSeconds`. O contador fica num `IMemoryCache` e zera no
  acerto. Além disso, o `complete-entry` ganha a policy de rate limit por IP `entry` (30 por minuto).
- **Rationale**: protege contra força bruta sem tabela nova. O cluster roda 1 réplica da API; com
  mais réplicas, o limite por IP continua valendo.
- **Alternatives**: uma tabela de tentativas, descartada porque é mais complexa sem necessidade agora.

## R4. Validação da resposta no servidor

- **Pergunta**: resposta com `Trim` não vazia e até 300 caracteres, senão `code: "INVALID_ANSWER"`.
- **Carteira**: o formato de R2, senão `INVALID_WALLET`.
- **Ações de link, personalizada e agenda**: ignoram o `entryValue`.
- A resposta é guardada como texto puro e exibida sempre escapada. O React já escapa; não se usa
  `dangerouslySetInnerHTML`.

## R5. Exposição pública

- O GraphQL público da tarefa expõe `entryLabel` (pergunta, título do evento, rede), `instructions`,
  `targetUrl`, `eventStartAt` e `eventEndAt`.
- `entryValue` continua ignorado no tipo GraphQL e também sai de qualquer DTO **público**.
- O DTO do organizador (`CampaignEntryDefinitionInfo`) inclui `entryValue`, porque o organizador
  edita o código.
- Teste obrigatório: nenhuma resposta pública contém o código.

## R6. Adicionar à agenda

- **Decision**: o frontend gera:
  - um `.ics` (RFC 5545: `VEVENT` com `UID`, `DTSTART`/`DTEND` em UTC, `SUMMARY`, `DESCRIPTION` com
    o link da campanha), baixado como Blob;
  - um link do Google Agenda (`calendar.google.com/calendar/render?action=TEMPLATE&text=…&dates=…`).

  Os pontos entram ao escolher uma das opções (honra).
- **Rationale**: dispensa backend e serviço externo.

## R7. Respostas na tela de participantes

- **Decision**: endpoint REST novo `GET api/Client/answers/{campaignId}`, autenticado e filtrado
  pelo dono (outro dono recebe 404). Devolve
  `[{ clientId, entryId, entryType, entryTitle, value, completedAt }]`, só para tarefas dos tipos 7,
  8 e 22 com `entry_value` preenchido.
- Na `ParticipantListPage`, uma coluna "Respostas" mostra a contagem e abre um modal Radix com as
  respostas do participante, agrupadas por tarefa. Quem não respondeu aparece como "Sem resposta".
- **Rationale**: a lista atual é REST, e as respostas vêm sob demanda, sem pesar a listagem.

## R8. Catálogo, design e textos

- **Decision**: as cores e os ícones seguem `docs/design/entry-picker-redesign.md`, que já define as
  cores das plataformas.
- O `ux-designer` especifica:
  - o cartão público das ações de resposta (campo, envio, erro, sucesso);
  - os textos dos botões das 40 ações;
  - o modal de respostas na lista de participantes.
- Os textos ficam em pt, en e es.

## R9. Tarefas antigas do seed (tipos 2 e 3)

- O tipo 2 (Instagram) passa a ser de link. Uma tarefa antiga sem `target_url` fica inválida:
  - no construtor, mostra o erro de URL;
  - na página pública, o cartão não aparece enquanto não houver link.
- O tipo 3 continua indisponível (nível 3).
