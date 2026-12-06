# Métodos de pontuar

> Como funcionam as tarefas que dão pontos ao participante: campos, regras do servidor, ações de link e com resposta, mapa de complexidade do catálogo, respostas para o organizador, fluxo de criação em 7 passos e preview.

**Created:** 2026-12-01
**Last Updated:** 2026-12-06

---

## Sumário

1. [Conceito](#conceito)
2. [Mapa de complexidade](#mapa-de-complexidade)
3. [Campos de um método de pontuar](#campos-de-um-método-de-pontuar)
4. [Ações de link](#ações-de-link)
5. [Ações com resposta](#ações-com-resposta)
6. [Regras de cumprimento](#regras-de-cumprimento)
7. [Segurança do código secreto](#segurança-do-código-secreto)
8. [Respostas para o organizador](#respostas-para-o-organizador)
9. [Publicação exige ao menos uma tarefa](#publicação-exige-ao-menos-uma-tarefa)
10. [Catálogo de ações](#catálogo-de-ações)
11. [Como habilitar uma ação nova](#como-habilitar-uma-ação-nova)
12. [Fluxo de criação em 7 passos](#fluxo-de-criação-em-7-passos)
13. [Preview da página da campanha](#preview-da-página-da-campanha)
14. [Referência para desenvolvimento](#referência-para-desenvolvimento)

---

## Conceito

Numa campanha Viralt, o **participante ganha pontos cumprindo tarefas** definidas pelo organizador: visitar uma página, seguir um perfil, responder a uma pergunta, digitar um código etc. Cada tarefa é um **método de pontuar** (no SweepWidget, *entry method*). Ela diz o que o participante precisa fazer e quantos pontos ele ganha ao fazer.

**Pontos e entradas são a mesma unidade.** Cada ponto vale uma entrada no sorteio e soma no ranking. Quanto mais pontos, mais chances no sorteio ou melhor posição no ranking, conforme o tipo da campanha.

O catálogo tem 49 ações. Desde a feature 008, **41 estão disponíveis**:

- **36 ações de link** (incluindo Visitar página): o organizador informa um link, o participante abre e ganha os pontos. Veja [Ações de link](#ações-de-link).
- **5 ações com resposta**: Ação personalizada, Pergunta bônus, Código secreto, Carteira de criptomoedas e Adicionar à agenda. Veja [Ações com resposta](#ações-com-resposta).

As outras 8 continuam com o selo "Em breve" e são recusadas pelo servidor. A estrutura comum (campos e regras de cumprimento) vale para todas as ações e não muda quando uma ação nova é liberada.

---

## Mapa de complexidade

As 49 ações estão classificadas em 4 níveis. O mapa é a referência das próximas liberações.

| Nível | Critério | Ações | Status |
|---|---|---|---|
| **1. Link (honra)** | Mesmo mecanismo de Visitar página: o organizador informa um link e o participante abre. Muda só o nome, o ícone, o texto do botão e o texto padrão | Visitar página (1), Seguir no Instagram (2), Facebook (9), YouTube (10), TikTok (11), X (12), Pinterest (13), Threads (17), Twitch (18), LinkedIn (19), Telegram (20), Comentar no blog (21), Discord (23), Baixar o app (24), Deixar avaliação (25), Bluesky (26), Kick (27), Reddit (28), Spotify (29), SoundCloud (30), Tumblr (31), Medium (32), Etsy (33), Eventbrite (34), Feed RSS (35), Patreon (36), Steam (37), Snapchat (38), eBay (39), Podcast (40), Bandcamp (41), Substack (42), Financiamento coletivo (43), Product Hunt (44), Vimeo (45), Goodreads (48) | **Disponível** (36) |
| **2. Resposta do participante** | Sem integração externa: o participante digita algo e o sistema confere ou guarda | Ação personalizada (6), Pergunta bônus (7), Código secreto (8), Carteira de criptomoedas (22), Adicionar à agenda (49) | **Disponível** (5) |
| **3. Fluxo próprio, ainda sem integração** | Depende de moderação ou de uma regra nova de pontos | Indicar amigos (3), Assinar a newsletter (4), Enviar arquivo (5), Compra manual (16), Pesquisa (46), Bônus de fidelidade (47) | Em breve |
| **4. Integração externa** | Exige API de terceiros, OAuth ou webhook | Compra na Shopify (14), Compra no WooCommerce (15) e a verificação real de seguir em redes sociais (versões "verificadas" do nível 1) | Em breve |

As ações dos níveis 3 e 4 aparecem no construtor com o selo "Em breve", não podem ser selecionadas e são recusadas pelo servidor: `400` no `insert`/`update` (`entryType: tipo de ação indisponível`) e `entry_type_unavailable` no `complete-entry`.

```mermaid
flowchart LR
    n1["Nível 1: Link (honra)<br/>36 ações"]:::ok
    n2["Nível 2: Resposta do participante<br/>5 ações"]:::ok
    n3["Nível 3: Fluxo próprio<br/>6 ações"]:::soon
    n4["Nível 4: Integração externa<br/>2 ações + verificação de redes"]:::soon
    n1 --> n2 --> n3 --> n4
    classDef ok fill:#1f6f43,stroke:#2e9e60,color:#ffffff
    classDef soon fill:#4a4458,stroke:#6b6480,color:#ffffff
```

---

## Campos de um método de pontuar

### Campos comuns (todas as ações)

| Campo no construtor | Campo na API (`CampaignEntryDefinitionInfo`) | Coluna (`campaign_entries`) | Regra |
|---|---|---|---|
| **Rótulo** | `title` | `title` | Texto exibido ao participante. Obrigatório, até 300 caracteres. Vem preenchido com o texto padrão da ação (`entryActions.<key>.defaultLabel`, por exemplo "Siga-nos no Instagram") |
| **Pontos** | `entries` | `entries` | Inteiro ≥ 1. Padrão 1 |
| **Diária** | `daily` | `daily` | Se marcada, pode ser cumprida uma vez por dia. Se não, uma vez só |
| **Obrigatória** | `mandatory` | `mandatory` | O participante precisa cumpri-la antes das outras |
| **Liberar após N pontos** | `unlockAfterPoints` | `unlock_after_points` | Inteiro ≥ 0. `0` = liberada desde o início. Precisa ser `0` se a tarefa for obrigatória |

A **ordem** das tarefas (`sortOrder`, definida pelos botões Subir e Descer e gravada com `POST api/CampaignEntry/reorder`) é a mesma na página pública e no preview.

### Campos próprios por tipo

Os campos próprios reaproveitam colunas que já existiam em `campaign_entries`. A feature 008 adicionou só `event_start_at` e `event_end_at` (migration `AddEntryEventDates`).

| Tipo | Campo no construtor | API | Coluna | Regra |
|---|---|---|---|---|
| Link (36 tipos) | Link | `targetUrl` | `target_url` | Obrigatório, absoluto, `http`/`https`, até 500 caracteres |
| 6 Ação personalizada | Instrução | `instructions` | `instructions` | Obrigatória, até 500 caracteres |
| 6 Ação personalizada | Link | `targetUrl` | `target_url` | Opcional. Se informado, absoluto, `http`/`https`, até 500 |
| 7 Pergunta bônus | Pergunta | `entryLabel` | `entry_label` | Obrigatória, até 300 caracteres |
| 8 Código secreto | Código | `entryValue` | `entry_value` | Obrigatório, até 100 caracteres, sem espaço no início nem no fim. **Privado** (veja [Segurança do código secreto](#segurança-do-código-secreto)) |
| 8 Código secreto | Dica | `instructions` | `instructions` | Opcional, até 500 caracteres |
| 22 Carteira de criptomoedas | Rede (ex.: Ethereum, Bitcoin) | `entryLabel` | `entry_label` | Opcional, só como rótulo, até 60 caracteres |
| 49 Adicionar à agenda | Título do evento | `entryLabel` | `entry_label` | Opcional, até 300 caracteres. Sem título, vale o título da campanha |
| 49 Adicionar à agenda | Início do evento | `eventStartAt` | `event_start_at` | Opcional (`timestamp without time zone`, UTC) |
| 49 Adicionar à agenda | Fim do evento | `eventEndAt` | `event_end_at` | Opcional. Se houver início e fim, o fim precisa ser igual ou posterior ao início. **Sem fim, a campanha precisa ter data de término** |

No construtor, as datas do evento são editadas no fuso da campanha (`datetime-local`) e gravadas em UTC.

### Validação no servidor

O `CampaignEntryValidator` (FluentValidation) roda em `insert` e `update` e responde `400` com uma mensagem por campo:

| Mensagem | Quando |
|---|---|
| `entryType: tipo de ação indisponível` | O tipo não está em `EntryActionTypes.Enabled` (níveis 3 e 4) |
| `title: informe o rótulo` / `title: o rótulo deve ter no máximo 300 caracteres` | `title` vazio ou longo demais |
| `entries: os pontos devem ser no mínimo 1` | `entries < 1` |
| `unlockAfterPoints: não pode ser negativo` | `unlockAfterPoints < 0` |
| `unlockAfterPoints: uma ação obrigatória não pode ter desbloqueio` | `mandatory` com `unlockAfterPoints > 0` |
| `targetUrl: informe a URL da página` | Ação de link sem `targetUrl` |
| `targetUrl: informe uma URL absoluta http ou https` | `targetUrl` não absoluta ou fora de `http`/`https` (link, e ação personalizada com link) |
| `targetUrl: a URL deve ter no máximo 500 caracteres` | `targetUrl` longa demais |
| `instructions: informe a instrução` | Ação personalizada (6) sem instrução |
| `instructions: o texto deve ter no máximo 500 caracteres` | Instrução (6) ou dica (8) longa demais |
| `entryLabel: informe a pergunta` / `entryLabel: a pergunta deve ter no máximo 300 caracteres` | Pergunta bônus (7) |
| `entryValue: informe o código secreto` | Código secreto (8) sem código |
| `entryValue: o código deve ter no máximo 100 caracteres` | Código longo demais |
| `entryValue: o código não pode começar nem terminar com espaço` | Código com espaço nas pontas |
| `entryLabel: a rede deve ter no máximo 60 caracteres` | Carteira (22) |
| `entryLabel: o título do evento deve ter no máximo 300 caracteres` | Agenda (49) |
| `eventEndAt: o fim do evento deve ser igual ou posterior ao início` | Agenda (49) com fim antes do início |
| `eventEndAt: informe o fim do evento ou a data de término da campanha` | Agenda (49) sem `eventEndAt` numa campanha sem `endTime`. O validador não conhece a campanha: a regra é aplicada pelo `CampaignEntryService` (`insert`/`update`) e pelo `CampaignService` (publicação) |

Tarefa ou campanha de outro organizador responde `404`.

O construtor também mostra um **aviso** (que não bloqueia) quando o desbloqueio de uma tarefa é maior que a soma dos pontos das demais: essa tarefa nunca seria liberada.

### Alterações depois de publicada

- **Mudar os pontos** de uma tarefa vale só para os cumprimentos novos. Cada cumprimento guarda os pontos ganhos naquele momento (`client_entries.entries_earned`).
- **Mudar o código secreto** vale só para as tentativas futuras.
- **Remover** uma tarefa já cumprida mantém os pontos já ganhos. Os registros de cumprimento ficam com o FK nulo, e o total do participante não muda.

---

## Ações de link

As 36 ações de link (`EntryActionTypes.LinkTypes`) usam **o mesmo mecanismo de Visitar página**:

- o organizador informa o **link obrigatório** (absoluto, `http`/`https`, até 500 caracteres);
- o participante clica no botão do cartão, o link abre em nova aba e os pontos são creditados;
- não há verificação real: abrir o link conta como cumprido (**sistema de honra**, como no SweepWidget). A verificação real de seguir um perfil fica para o nível 4;
- o `entryValue` enviado no `complete-entry` é ignorado.

O que muda de uma ação para outra é só a apresentação:

| Item | Onde fica |
|---|---|
| Nome | `entryActions.<key>.name` |
| Texto padrão do rótulo | `entryActions.<key>.defaultLabel` |
| **Texto do botão** | `entryActions.<key>.cta` (por exemplo "Seguir no Instagram", "Inscrever-se no canal", "Entrar no Discord", "Avaliar"), nos três idiomas |
| Exemplo de link no campo | `entryActions.<key>.urlPlaceholder` |
| Ícone e cor da plataforma | `frontend/src/Services/entryActionCatalog.ts` (cores em `docs/design/entry-picker-redesign.md`) |

**Tarefa de link sem URL (legado).** O seed antigo criou tarefas de Instagram (tipo 2) sem link. Com o tipo liberado, essas tarefas:

- mostram o erro de URL no construtor, que exige o link antes de publicar;
- **não aparecem na página pública nem no widget** (`isEntryShownToParticipant`, em `entryMethodState.ts`). O preview do construtor continua mostrando o cartão;
- **não podem ser cumpridas**: o servidor responde `entry_type_unavailable`;
- se forem obrigatórias, **não bloqueiam** as demais tarefas.

---

## Ações com resposta

São as 5 ações do nível 2. Não dependem de serviço externo.

| Ação | O que o organizador configura | O que o participante faz | Conferência no servidor | Guarda a resposta? |
|---|---|---|---|---|
| **6 Ação personalizada** | Instrução e link opcional | Lê a instrução e clica em "Fiz". Se houver link, ele abre em nova aba | Nenhuma (honra) | Não |
| **7 Pergunta bônus** | A pergunta | Digita a resposta e clica em "Responder" | Resposta de 1 a 300 caracteres (após `Trim`), senão `INVALID_ANSWER` | Sim |
| **8 Código secreto** | O código (privado) e uma dica opcional | Digita o código e clica em "Enviar código" | Igual ao código do organizador, ignorando maiúsculas/minúsculas e espaços nas pontas, senão `WRONG_CODE`; limite de tentativas (`TOO_MANY_ATTEMPTS`) | Sim (o código acertado) |
| **22 Carteira de criptomoedas** | A rede (opcional, só rótulo) | Digita o endereço e clica em "Informar carteira" | 26 a 128 caracteres de `[A-Za-z0-9:_-]`, senão `INVALID_WALLET`. Não há consulta à blockchain | Sim |
| **49 Adicionar à agenda** | Título, início e fim do evento (opcionais) | Clica em "Adicionar à agenda" e escolhe "Baixar arquivo (.ics)" ou "Google Agenda" | Nenhuma (honra) | Não |

Na página pública, os cartões de pergunta, código e carteira têm um campo com rótulo e o botão de envio. O erro aparece dentro do cartão, numa região `aria-live`, traduzido pela chave `entryMethod.errors.<code>`. O botão de envio nunca fica desabilitado por campo vazio: o erro aparece no próprio campo.

### Adicionar à agenda

O evento é gerado **no navegador** (`frontend/src/Services/calendarLinks.ts`), sem backend nem serviço externo:

- **Arquivo `.ics`** (RFC 5545): um `VEVENT` com `UID`, `DTSTART`/`DTEND` em UTC, `SUMMARY` e `DESCRIPTION` com o link da campanha, baixado como Blob;
- **Google Agenda**: link `https://calendar.google.com/calendar/render?action=TEMPLATE&text=…&dates=…&details=…`.

Os pontos entram quando o participante escolhe uma das opções (honra), sem confirmar que o evento foi salvo.

Como o evento é montado:

| Dados da tarefa | Evento |
|---|---|
| Início e fim | Do início ao fim informados (se o fim não for posterior ao início, dura 1 hora) |
| Só início | 1 hora a partir do início |
| Só fim | 1 hora terminando no fim |
| Nenhum | 1 hora terminando na data de término da campanha |

Se não houver fim do evento nem data de término da campanha, a tarefa não pode ser salva nem publicada (veja [Publicação](#publicação-exige-ao-menos-uma-tarefa)).

---

## Regras de cumprimento

O participante cumpre uma tarefa com `POST api/Public/complete-entry` (anônimo), enviando o **token secreto** dele e, nas ações com resposta, o valor digitado em `entryValue`:

```json
{ "token": "<token secreto>", "entryId": 45, "entryValue": "VIRALT2026" }
```

Nas ações de link, na ação personalizada e na agenda, `entryValue` é ignorado.

As regras ficam no servidor (`EntryCompletionService`), não só na interface. São avaliadas **nesta ordem**, e a primeira que falha define a recusa:

1. **Corpo da requisição presente.**
2. **Participante válido**, achado só pelo token secreto. O código público de indicação (`referral_token`) não é aceito.
3. **Tarefa da mesma campanha** do participante. Uma tarefa de outra campanha é tratada como inexistente.
4. **Campanha aberta**: publicada, com `status` diferente de 3 (encerrada), 4 (pausada) e 5 (arquivada), e com o horário atual entre `startTime` e `endTime`.
5. **Tarefa cumprível**: tipo habilitado (`EntryActionTypes.Enabled`) e, nas ações de link, com `targetUrl` preenchida.
6. **Obrigatórias primeiro**: se a tarefa não é obrigatória e existe uma obrigatória ainda não cumprida, a tarefa é recusada. Uma obrigatória que ninguém consegue cumprir (tipo desabilitado ou link sem URL) **não bloqueia**.
7. **Desbloqueio**: se o total de pontos do participante é menor que `unlockAfterPoints`, a tarefa está bloqueada. A resposta traz `pointsMissing` (quantos pontos faltam).
8. **Única ou diária**:
   - tarefa não diária já cumprida é recusada;
   - tarefa diária já cumprida **no mesmo dia-calendário** é recusada. O dia vira à meia-noite no **fuso da campanha** (`campaigns.timezone`, IANA). Sem fuso, ou com fuso desconhecido, vale `America/Sao_Paulo`.
9. **Resposta por tipo** (feature 008), logo antes de gravar:
   - **8 Código secreto**: primeiro o bloqueio por tentativas (`TOO_MANY_ATTEMPTS`), depois a comparação (`WRONG_CODE`);
   - **7 Pergunta bônus**: resposta de 1 a 300 caracteres (`INVALID_ANSWER`);
   - **22 Carteira**: formato do endereço (`INVALID_WALLET`).

Se tudo passa, o servidor grava o cumprimento (`client_entries`) e soma os pontos em `clients.total_entries` num único `SaveChanges`. Nos tipos 7, 8 e 22, a resposta aparada (`Trim`) é gravada em `client_entries.entry_value`; nos demais tipos, a coluna fica `null`. Tentativas erradas não são gravadas.

### Limite de tentativas do código secreto

- **5 erros seguidos** por participante e tarefa bloqueiam novas tentativas por **10 minutos**.
- Durante o bloqueio, a resposta é `TOO_MANY_ATTEMPTS` com `retryAfterSeconds` (segundos até a próxima tentativa). O bloqueio é conferido **antes** da comparação, então nem o código certo passa enquanto ele vale.
- Um **acerto zera** a sequência de erros.
- O contador fica num `IMemoryCache` (singleton) com a chave `entry-secret-code:{clientId}:{entryId}`. Ele não é persistido: reiniciar a API zera os contadores. O cluster roda 1 réplica da API.

### Rate limit por IP

O `complete-entry` tem a policy de rate limit **`entry`**: **30 requisições por minuto por IP** (janela fixa). Acima disso, a API responde **`429`**. Vale para todas as tarefas, não só o código secreto.

### Respostas

Sucesso (`200`):

```json
{ "sucesso": true, "entriesEarned": 3, "totalEntries": 8, "completedAt": "2026-12-01T14:03:00" }
```

Recusa (`200` com `sucesso: false` e o campo `code`, que o frontend traduz pela chave `entryMethod.errors.<code>`):

| `code` | Quando |
|---|---|
| `invalid_request` | Corpo vazio |
| `client_not_found` | Token inválido (inclui o uso do `referral_token`) |
| `entry_not_found` | Tarefa inexistente ou de outra campanha |
| `campaign_closed` | Campanha não publicada, com status 3, 4 ou 5, antes de `startTime` ou depois de `endTime` |
| `entry_type_unavailable` | Tipo de ação não habilitado, ou ação de link sem URL |
| `mandatory_pending` | Existe obrigatória cumprível não cumprida e a tarefa não é obrigatória |
| `locked` | Total de pontos menor que `unlockAfterPoints` (com `pointsMissing`) |
| `already_completed` | Tarefa não diária já cumprida |
| `already_completed_today` | Tarefa diária já cumprida hoje, no fuso da campanha |
| `TOO_MANY_ATTEMPTS` | Código secreto bloqueado após 5 erros seguidos (com `retryAfterSeconds`) |
| `WRONG_CODE` | Código secreto diferente do código do organizador |
| `INVALID_ANSWER` | Pergunta bônus com resposta vazia ou acima de 300 caracteres |
| `INVALID_WALLET` | Endereço de carteira fora de 26–128 caracteres de `[A-Za-z0-9:_-]` |

Os códigos novos (feature 008) estão em maiúsculas; os antigos continuam em minúsculas. Exemplo de bloqueio:

```json
{ "sucesso": false, "code": "TOO_MANY_ATTEMPTS", "mensagem": "Too many wrong codes. Try again later", "retryAfterSeconds": 587 }
```

Acima de 30 requisições por minuto do mesmo IP, a resposta é `429`, sem corpo `sucesso`.

### Diagrama do cumprimento de tarefa

```mermaid
flowchart TD
    start(["Participante aciona o cartão<br/>(link, Fiz, Enviar ou agenda)"]) --> rl{"Até 30 req/min deste IP?"}
    rl -- não --> r429["HTTP 429"]
    rl -- sim --> body{"Corpo presente?"}
    body -- não --> r0["invalid_request"]
    body -- sim --> client{"Token secreto válido?"}
    client -- não --> r1["client_not_found"]
    client -- sim --> entry{"Tarefa existe e é da mesma campanha?"}
    entry -- não --> r2["entry_not_found"]
    entry -- sim --> openc{"Campanha aberta?<br/>publicada, status fora de 3/4/5, dentro do período"}
    openc -- não --> r3["campaign_closed"]
    openc -- sim --> type{"Tipo habilitado e,<br/>se for link, com URL?"}
    type -- não --> r4["entry_type_unavailable"]
    type -- sim --> mand{"Tarefa não obrigatória e há obrigatória<br/>cumprível pendente?"}
    mand -- sim --> r5["mandatory_pending"]
    mand -- não --> lock{"Total de pontos menor que unlockAfterPoints?"}
    lock -- sim --> r6["locked + pointsMissing"]
    lock -- não --> prev{"Já cumprida antes?"}
    prev -- não --> answer
    prev -- sim --> daily{"É diária?"}
    daily -- não --> r7["already_completed"]
    daily -- sim --> today{"Cumprida hoje no fuso da campanha?<br/>fallback America/Sao_Paulo"}
    today -- sim --> r8["already_completed_today"]
    today -- não --> answer{"Tipo da tarefa"}
    answer -- "8 Código secreto" --> blocked{"Bloqueado por tentativas?"}
    blocked -- sim --> r9["TOO_MANY_ATTEMPTS + retryAfterSeconds"]
    blocked -- não --> match{"Código confere?<br/>ignora caixa e espaços nas pontas"}
    match -- não --> fail["Soma 1 erro<br/>(5º erro bloqueia por 10 min)"]
    fail --> r10["WRONG_CODE ou TOO_MANY_ATTEMPTS"]
    match -- sim --> credit
    answer -- "7 Pergunta bônus" --> q{"Resposta de 1 a 300 caracteres?"}
    q -- não --> r11["INVALID_ANSWER"]
    q -- sim --> credit
    answer -- "22 Carteira" --> w{"26 a 128 caracteres de [A-Za-z0-9:_-]?"}
    w -- não --> r12["INVALID_WALLET"]
    w -- sim --> credit
    answer -- "Link, 6 e 49 (honra)" --> credit["Grava client_entries (entry_value só em 7, 8 e 22)<br/>e soma clients.total_entries num único SaveChanges"]
    credit --> ok(["sucesso: entriesEarned, totalEntries, completedAt"])
```

### Estados da tarefa na página pública

O frontend (`frontend/src/Services/entryMethodState.ts`) reflete as mesmas regras para mostrar o estado de cada cartão. O primeiro estado que se aplica vence:

| Estado | Condição | Botão / texto de apoio |
|---|---|---|
| `closed` | Campanha fora do período ou encerrada | Desabilitado, "Campanha encerrada" |
| `waitingMandatory` | Tarefa não obrigatória e existe obrigatória não cumprida | Desabilitado, "Conclua as tarefas obrigatórias primeiro" |
| `locked` | Total de pontos menor que o desbloqueio | Desabilitado com cadeado, "Faltam N pontos para liberar" |
| `doneToday` | Diária já cumprida hoje (fuso da campanha) | "Concluída hoje", "Disponível de novo amanhã" |
| `done` | Não diária já cumprida | "Concluída" |
| `available` | Caso contrário | Botão com o texto da ação (`entryActions.<key>.cta`) ou campo + envio, nas ações com resposta |

Um visitante não inscrito que toca numa tarefa é levado ao formulário de inscrição, com a dica "Inscreva-se para ganhar pontos".

---

## Segurança do código secreto

- O código fica em `campaign_entries.entry_value` e é **privado**:
  - o tipo GraphQL `CampaignEntryType` ignora `EntryValue` (junto de `ExternalProvider` e `ExternalEntryId`), então o código **nunca sai no GraphQL**, nem no schema público nem no admin;
  - a página pública e o widget nunca recebem o código.
- O organizador lê o código para editá-lo por **`GET api/CampaignEntry/list/{campaignId}`** (autenticado e filtrado pelo dono; outro dono recebe `404`).
- No construtor, o campo do código é do tipo senha, com o botão Mostrar/Ocultar. O resumo da tarefa recolhida mostra só "Código definido".
- A comparação é feita no servidor em **tempo constante**: os dois valores são aparados, convertidos para maiúsculas (invariante), passados por SHA-256 e comparados com `CryptographicOperations.FixedTimeEquals`. Nem o conteúdo nem o tamanho do código vazam pelo tempo de resposta. Um código em branco nunca confere.
- A força bruta é contida por dois limites: 5 erros seguidos por participante e tarefa bloqueiam por 10 minutos, e o `complete-entry` aceita até 30 requisições por minuto por IP.
- Só o código **acertado** fica guardado como resposta do participante. Tentativas erradas não são gravadas.

---

## Respostas para o organizador

O organizador vê as respostas das tarefas de **Pergunta bônus (7)**, **Código secreto (8)** e **Carteira de criptomoedas (22)** (`EntryActionTypes.AnswerTypes`).

### API

`GET api/Client/answers/{campaignId}`: autenticado e filtrado pelo dono. Campanha inexistente ou de outro organizador responde `404`.

```json
[
  { "clientId": 7, "entryId": 45, "entryType": 7, "entryTitle": "Qual seu sabor favorito?",
    "value": "Morango", "completedAt": "2026-12-06T15:00:00" }
]
```

- Vem de `client_entries` com o join nas tarefas da campanha, filtrado pelos tipos 7, 8 e 22 e com `entry_value` preenchido, ordenado por participante e data (`EntryAnswerService`).
- Tarefas de outros tipos ficam fora.

### Tela de participantes

Na lista de participantes da campanha (`ParticipantListPage`), a coluna **Respostas** mostra a contagem de respostas de cada participante e um botão que abre o modal **Respostas** (`AnswersModal.tsx`):

- uma seção por tarefa com resposta, na ordem das tarefas, com o ícone e o nome da ação;
- a tarefa sem resposta aparece como **"Sem resposta"**;
- as respostas de uma tarefa diária aparecem da mais recente para a mais antiga, com data e hora;
- o endereço da carteira tem um botão para copiar; o código secreto aparece como "código aceito";
- **todo valor é exibido como texto puro** (nunca interpretado como HTML), inclusive respostas com `<script>`;
- em telas pequenas, o modal ocupa a tela inteira.

As respostas são carregadas sob demanda, sem pesar a listagem. Exportação em planilha não faz parte desta versão.

---

## Publicação exige ao menos uma tarefa

Uma campanha só pode ser **publicada** se tiver ao menos um método de pontuar.

- `POST api/Campaign/insert` com `isPublished: true` é sempre recusado, porque uma campanha nova ainda não tem tarefas.
- `POST api/Campaign/update` com `isPublished: true`, numa campanha que **não estava publicada** e não tem tarefas, responde:

```json
{ "sucesso": false, "mensagem": "A campanha precisa de ao menos um método de pontuar para ser publicada." }
```

Campanhas antigas, já publicadas sem tarefas, continuam editáveis. Por isso o construtor cria a campanha com `isPublished: false`, salva as tarefas e os prêmios e só então publica com `update`.

**Agenda sem fim.** Publicar (`update` com `isPublished: true`) uma campanha **sem data de término** que tenha uma tarefa "Adicionar à agenda" **sem `eventEndAt`** é recusado com `PUBLISH_CALENDAR_WITHOUT_END`:

```json
{ "sucesso": false, "mensagem": "A ação \"Adicionar à agenda\" precisa do fim do evento ou da data de término da campanha." }
```

O erro do campo é `eventEndAt: informe o fim do evento ou a data de término da campanha`. A mesma regra vale ao salvar a tarefa (`insert`/`update` em `api/CampaignEntry`).

---

## Catálogo de ações

Os valores de `EntryActionType` são **fixos e nunca reutilizados**: ficam gravados como inteiro em `campaign_entries.entry_type`. No modal "Escolher ação" do construtor, as ações aparecem agrupadas por categoria (Redes sociais, Engajamento, Compras, Outros); dentro de cada grupo, as disponíveis vêm primeiro. Só as disponíveis são selecionáveis; as demais aparecem com o selo "Em breve".

**Status nesta versão: 41 disponíveis (níveis 1 e 2), 8 "Em breve" (níveis 3 e 4).**

| Valor | `EntryActionType` | Nome (pt) | Categoria | Nível | `kind` | Texto do botão (pt) | Status |
|---|---|---|---|---|---|---|---|
| 1 | `VisitPage` | Visitar página | Engajamento | 1 | `link` | Visitar página | **Disponível** |
| 2 | `InstagramFollow` | Seguir no Instagram | Redes sociais | 1 | `link` | Seguir no Instagram | **Disponível** |
| 3 | `ReferAFriend` | Indicar amigos | Engajamento | 3 | — | — | Em breve |
| 4 | `NewsletterSubscription` | Assinar a newsletter | Engajamento | 3 | — | — | Em breve |
| 5 | `UploadFile` | Enviar arquivo | Engajamento | 3 | — | — | Em breve |
| 6 | `CreateYourOwn` | Ação personalizada | Outros | 2 | `custom` | Fiz | **Disponível** |
| 7 | `BonusFormField` | Pergunta bônus | Engajamento | 2 | `question` | Responder | **Disponível** |
| 8 | `SecretCode` | Código secreto | Engajamento | 2 | `secretCode` | Enviar código | **Disponível** |
| 9 | `Facebook` | Facebook | Redes sociais | 1 | `link` | Curtir no Facebook | **Disponível** |
| 10 | `YouTube` | YouTube | Redes sociais | 1 | `link` | Inscrever-se no canal | **Disponível** |
| 11 | `TikTok` | TikTok | Redes sociais | 1 | `link` | Seguir no TikTok | **Disponível** |
| 12 | `X` | X (Twitter) | Redes sociais | 1 | `link` | Seguir no X | **Disponível** |
| 13 | `Pinterest` | Pinterest | Redes sociais | 1 | `link` | Seguir no Pinterest | **Disponível** |
| 14 | `ShopifyPurchase` | Compra na Shopify | Compras | 4 | — | — | Em breve |
| 15 | `WooCommercePurchase` | Compra no WooCommerce | Compras | 4 | — | — | Em breve |
| 16 | `ManualPurchase` | Compra manual | Compras | 3 | — | — | Em breve |
| 17 | `Threads` | Threads | Redes sociais | 1 | `link` | Seguir no Threads | **Disponível** |
| 18 | `Twitch` | Twitch | Redes sociais | 1 | `link` | Seguir na Twitch | **Disponível** |
| 19 | `LinkedIn` | LinkedIn | Redes sociais | 1 | `link` | Seguir no LinkedIn | **Disponível** |
| 20 | `Telegram` | Telegram | Redes sociais | 1 | `link` | Entrar no Telegram | **Disponível** |
| 21 | `BlogComment` | Comentar no blog | Engajamento | 1 | `link` | Comentar no blog | **Disponível** |
| 22 | `CryptoWallet` | Carteira de criptomoedas | Outros | 2 | `wallet` | Informar carteira | **Disponível** |
| 23 | `Discord` | Discord | Redes sociais | 1 | `link` | Entrar no Discord | **Disponível** |
| 24 | `DownloadApp` | Baixar o app | Engajamento | 1 | `link` | Baixar o app | **Disponível** |
| 25 | `LeaveReview` | Deixar avaliação | Engajamento | 1 | `link` | Avaliar | **Disponível** |
| 26 | `Bluesky` | Bluesky | Redes sociais | 1 | `link` | Seguir no Bluesky | **Disponível** |
| 27 | `Kick` | Kick | Redes sociais | 1 | `link` | Seguir na Kick | **Disponível** |
| 28 | `Reddit` | Reddit | Redes sociais | 1 | `link` | Entrar na comunidade | **Disponível** |
| 29 | `Spotify` | Spotify | Redes sociais | 1 | `link` | Seguir no Spotify | **Disponível** |
| 30 | `SoundCloud` | SoundCloud | Redes sociais | 1 | `link` | Seguir no SoundCloud | **Disponível** |
| 31 | `Tumblr` | Tumblr | Redes sociais | 1 | `link` | Seguir no Tumblr | **Disponível** |
| 32 | `Medium` | Medium | Redes sociais | 1 | `link` | Seguir no Medium | **Disponível** |
| 33 | `Etsy` | Etsy | Outros | 1 | `link` | Visitar a loja | **Disponível** |
| 34 | `Eventbrite` | Eventbrite | Outros | 1 | `link` | Inscrever-se no evento | **Disponível** |
| 35 | `Rss` | Feed RSS | Outros | 1 | `link` | Assinar o feed | **Disponível** |
| 36 | `Patreon` | Patreon | Redes sociais | 1 | `link` | Apoiar no Patreon | **Disponível** |
| 37 | `Steam` | Steam | Redes sociais | 1 | `link` | Adicionar à lista de desejos | **Disponível** |
| 38 | `Snapchat` | Snapchat | Redes sociais | 1 | `link` | Seguir no Snapchat | **Disponível** |
| 39 | `Ebay` | eBay | Outros | 1 | `link` | Visitar a loja | **Disponível** |
| 40 | `Podcast` | Podcast | Redes sociais | 1 | `link` | Ouvir o podcast | **Disponível** |
| 41 | `Bandcamp` | Bandcamp | Redes sociais | 1 | `link` | Seguir no Bandcamp | **Disponível** |
| 42 | `Substack` | Substack | Redes sociais | 1 | `link` | Assinar no Substack | **Disponível** |
| 43 | `Crowdfunding` | Financiamento coletivo | Outros | 1 | `link` | Apoiar o projeto | **Disponível** |
| 44 | `ProductHunt` | Product Hunt | Outros | 1 | `link` | Votar no Product Hunt | **Disponível** |
| 45 | `Vimeo` | Vimeo | Redes sociais | 1 | `link` | Seguir no Vimeo | **Disponível** |
| 46 | `Survey` | Pesquisa | Engajamento | 3 | — | — | Em breve |
| 47 | `LoyaltyBonus` | Bônus de fidelidade | Outros | 3 | — | — | Em breve |
| 48 | `Goodreads` | Goodreads | Redes sociais | 1 | `link` | Seguir no Goodreads | **Disponível** |
| 49 | `AddToCalendar` | Adicionar à agenda | Engajamento | 2 | `calendar` | Adicionar à agenda | **Disponível** |

Os textos em inglês e espanhol ficam em `frontend/public/locales/{en,es}/translation.json`. O desenho dos botões e cartões está em `docs/design/entry-methods.md` e `docs/design/components.md`.

O valor 3 (Indicar amigos) coincide com tarefas do seed antigo e continua indisponível. O valor 2 (Instagram) passou a ser de link: tarefas antigas sem link seguem as regras de [tarefa de link sem URL](#ações-de-link).

---

## Como habilitar uma ação nova

Cada ação nova terá a própria especificação (campos próprios, verificação, texto do botão). Antes de começar, confira o nível da ação no [Mapa de complexidade](#mapa-de-complexidade). Os pontos de alteração no código são sempre estes:

| # | Onde | O que fazer | Responsável |
|---|---|---|---|
| 1 | `backend/Viralt.DTO/Campaign/EntryActionType.cs` (enum) | Usar o valor que já existe. Nunca renumerar nem reutilizar um valor | `dotnet-developer` |
| 2 | `EntryActionTypes`, no mesmo arquivo | **Ação de link**: incluir o tipo em `LinkTypes` (ele entra em `Enabled` automaticamente, e passam a valer a URL obrigatória e a honra). **Outra ação**: incluir em `Enabled`; se o cumprimento guardar a resposta do participante, incluir também em `AnswerTypes` (ela passa a ser gravada em `client_entries.entry_value` e a aparecer em `GET api/Client/answers/{campaignId}`). Estar em `Enabled` libera o `insert`/`update` e o `complete-entry` | `dotnet-developer` |
| 3 | `backend/Viralt.Domain/Validators/CampaignEntryValidator.cs` | Ação de link: nada a fazer (o bloco `When(IsLink)` já cobre). Outra ação: adicionar um bloco `When(x => x.EntryType == (int)EntryActionType.<Tipo>, ...)` com as regras dos campos próprios, uma mensagem por campo. Regras que dependem da campanha ficam no `CampaignEntryService` (e no `CampaignService`, se afetarem a publicação) | `dotnet-developer` |
| 4 | `backend/Viralt.Domain/Services/EntryCompletionService.cs` | Se a ação conferir a resposta do participante, tratar o `entryValue` em `CheckAnswer`, com um `code` de recusa novo em `EntryCompletionCodes` (`EntryCompletionResult.cs`). Ações de honra não precisam de mudança | `dotnet-developer` |
| 5 | `backend/Viralt.GraphQL/Types/CampaignEntryType.cs` | Se a ação tiver um campo privado, garantir que ele está em `descriptor.Ignore(...)`. Campos novos públicos são expostos explicitamente | `dotnet-developer` |
| 6 | `frontend/src/Services/entryActionCatalog.ts` | Ação de link: incluir o tipo em `LINK_TYPES` (espelho de `LinkTypes`). Outra ação: incluir em `ANSWER_KINDS` com o `kind` dela e, se guardar resposta, em `ANSWER_TYPES`. `ENABLED_TYPES` é derivado dos dois. O `define()` preenche `kind`, `ctaKey` (`entryActions.<key>.cta`) e `extraFields` (por `KIND_FIELDS`). Um `kind` novo entra em `EntryActionKind` (`frontend/src/types/entryAction.ts`), em `KIND_FIELDS` e no cartão (`Components/EntryMethodCard`). Campos novos entram em `EntryActionExtraField`, na validação (`entryMethodValidation.ts`) e no passo do construtor (`steps/EntriesStep.tsx`). Se for plataforma, incluir a cor em `PLATFORM_TOKEN` | `react-developer` |
| 7 | `frontend/public/locales/{pt,en,es}/translation.json` | Conferir `entryActions.<key>.name` e `defaultLabel` e adicionar **`entryActions.<key>.cta`** (texto do botão), `urlPlaceholder` (ações de link), os rótulos e dicas dos campos novos e os erros novos em `entryMethod.errors.<code>`, nos três idiomas | `react-developer` |
| 8 | Testes | Cobrir validador, `EntryCompletionService`, GraphQL (campo privado fora), catálogo (contagem de disponíveis), validação, cartão e estados no frontend | `qa-developer` |

Se a ação precisar de uma coluna nova em `campaign_entries`, ela entra por migration EF Core, seguindo as convenções do banco (`snake_case`, `timestamp without time zone` para datas), como fez a `AddEntryEventDates`.

---

## Fluxo de criação em 7 passos

O construtor de campanhas (`CampaignBuilderPage`) segue esta ordem:

| # | Passo | Opcional | Conteúdo |
|---|---|---|---|
| 1 | Informações básicas | Não | Título, slug, descrição, imagem, tipo da campanha, datas e fuso, senha |
| 2 | **Métodos de pontuar** | Não | Lista de tarefas (veja abaixo) |
| 3 | Prêmios | Não | Lista de prêmios |
| 4 | Login | Sim | Campos pedidos na inscrição (nome, e-mail, telefone) e verificação de e-mail. Padrão: nome e e-mail obrigatórios, sem verificação |
| 5 | Aparência | Sim | Cores, tema e demais campos visuais |
| 6 | Configurações | Sim | Rastreamento, e-mail de boas-vindas, proteção (VPN e países), termos, redirecionamento |
| 7 | Revisar e publicar | — | Resumo de cada passo com o atalho "Editar", pendências e o botão Publicar |

```mermaid
flowchart LR
    s1["1. Informações básicas"] --> s2["2. Métodos de pontuar"]
    s2 --> s3["3. Prêmios"]
    s3 --> s4["4. Login<br/>(opcional)"]
    s4 --> s5["5. Aparência<br/>(opcional)"]
    s5 --> s6["6. Configurações<br/>(opcional)"]
    s6 --> s7["7. Revisar e publicar"]
```

- Os passos opcionais têm o selo "Opcional" e nunca bloqueiam o botão "Próximo". Se forem pulados, valem os padrões.
- **Pendências que impedem a publicação**: título vazio, nenhuma tarefa, tarefa inválida (incluindo tarefa de link sem URL e agenda sem fim numa campanha sem término) e nenhum prêmio (em campanha de sorteio). Cada pendência é um link para o passo correspondente.

### Passo "Métodos de pontuar"

1. Sem tarefas, o passo explica que o participante ganha pontos cumprindo tarefas e mostra o botão **Adicionar método de pontuar**.
2. O botão abre o modal **Escolher ação**, com o catálogo agrupado por categoria, o ícone e a cor de cada plataforma e a busca por nome.
3. Escolher uma ação adiciona um item à lista com Rótulo (texto padrão da ação), Pontos, Diária, Obrigatória e Liberar após N pontos, mais os campos próprios do tipo (veja [Campos próprios por tipo](#campos-próprios-por-tipo)). "Liberar após N pontos" fica desabilitado quando Obrigatória está marcada.
4. O código secreto é um campo de senha com o botão Mostrar/Ocultar.
5. Cada item tem os botões Subir, Descer e Remover. Remover uma tarefa já salva pede confirmação. Uma tarefa nova vem recolhida; o resumo da tarefa recolhida mostra o link (ações de link), a pergunta, "Código definido", a rede ou a data do evento.
6. Erros e avisos aparecem junto do campo: link inválido, campo obrigatório vazio, texto longo demais, fim do evento antes do início, pontos menores que 1 e desbloqueio inalcançável (só aviso).

---

## Preview da página da campanha

Em todos os passos, o organizador vê um preview da página pública, montado a partir dos dados **ainda não salvos** (campanha, prêmios e tarefas na ordem da lista).

- O preview usa o mesmo componente da página pública (`CampaignPageView`) em `mode="preview"`. Os botões e os campos de resposta ficam inertes: o preview não chama a API, não cria inscrições e não credita pontos.
- Cada cartão mostra o ícone, o nome e o texto do botão da ação. Tarefas de link sem URL aparecem no preview, mas não na página pública.
- **Telas a partir de 1280 px**: o preview fica numa coluna fixa à direita do formulário, dentro de uma moldura de celular de 375 px.
- **Telas menores**: o botão **Ver preview** abre o preview num modal em tela cheia. O modal fecha com `Esc` ou com o botão Fechar, e o foco volta ao botão.
- As alterações aparecem no preview em até 1 segundo.

A página pública (`/c/:slug`) é mobile-first: uma coluna centralizada, cartões de tarefa com botão de largura total e altura mínima de 44 px. No painel, o ícone de olho da lista de campanhas abre essa página em nova aba.

---

## Referência para desenvolvimento

### API do organizador (`api/CampaignEntry` e `api/Client`, autenticadas e filtradas pelo dono)

| Método | Rota | Descrição |
|---|---|---|
| GET | `/api/CampaignEntry/list/{campaignId}` | Lista as tarefas da campanha, **incluindo o código secreto** (`entryValue`), para o construtor |
| POST | `/api/CampaignEntry/insert` | Cria uma tarefa |
| POST | `/api/CampaignEntry/update` | Altera uma tarefa |
| POST | `/api/CampaignEntry/reorder` | Grava a ordem das tarefas |
| DELETE | `/api/CampaignEntry/delete/{id}` | Remove uma tarefa (os cumprimentos são mantidos) |
| GET | `/api/Client/answers/{campaignId}` | Respostas dos participantes nas tarefas 7, 8 e 22 |

Exemplos de corpo de `insert`/`update`:

```json
{
  "entryId": 0, "campaignId": 12, "entryType": 2,
  "title": "Siga-nos no Instagram", "entries": 3,
  "daily": false, "mandatory": false, "unlockAfterPoints": 0,
  "targetUrl": "https://instagram.com/exemplo", "sortOrder": 0
}
```

```json
{
  "entryId": 0, "campaignId": 12, "entryType": 8,
  "title": "Digite o código secreto", "entries": 5,
  "daily": false, "mandatory": false, "unlockAfterPoints": 0,
  "entryValue": "VIRALT2026", "instructions": "O código foi divulgado na live de sexta.",
  "sortOrder": 1
}
```

```json
{
  "entryId": 0, "campaignId": 12, "entryType": 49,
  "title": "Adicione o evento à sua agenda", "entries": 1,
  "daily": false, "mandatory": false, "unlockAfterPoints": 0,
  "entryLabel": "Live do sorteio", "eventStartAt": "2026-12-20T22:00:00", "eventEndAt": "2026-12-20T23:00:00",
  "sortOrder": 2
}
```

### API pública

| Método | Rota | Descrição |
|---|---|---|
| POST | `/api/Public/complete-entry` | Cumpre uma tarefa (anônimo, com o token secreto). Rate limit `entry`: 30/min por IP, `429` acima disso |

### GraphQL

- **Admin**: `campaignById(campaignId) { campaignEntries { entryId entryType title entries daily mandatory unlockAfterPoints sortOrder targetUrl icon entryLabel instructions eventStartAt eventEndAt } }`, filtrado pelo dono.
- **Público**: `campaign(slug) { campaignEntries { entryId entryType title entries daily mandatory unlockAfterPoints sortOrder targetUrl icon entryLabel instructions eventStartAt eventEndAt } }`.
- **Nunca expostos** (em nenhum schema): `entryValue` (código secreto), `externalProvider` e `externalEntryId`.
- **Participante**: `myEntries(token)` devolve todas as linhas de cumprimento (`entryId`, `completedAt`, `entriesEarned`, `status`). Uma tarefa diária pode ter várias linhas.

### Dados

```mermaid
erDiagram
    campaigns ||--o{ campaign_entries : "tem"
    campaigns ||--o{ clients : "tem"
    clients ||--o{ client_entries : "cumpre"
    campaign_entries ||--o{ client_entries : "é cumprida em"

    campaign_entries {
        bigint entry_id PK
        bigint campaign_id FK
        int entry_type
        varchar title
        int entries
        bool daily
        bool mandatory
        int unlock_after_points
        int sort_order
        varchar target_url "link (nível 1) ou link opcional (6)"
        varchar entry_label "pergunta (7), rede (22), título do evento (49)"
        varchar entry_value "código secreto (8), privado"
        varchar instructions "instrução (6), dica do código (8)"
        timestamp event_start_at "início do evento (49)"
        timestamp event_end_at "fim do evento (49)"
    }
    client_entries {
        bigint client_entry_id PK
        bigint client_id FK
        bigint entry_id FK
        timestamp completed_at
        int entries_earned
        varchar entry_value "resposta (7, 8, 22)"
    }
```

- `client_entries` é 1:N com `campaign_entries`: uma tarefa diária gera uma linha por dia cumprido. Há um índice em `(client_id, entry_id)`.
- `completed_at`, `event_start_at` e `event_end_at` são gravados em UTC (`timestamp without time zone`). A comparação de "mesmo dia" converte para o fuso da campanha.
- `client_entries.entry_value` guarda a resposta aparada, só nos tipos 7, 8 e 22; nos demais, fica `null`.

### Arquivos principais

| Camada | Arquivo |
|---|---|
| Catálogo e conjuntos (`LinkTypes`, `AnswerTypes`, `Enabled`) | `backend/Viralt.DTO/Campaign/EntryActionType.cs` |
| Códigos de recusa | `backend/Viralt.DTO/Campaign/EntryCompletionResult.cs` |
| Validação | `backend/Viralt.Domain/Validators/CampaignEntryValidator.cs` |
| Regras de cumprimento, código secreto e tentativas | `backend/Viralt.Domain/Services/EntryCompletionService.cs` |
| Regras que dependem da campanha (agenda sem fim) | `backend/Viralt.Domain/Services/CampaignEntryService.cs` |
| Respostas para o organizador | `backend/Viralt.Domain/Services/EntryAnswerService.cs` |
| Publicação | `backend/Viralt.Domain/Services/CampaignService.cs` |
| Rate limit `entry` e `IMemoryCache` | `backend/Viralt.Application/Startup.cs` |
| Endpoints | `backend/Viralt.API/Controllers/PublicController.cs`, `ClientController.cs`, `CampaignEntryController.cs` |
| GraphQL (campos privados fora) | `backend/Viralt.GraphQL/Types/CampaignEntryType.cs` |
| Migration das datas do evento | `backend/Viralt.Infra/Migrations/20261206205712_AddEntryEventDates.cs` |
| Catálogo (frontend: `kind`, `ctaKey`, cores) | `frontend/src/Services/entryActionCatalog.ts` |
| Estados do cartão e visibilidade de link sem URL | `frontend/src/Services/entryMethodState.ts` |
| Evento de agenda (`.ics` e Google Agenda) | `frontend/src/Services/calendarLinks.ts` |
| Validação do construtor | `frontend/src/Services/entryMethodValidation.ts` |
| Cartão da tarefa e formulário de resposta | `frontend/src/Components/EntryMethodCard/index.tsx`, `AnswerForm.tsx` |
| Modal de respostas | `frontend/src/Pages/ParticipantListPage/AnswersModal.tsx` |
| Especificações das features | `specs/005-campaign-entry-methods/`, `specs/008-simple-entry-methods/` |
