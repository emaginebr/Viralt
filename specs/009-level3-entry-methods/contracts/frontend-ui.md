# Contrato de interface: feature 009

## Design (ux-designer) — gate antes do react-developer

| Item | Entrega |
|---|---|
| D1 | Cartões públicos: indicação (link, Copiar, Compartilhar, contador "N de M", estado bloqueado), envio (seletor de arquivo com tipos/limite, número do pedido, estados Em análise / Recusado com motivo e reenvio / Concluída), pesquisa (perguntas de texto, rádio e checkbox, erros por pergunta), newsletter (caixa de consentimento + confirmar), fidelidade (Resgatar bônus + recusa) |
| D2 | Construtor: editor de pesquisa (adicionar, reordenar, remover perguntas e opções, tipo, obrigatória), campos do nível 3 e resumos na tarefa recolhida |
| D3 | Moderação na tela de participantes: contador de pendentes, filtro, lista de envios, visualizador (imagem inline / PDF em nova aba), Aprovar / Recusar com motivo |
| D4 | Textos (pt) dos estados e erros; mockups HTML com axe 0 violações a 375 e 1280 px |

## Catálogo (`entryActionCatalog.ts`)

- `ANSWER_KINDS` ganha: 3 `referral`, 4 `newsletter`, 5 `upload`, 16 `purchase`, 46 `survey`,
  47 `loyalty`. `ANSWER_TYPES` ganha 46. `ENABLED_TYPES` = 47.
- `EntryActionKind` ganha os 6 kinds; `KIND_FIELDS` e `EntryActionExtraField` ganham
  `referralLimit`, `consentText` (`entryLabel`), `orderNumberLabel` (`entryLabel`), `survey`,
  `minPreviousCampaigns`.
- Kinds `referral`, `newsletter`, `loyalty`: o checkbox Diária fica desabilitado.

## Construtor (`EntriesStep` / `EntryKindFields`)

| Kind | Campos | Resumo recolhido |
|---|---|---|
| referral | Limite de indicações (opcional) | "Sem limite" / "Até N indicações" |
| newsletter | Texto de consentimento (obrigatório) | Início do texto |
| upload | O que enviar (obrigatório) | Início do texto |
| purchase | Instruções (opcional), rótulo do número do pedido (opcional) | "Comprovante" (+ "com número do pedido") |
| survey | Introdução (opcional) + editor de perguntas | "N perguntas" |
| loyalty | Mínimo de campanhas anteriores (1–10) | "Quem participou de N campanha(s)" |

Validação local espelha o validador do servidor (`entryMethodValidation.ts`). Segunda tarefa de
indicação: o seletor mostra a ação desabilitada com "Já adicionada".

## Página pública (`EntryMethodCard`)

- `referral`: usa o `referralLink` do participante; contador a partir de `myEntries` (linhas do tipo
  3); com limite atingido, "Limite atingido"; tarefa bloqueada: texto explicando que indicações só
  pontuam depois de liberar. Sem botão de cumprir.
- `upload`/`purchase`: `<input type="file" accept="image/jpeg,image/png,image/webp,image/gif,application/pdf">`
  com rótulo, tipos e limite descritos; checagem local de tamanho (10 MB) e tipo; envio via
  `publicService.submitEntry` (`FormData`). Estados novos em `entryMethodState.ts`:
  `pending` ("Em análise") e `rejected` ("Recusado: {motivo}", permite reenviar).
- `survey`: `fieldset`/`legend` por pergunta; erros por pergunta com `aria-describedby`; resumo de
  erro em `aria-live`.
- `newsletter`: checkbox com o texto do organizador como `label`; erro se não marcado.
- `loyalty`: botão "Resgatar bônus"; recusa em `aria-live`.
- Preview: todos inertes.

## Participantes (`ParticipantListPage`)

- Aba ou seção **Envios** com contador de pendentes (badge com texto, não só cor), filtro por status,
  lista com participante, tarefa, data, número do pedido e ações.
- Visualizador: imagem carregada via `fetch` autenticado (`clientService.getSubmissionFile` → Blob
  → `URL.createObjectURL`, revogado ao fechar); PDF abre em nova aba a partir do Blob.
- Recusar abre um campo de motivo (opcional, até 300) com confirmação.
- Botão **Exportar newsletter (CSV)** quando a campanha tem tarefa tipo 4.
- Modal "Respostas": seção da pesquisa com pergunta → resposta (lista para múltipla), texto puro.

## i18n

Chaves novas em `entryActions.<key>.cta`, campos do construtor, estados `pending`/`rejected`,
moderação, exportação e `entryMethod.errors.<code>` dos 9 códigos novos, em pt, en e es.
