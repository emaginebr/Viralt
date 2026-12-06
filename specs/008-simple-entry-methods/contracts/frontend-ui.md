# Contrato: frontend (`react-developer`) e design (`ux-designer`)

## Design (`ux-designer`, `docs/design/`)

| # | Entrega |
|---|---|
| D1 | Texto do botão (pt) das 40 ações. Ex.: "Seguir no Instagram", "Inscrever-se no canal", "Entrar no Discord", "Avaliar", "Baixar o app" |
| D2 | Cartão público das ações de resposta: código secreto, pergunta e carteira. Campo com rótulo, botão Enviar, erro inline (código incorreto, tentativas esgotadas com tempo, resposta inválida) e sucesso. Também a ação personalizada (instrução e "Fiz") e a agenda (botão com menu "Baixar .ics" / "Google Agenda") |
| D3 | Campos próprios no construtor (passo Como pontuar) para os tipos 6, 7, 8, 22 e 49. O código é um campo com "mostrar/ocultar" |
| D4 | Modal "Respostas" na lista de participantes |

As entregas vão para `components.md` (seções novas) e `entry-methods.md`, com mockups em
`mockups/`.

## Catálogo (`Services/entryActionCatalog.ts`, `types/entryAction.ts`)

- `ENABLED_TYPES` espelha os 41 tipos do backend.
- `EntryActionDefinition` ganha:
  - `kind`: `'link' | 'custom' | 'question' | 'secretCode' | 'wallet' | 'calendar'`;
  - `ctaKey`.
- `EXTRA_FIELDS`:
  - link: `targetUrl`;
  - 6: `instructions` e `targetUrl` (opcional);
  - 7: `entryLabel`;
  - 8: `entryValue` e `instructions`;
  - 22: `entryLabel`;
  - 49: `entryLabel`, `eventStartAt` e `eventEndAt`.
- `entryMethodValidation.ts` replica o data-model §3.

## Construtor (`steps/EntriesStep.tsx`)

- O formulário de cada tarefa renderiza os campos próprios conforme o `kind`, cada um com rótulo,
  dica e erro.
- O código secreto usa `type="password"`, com o botão de mostrar.
- O resumo da tarefa recolhida mostra:
  - o link, para o tipo link;
  - a pergunta;
  - "Código definido", sem mostrar o código;
  - a rede;
  - a data do evento.

## Página pública, widget e preview (`Components/EntryMethodCard`, `entryMethodState.ts`)

- **Tipo link**: igual ao VisitPage, com o ícone, a cor e o `ctaKey` da plataforma.
- **Pergunta, código e carteira**: campo e botão Enviar, chamando `complete-entry` com o
  `entryValue`. O erro vem do `code` (`WRONG_CODE`, `TOO_MANY_ATTEMPTS` com tempo,
  `INVALID_ANSWER`, `INVALID_WALLET`) e é anunciado em `aria-live`.
- **Personalizada**: mostra a instrução e o botão "Fiz". Se houver link, ele abre em nova aba.
- **Agenda**: menu com "Baixar arquivo (.ics)" e "Google Agenda". O `.ics` é gerado no cliente
  (RFC 5545); a URL do Google usa `action=TEMPLATE`. Os pontos entram ao escolher uma opção.
- **No preview**: os campos aparecem desabilitados, como hoje.
- **Tarefa de link sem URL** (legado): não aparece na página pública.

## Lista de participantes (`Pages/ParticipantListPage`)

- `Services/clientService.ts` ganha `getAnswers(campaignId)`, que chama `GET api/Client/answers/{id}`.
- A coluna "Respostas" mostra a contagem e um botão que abre o modal (D4) com as respostas do
  participante agrupadas por tarefa, em texto puro. Se não houver resposta, mostra "Sem resposta".

## i18n (pt, en e es)

- `entryActions.<key>.cta` para as 40 ações;
- rótulos e dicas dos campos novos;
- os erros por `code`;
- o modal de respostas.

## Testes Vitest

- **Catálogo**: 41 disponíveis e os níveis 3 e 4 indisponíveis.
- **Validação por tipo**.
- **`EntriesStep`**: campos por tipo e código mascarado.
- **`EntryMethodCard`**:
  - link com o CTA da plataforma;
  - pergunta, código e carteira enviando `entryValue` e mostrando os erros;
  - agenda gerando `.ics` e URL do Google.
- **Lista de participantes**: modal de respostas, com "Sem resposta" e texto escapado.
