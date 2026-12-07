# Research: feature 009 (métodos de pontuar do nível 3)

## R1. Moderação: estado no próprio cumprimento (`client_entries.status`)

- **Decision**: o envio de arquivo (5) e a compra manual (16) gravam uma linha em `client_entries`
  com `status` de moderação:
  - `1` Aprovado (valor atual de todas as linhas; continua o padrão);
  - `2` Em análise;
  - `3` Recusado.

  Linhas em análise ou recusadas têm `entries_earned = 0` e não somam em `clients.total_entries`. Na
  aprovação, `entries_earned` recebe os pontos **atuais** da tarefa e o total é somado no mesmo
  `SaveChanges`. Colunas novas: `file_key`, `rejection_reason`, `reviewed_at`.
- **Rationale**: a coluna `status` já existe (padrão 1) e todas as regras de cumprimento já leem
  `client_entries`. Não é preciso tabela nova nem join extra para saber se a tarefa foi cumprida.
- **Alternatives**:
  - Reusar a tabela legada `submissions`: descartado. Ela é de concurso (legenda, votos), sem
    vínculo com a tarefa, e misturaria dois fluxos.
  - Tabela `entry_submissions` separada: descartado. Duplicaria as regras de "já cumprida" e
    "obrigatória primeiro".

## R2. Regras de cumprimento com moderação

- **Decision**: no `EntryCompletionService`, ao avaliar "já cumprida" e "obrigatória primeiro":
  - linha **aprovada** conta como cumprida (como hoje);
  - linha **em análise** bloqueia um novo envio da mesma tarefa (`SUBMISSION_PENDING`) e **conta como
    cumprida para "obrigatória primeiro"** (o participante não fica travado esperando a análise);
  - linha **recusada** é ignorada (o participante pode reenviar).

  A tarefa diária usa só as linhas aprovadas ou em análise do dia.
- **Rationale**: evita travar a página inteira por causa de uma análise lenta. O risco (participante
  avançar com envio que será recusado) é baixo, porque os pontos das outras tarefas não dependem da
  aprovação.
- **Alternatives**: tratar "em análise" como não cumprida para obrigatórias: descartado pela
  experiência ruim.

## R3. Arquivos privados no S3

- **Decision**:
  - Os arquivos vão para o mesmo bucket (`emagine`, prefixo `viralt/`), em
    `submissions/{campaignId}/{guid}.{ext}`, com **ACL privada** (`S3CannedACL.Private`).
  - O banco guarda só a chave (`client_entries.file_key`), nunca a URL.
  - A chave **nunca** é enviada ao frontend: o organizador abre o arquivo por um endpoint
    autenticado que lê o objeto do S3 e devolve o conteúdo (`GET api/Client/submission-file/{id}`),
    com `Content-Disposition: inline` para imagens e PDF, e `X-Content-Type-Options: nosniff`.
  - `IImageAppService` ganha `UploadSubmissionAsync` (imagens + PDF, ACL privada) e `OpenReadAsync`.
- **Rationale**: a constitution define URLs públicas e permanentes para **imagens de campanha**.
  Arquivos de participantes (comprovantes podem ter dados pessoais) exigem o oposto. A ACL privada
  impede o acesso direto mesmo que a chave vaze; o GUID de 128 bits torna a chave impossível de
  adivinhar; o proxy autenticado aplica o filtro por dono já usado no painel.
- **Alternatives**:
  - URL pré-assinada com validade curta: viável, mas expõe o endereço do provedor ao navegador e
    depende de o provedor honrar a assinatura em todos os ambientes (MinIO local, Spaces). O proxy é
    mais simples de testar.
  - Bucket separado: descartado, a constitution fixa o bucket `emagine`.
- **Desvio registrado** em Complexity Tracking (plan.md).

## R4. Tipos e tamanho aceitos

- **Decision**: JPG, PNG, WEBP, GIF e PDF, até **10 MB**, com o tipo detectado pela assinatura
  (magic bytes). O PDF é reconhecido por `%PDF-`. O limite é aplicado no endpoint
  (`RequestSizeLimit` e conferência do tamanho) e no serviço.
- **Rationale**: reaproveita a detecção por assinatura da feature 007 e cobre fotos e comprovantes.
- **Alternatives**: vídeo: fora do escopo (tamanho e custo de moderação).

## R5. Envio de arquivo: endpoint multipart próprio

- **Decision**: `POST api/Public/submit-entry` (anônimo, `multipart/form-data`: `token`,
  `entryId`, `file`, `orderNumber` opcional). As regras de cumprimento são as mesmas do
  `complete-entry` (mesma ordem), seguidas das regras de arquivo. Rate limit próprio
  **`entry-upload`: 5 envios por minuto por IP**. O `complete-entry` recusa os tipos 5 e 16 com
  `FILE_REQUIRED`.
- **Rationale**: o `complete-entry` é JSON; misturar upload nele complicaria o contrato. Um limite
  mais baixo protege armazenamento e banda.
- **Alternatives**: upload em duas etapas (subir o arquivo e depois cumprir com a chave): descartado,
  criaria arquivos órfãos e chaves expostas ao cliente.

## R6. Indicar amigos: crédito automático na inscrição

