# Research: Métodos de pontuar do Instagram

## R1: Valores do enum

- **Decision**: `2 InstagramFollow` passa a ser **Seguir perfil**. Os tipos novos recebem os valores
  livres seguintes:
  - `52 InstagramVisitProfile`
  - `53 InstagramLike`
  - `54 InstagramComment`
  - `55 InstagramTagFriends`
  - `56 InstagramShare`
  - `57 InstagramPublishPost`
- Novo conjunto `EntryActionTypes.InstagramTypes` = {2, 52–57}.
- O tipo 2 **sai** de `LinkTypes`, que fica com 35 tipos, e passa a ter o mecanismo próprio do
  Instagram. `Enabled` passa de 49 para 55.
- **Rationale**: os valores nunca são reutilizados (data-model §3 da feature 005). Manter o 2 evita
  migrar linhas de `campaign_entries` e `client_entries`, porque as conclusões antigas continuam
  apontando para a mesma tarefa (SC-002).
- **Alternatives**:
  - Um tipo único "Instagram" com uma subação em coluna: quebraria o catálogo por tipo, os ícones, o
    i18n e o validador, que são todos por `entry_type`.
  - Manter o 2 em `LinkTypes`: o validador e o cartão do link genérico não sabem lidar com modo de
    verificação nem com publicação.

## R2: Frequência

- **Decision**: 2, 53, 54 e 55 entram em `OnceOnlyTypes`, então o validador recusa `daily: true`
  (regra que já existe). 52, 56 e 57 continuam aceitando "diária".
- **Rationale**: reaproveita a regra existente. A migration zera `daily` das tarefas tipo 2 antigas
  (FR-007).

## R3: Onde guardar os dados de cada ação

Todas as colunas já existem em `campaign_entries`, exceto `min_mentions`.

| Dado | Coluna | Tipos |
|---|---|---|
| Perfil (normalizado para `https://www.instagram.com/{usuario}/`) | `target_url` | 2, 52; opcional no 57 (conta a mencionar) |
| Publicação (`/p/{id}/` ou `/reel/{id}/`) | `target_url` | 53, 54, 55, 56 |
| Palavra exigida (pública, até 100) | `entry_label` | 54 (opcional) |
| Hashtags exigidas (até 100, ex.: `#marca #promo`) | `entry_label` | 57 |
| Instruções | `instructions` | 57 (opcional; nos outros também, como hoje) |
| Mínimo de amigos marcados (1–5) | **`min_mentions`** (nova, `int null`) | 55 |
| Modo de verificação | `require_verification` (já existe, sem uso até hoje) | todos: `false` = Confiança, `true` = Comprovante |

- **Rationale**: `entry_label` já é o texto público da tarefa (consentimento na feature 009). Usar
  `entry_value` seria um erro, porque ele é privado (código secreto) e nunca sai no GraphQL.
  `require_verification` existe desde a feature 001 e é exatamente o booleano de que precisamos.
  `min_mentions` tem significado próprio e não deve se misturar com `referral_limit`.
- Regras no `CampaignEntryValidator`:
  - 57 exige `require_verification = true` e pelo menos uma hashtag em `entry_label` ou um perfil em
    `target_url`;
  - 52 exige `require_verification = false` (só Confiança);
  - 55 exige `min_mentions` entre 1 e 5;
  - nos outros tipos, `min_mentions` precisa ser nulo.

## R4: Normalização e validação de links

- **Decision**: o helper `InstagramUrl`, no domínio, tem estas funções:
  - `TryNormalizeProfile(input)`: aceita `@usuario`, `usuario` e `http(s)://(www.|m.)instagram.com/usuario[/][?…]`.
    O usuário tem de 1 a 30 caracteres `[A-Za-z0-9._]`, sem ponto no início nem no fim e sem `..`.
    Recusa caminhos reservados (`p`, `reel`, `reels`, `explore`, `stories`, `accounts`, `direct`,
    `tv`). Devolve `https://www.instagram.com/{usuario}/` em minúsculas.
  - `TryNormalizePost(input)`: aceita `instagram.com/p/{id}`, `/reel/{id}` e `/{usuario}/p/{id}`, com
    `id` de 5 a 64 caracteres `[A-Za-z0-9_-]`. Devolve `https://www.instagram.com/p/{id}/` ou
    `/reel/{id}/`. Querystring e fragmento são descartados.
  - `TryNormalizeHandle(input)`: mesma regra de usuário, sem o "@", em minúsculas. Usado no @ do
    participante.
  - `IsInstagramUrl(url)`: diz se o host é `instagram.com`, `www.instagram.com` ou `m.instagram.com`
    e o protocolo é https. Serve para validar o link enviado como comprovante.
- **Rationale**: guardar uma forma só evita duplicidades e permite montar o rótulo "@marca" na página.
  O `instagr.am` não é aceito, por simplicidade.
- **Frontend**: o espelho em `Services/instagram.ts` dá retorno imediato no formulário. O backend é a
  fonte da verdade.

## R5: @ do participante

- **Decision**: nova coluna `clients.instagram_handle` (`varchar(30) null`, já normalizada) e índice
  único parcial `ux_clients_campaign_instagram_handle` em (`campaign_id`, `instagram_handle`), onde
  `instagram_handle is not null`.
- O @ é gravado no primeiro comprovante. Nos envios seguintes:
  - se for igual ao gravado, segue;
  - se for diferente, o participante pode trocar enquanto não tiver nenhum comprovante **aprovado**.
    Depois disso, o envio é recusado com `INSTAGRAM_HANDLE_LOCKED`.