- **Decision**:
  - Na inscrição com `?ref=` válido (código público, e-mail diferente do de quem indicou, e-mail
    ainda não inscrito), a `Referral` é **sempre** registrada.
  - Se a campanha tem uma tarefa tipo 3 habilitada, o `EntryCompletionService` ganha o método
    `CreditReferral(referrerClientId, campaign)`, que aplica as regras de cumprimento para quem
    indicou (campanha aberta, obrigatória primeiro, desbloqueio) **e** o limite
    (`campaign_entries.referral_limit`, nulo = sem limite). Passando, grava uma linha em
    `client_entries` (uma por indicação) com os pontos da tarefa e soma o total. `Referral` ganha
    `entry_id` e `bonus_entries_awarded` recebe os pontos (ou 0).
  - Sem tarefa, ou com a tarefa bloqueada, nada é creditado e **não há crédito retroativo**.
  - O ponto fixo (`const int bonusEntries = 1` no `PublicController`) é removido (clarificação Q2).
  - O `complete-entry` recusa o tipo 3 com `REFERRAL_AUTOMATIC`.
  - Só uma tarefa tipo 3 por campanha (`DUPLICATE_REFERRAL_ENTRY`, no `CampaignEntryService`); a
    tarefa não pode ser diária.
- **Rationale**: o registro de indicação já existe; a tarefa só decide os pontos. Crédito retroativo
  exigiria reprocessar indicações quando a tarefa fosse liberada, sem ganho claro.
- **Alternatives**: contar indicações sob demanda (sem linha em `client_entries`): descartado; o
  total do participante precisa ser somado na hora, como nas demais tarefas.

## R7. Verificação de e-mail

- **Decision**: ignorada nesta feature. Não existe fluxo que marque `clients.email_verified` (só a
  opção `require_email_verification` na campanha). Exigir verificação deixaria indicação e
  fidelidade impossíveis nessas campanhas.
- **Alternatives**: implementar a verificação por e-mail: fora do escopo (feature própria).

## R8. Pesquisa: definição e respostas em JSON

- **Decision**:
  - Definição: coluna `campaign_entries.survey_data` (`jsonb`) com a lista de perguntas
    (`{ id, text, kind: text|single|multiple, required, options: [{ id, text }] }`). Os `id` são
    strings curtas geradas pelo frontend e conferidas pelo validador (únicos por pesquisa).
  - Respostas: coluna `client_entries.answer_data` (`jsonb`) com um retrato
    (`[{ questionId, question, answer: string | string[] }]`): o texto da pergunta e das opções
    **da época**.
  - `complete-entry` ganha o campo `surveyAnswers: [{ questionId, text?, optionIds? }]`. O servidor
    confere obrigatórias, tamanho (texto até 300), que as opções existem e a cardinalidade
    (`single` = 1). Recusa: `INVALID_SURVEY` com `erros` por pergunta.
- **Rationale**: a pesquisa é lida e gravada inteira com a tarefa e nunca é consultada por pergunta;
  o retrato preserva a resposta mesmo se o organizador mudar a pesquisa (edge case da spec).
- **Alternatives**: tabelas `entry_questions`/`entry_question_options`/`client_answers`: mais
  migrations e mapeamentos sem consulta que justifique. A tabela `campaign_entry_options` existente
  não tem o nível "pergunta".

## R9. Newsletter: consentimento no cumprimento

- **Decision**:
  - O texto de consentimento usa `campaign_entries.entry_label` (até 300, obrigatório para o tipo 4).
  - O `complete-entry` exige `consent: true` (`CONSENT_REQUIRED`) e que o participante tenha e-mail
    (`EMAIL_REQUIRED`). Grava o texto aceito em `client_entries.entry_value` (300, cabe).
  - Exportação: `GET api/Client/newsletter/{campaignId}` (dono), CSV UTF-8 com BOM, colunas
    `Nome, E-mail, Data, Consentimento`, com escape de aspas e neutralização de fórmulas (`=`, `+`,
    `-`, `@` no início ganham `'`).
  - Uma vez só (a opção Diária fica desabilitada para o tipo 4).
- **Rationale**: reaproveita colunas existentes; o CSV atual de participantes não escapa aspas nem
  fórmulas, então o novo segue a forma segura sem mexer no antigo.

## R10. Bônus de fidelidade

- **Decision**:
  - Mínimo em `campaign_entries.min_previous_campaigns` (1 a 10, padrão 1).
  - Elegível se `COUNT(DISTINCT campaign_id)` de `clients` com o mesmo e-mail normalizado, em
    **outras** campanhas do **mesmo dono** (`campaigns.user_id`), for ≥ mínimo. Uma consulta no
    repositório de clientes.
  - Recusas: `EMAIL_REQUIRED`, `LOYALTY_NOT_ELIGIBLE` (mensagem fixa, sem números).
  - Uma vez só (sem Diária).
- **Rationale**: participação = inscrição; e-mail normalizado já é a chave de unicidade da
  inscrição.

## R11. Códigos de recusa novos

`FILE_REQUIRED`, `INVALID_FILE_TYPE`, `FILE_TOO_LARGE`, `SUBMISSION_PENDING`, `REFERRAL_AUTOMATIC`,
`INVALID_SURVEY`, `CONSENT_REQUIRED`, `EMAIL_REQUIRED`, `LOYALTY_NOT_ELIGIBLE` (maiúsculas, como os
da feature 008). Traduzidos em `entryMethod.errors.<code>` nos 3 idiomas.

## R12. Participante vê o estado do envio

- **Decision**: o GraphQL público `myEntries(token)` já expõe `status`; passa a expor também
  `rejectionReason` (só o próprio participante, pelo token secreto). Nunca expõe `fileKey`,
  `answerData` de terceiros nem a chave do arquivo. `entryMethodState.ts` ganha os estados
  `pending` ("Em análise") e `rejected` ("Recusado: motivo", com reenvio).
- O `CampaignEntryType` expõe os campos públicos novos (`referralLimit`, `minPreviousCampaigns`,
  `surveyData`); o cartão de indicação mostra o contador a partir de `myEntries` (linhas do tipo 3).