- Um @ já usado por outro participante da campanha é recusado com `INSTAGRAM_HANDLE_TAKEN`. A corrida
  entre dois envios simultâneos é resolvida pelo índice único: a violação vira o mesmo código.
- O `myParticipant` (GraphQL) devolve o `instagramHandle` do próprio participante para preencher o
  campo. O `ClientPublicType` ignora o campo, para que ele não apareça em listas públicas.
- **Alternatives**: guardar o @ só em cada `client_entries.entry_value`. Não garante a unicidade
  (FR-010) e obrigaria a digitar de novo.

## R6: Comprovante: reaproveitar o `submit-entry`

- **Decision**: o `POST api/Public/submit-entry` (multipart) passa a aceitar as tarefas de Instagram
  com `require_verification = true`, com dois campos novos:
  - `instagramHandle` (obrigatório);
  - `proofUrl` (opcional).
- Exige **arquivo ou `proofUrl`**: um dos dois, ou os dois. O arquivo segue as regras da feature 009
  (tipo pela assinatura, até 10 MB, privado). O link precisa passar em `IsInstagramUrl`.
- A linha nasce com `status = 2` (pendente), `entries_earned = 0`, `entry_value = proofUrl` e
  `file_key` quando houver arquivo.
- As outras regras são as mesmas (`CheckRules`): campanha aberta, e-mail confirmado quando exigido,
  obrigatórias primeiro, desbloqueio por pontos e limite de 5 envios por minuto por IP.
- Também valem:
  - pendente bloqueia novo envio (`SUBMISSION_PENDING`);
  - tarefa "uma vez" aprovada bloqueia (`already_completed`);
  - tarefa "diária" aprovada hoje bloqueia até amanhã;
  - recusado libera novo envio.
- **Rationale**: é a moderação que já existe (FR-009), com a mesma tela, os mesmos endpoints
  `approve`/`reject` e o mesmo cálculo de pontos na aprovação.
- **Código novo**: `PROOF_REQUIRED`, quando não há arquivo nem link. Também `INVALID_PROOF_URL`,
  `INVALID_INSTAGRAM_HANDLE`, `INSTAGRAM_HANDLE_TAKEN` e `INSTAGRAM_HANDLE_LOCKED`.

## R7: Modo Confiança

- **Decision**: as tarefas de Instagram com `require_verification = false` são concluídas pelo
  `complete-entry`, como os links. O `entryValue` do participante é ignorado e os pontos entram na
  hora.
- O `complete-entry` numa tarefa em Comprovante (incluindo a 57) responde `PROOF_REQUIRED`.
- O `submit-entry` numa tarefa em Confiança responde `entry_type_unavailable`, que é o código que já
  existe para tipos não moderados.
- **Rationale**: mantém o comportamento atual do tipo 2, sem mudança para o participante.

## R8: Lista de moderação

- **Decision**: o `ListAsync` passa a incluir as linhas de tarefas de Instagram em Comprovante. Hoje
  ele filtra `IsModerated` e exige `FileKey`; o novo filtro aceita `FileKey` **ou** `entry_value`.
- O `EntrySubmissionInfo` ganha estes campos:
  - `proofUrl`;
  - `instagramHandle`, vindo do participante;
  - `hasFile`;
  - `requirement`, um resumo do que a tarefa pedia:
    - `targetUrl`;
    - `keyword`, ou as hashtags;
    - `minMentions`.
- O proxy do arquivo (`submission-file/{id}`) continua servindo só ao dono da campanha.

## R9: Contagens por tarefa

- **Decision**: o `GET api/CampaignEntry/list/{campaignId}` (owner) passa a devolver, em cada tarefa,
  `stats: { approved, pending, rejected }`, calculado por agrupamento em `client_entries`.
- O passo "Métodos de pontuar" mostra essas contagens nas tarefas de Instagram, e também nas
  moderadas, de graça.
- **Rationale**: atende ao FR-012 sem criar um endpoint novo.

## R10: Migration `InstagramEntryMethods`

- Adiciona as colunas `campaign_entries.min_mentions` e `clients.instagram_handle`, mais o índice
  único parcial.
- Dados: `UPDATE campaign_entries SET daily = false WHERE entry_type = 2`.
- Tarefas tipo 2 com `target_url` que não é do Instagram continuam funcionando (Confiança). Só são
  validadas quando o organizador editar, e então a mensagem pede um perfil do Instagram.

## R11: Frontend

- O catálogo ganha a categoria **`instagram`**, primeira da lista, com as 7 ações.
- Um novo `kind: 'instagram'` com `extraFields` por tipo:
  - `profile` (2, 52);
  - `post` (53–56);
  - `keyword` (54);
  - `minMentions` (55);
  - `hashtags`, com `profile` opcional (57);
  - `verificationMode` (todos, menos 52 e 57, que são fixos).
- `onceOnly` vem do tipo, não do kind.
- Cartão público:
  - **Confiança**: botão "Abrir no Instagram", que abre uma aba nova, e depois "Já fiz", que chama o
    `complete-entry`;
  - **Comprovante**: novo `InstagramProofForm`, com:
    - campo @, preenchido pelo `myParticipant`;
    - link ou print, reaproveitando o seletor de arquivo do `UploadForm`;
    - envio pelo `submit-entry`;
    - estados pendente e recusado, como os do upload.
- Moderação: a lista de envios mostra o @, o link (abre em nova aba com `rel=noopener`), o print
  quando houver e o requisito.
- i18n pt/en/es para os 7 tipos, os campos, as explicações de cada modo (FR-011) e os novos códigos.

## R12: Sem serviço externo

- **Decision**: nenhuma chamada ao Instagram ou à Meta, e nenhum secret novo. A verificação automática
  fica para uma feature futura (Q1: B).
