# Validação: feature 008

## T001: base antes da mudança

- `dotnet test`: 403 aprovados, 1 ignorado (S3Integration), 0 falhas.
- `npm test` (Vitest): 21 arquivos, 290 testes aprovados.
- `npm run build`: ok no fim da feature 007 (commit ca2787e), sem mudança no frontend desde então.

## T002: documentação existente × data-model

- O roteiro "Como habilitar uma ação nova" (`docs/METODOS_DE_PONTUAR.pt-BR.md`) bate com o
  plano: enum fixo, `Enabled`, blocos `When` no validador, `ENABLED_TYPES`/`EXTRA_FIELDS`, i18n,
  testes e migration para colunas novas.
- **Divergência**: o roteiro não prevê conjuntos (`LinkTypes`/`AnswerTypes`), o texto do botão por
  ação (`ctaKey`), nem o `kind`. Isso fica para o `analyst` atualizar (T045).
- A seção "Conceito" diz que só Visitar página está disponível; fica desatualizada após esta
  feature (T045).

## T007: gate de design (aprovado)

Entregas: `docs/design/entry-methods.md` §9 (D1), `docs/design/components.md` §27–§30 (D2–D4 e
textos), mockups `entry-answer-cards.html` e `participant-answers-modal.html`.

- axe-core 2.1 A/AA: 0 violações nos dois mockups; sem rolagem horizontal de 375 a 1024 px; alvos
  ≥ 44 px; pares de cor AA nos dois temas; sem token novo.
- Cor da plataforma só no bloco do ícone (decorativo); o botão segue `accent` (10,44:1), porque
  branco sobre Bluesky/Reddit/SoundCloud/Etsy ficaria abaixo de 4,5:1. **Aprovado.**
- Erros em região `aria-live="assertive"` fixa, esvaziada a cada envio; `TOO_MANY_ATTEMPTS` com
  minutos e horário, sem contagem regressiva. **Aprovado.**
- Enviar nunca desabilitado por campo vazio (erro local). **Aprovado.**
- "Fiz" abre o link (se houver) e credita, conforme o contrato, com aviso "Abre {site} em nova
  aba." **Aprovado.**
- Código no construtor como senha com Mostrar/Ocultar e resumo "Código definido". **Aprovado.**
- Modal "Respostas" com seções por tarefa, "Sem resposta" e texto puro (prova com `<script>`).
  **Aprovado.**

## T041: testes e build

- `dotnet test`: 617 testes, 616 aprovados, 1 ignorado (S3Integration), 0 falhas (antes: 404).
- `npm test`: 27 arquivos, 359 testes aprovados (antes: 290), após o ajuste do 429 e do menu da agenda.
- `npm run build`: ok (tsc + vite).

## T042: Docker e quickstart

Ambiente: WSL2, `DB_PORT=5433` (5432 é do pontua-db), **`API_PORT=5001`** e
`VITE_API_URL=http://localhost:5001` (5000 é do `anjoo_web`, de outro projeto, que não foi parado),
`DB_MIGRATE_ON_STARTUP=true`; migration `AddEntryEventDates` aplicada na subida (`/health` ok).

Fluxo de API (`scratchpad/s3/flow8.cjs`):

| Passo | Resultado |
|---|---|
| Link Instagram sem URL / tipo 3 / código vazio | 400 com o erro do campo / "tipo de ação indisponível" / "informe o código secreto" |
| Criar link, código, pergunta, carteira, personalizada, agenda | 200 |
| Publicar com agenda sem fim e campanha sem término | 400 `EVENT_END_REQUIRED` |
| Publicar com término | 200, status 2 |
| Cumprir Instagram | +5 pontos |
| Código errado 5× | `WRONG_CODE` ×4, depois `TOO_MANY_ATTEMPTS` + `retryAfterSeconds: 600`; o código certo segue bloqueado |
| Código `" viralt2026 "` (outra participante) | aceito |
| Pergunta vazia / com `<script>` | `INVALID_ANSWER` / aceita |
| Carteira `abc` / válida | `INVALID_WALLET` / aceita |
| Personalizada, agenda, agenda de novo | +5, +5, `already_completed` |
| `answers` (dono) | pergunta, carteira e código acertado; tentativas erradas fora |
| `answers` e `list` de outro dono | 404 |

## T043: segredo e rate limit

- GraphQL público `campaign(slug)` não contém o código; pedir `entryValue` dá erro de schema
  ("field does not exist"). O HTML de `/c/<slug>` e o DOM renderizado não contêm o código.
- `list` do dono devolve o código.
- Rate limit `entry`: 429 na 31ª chamada da janela de 1 minuto. Na UI, o formulário mostra
  "Muitas tentativas em pouco tempo. Aguarde um minuto e tente de novo." (antes do ajuste aparecia
  a mensagem de falha de conexão; corrigido pelo `react-developer`).

## T044: axe e interface (`scratchpad/axe/ui8.cjs`)

| Tela | 375 px | 1280 px |
|---|---|---|
| Página pública, tom claro (inicial, após erro de código, menu da agenda aberto) | 0 | 0 |
| Página pública, tom escuro (idem) | 0 | 0 |
| Construtor, passo Como pontuar | 0 | 0 |
| Modal "Escolher ação" | 0 | 0 |
| Lista de participantes e modal "Respostas" | 0 | 0 |

- Sem rolagem horizontal na página pública.
- Modal "Escolher ação": 41 disponíveis; indisponíveis só os 8 dos níveis 3 e 4 (newsletter,
  enviar arquivo, indicar amigos, pesquisa, compra manual, Shopify, WooCommerce, fidelidade).
- Cartões com o CTA da plataforma ("Seguir no Instagram", "Inscrever-se no canal"); erro de código
  anunciado em `aria-live` ("Código incorreto…"); menu da agenda com ".ics" e "Google Agenda".
- Modal "Respostas": `<script>` aparece como texto literal, sem elemento `script` no DOM; "Sem
  resposta" quando falta.
- Achado corrigido: com o menu da agenda aberto, `aria-hidden-focus` (11 nós) porque o
  DropdownMenu do Radix era modal; agora `modal={false}` nesse menu.

## Observações

- Código secreto vazio enviado direto à API conta como tentativa errada; pela UI não acontece (o
  formulário recusa vazio localmente).
- Respostas de uma tarefa apagada: o `EntryAnswerService` descarta linhas sem tarefa; o comentário
  do frontend sugere o contrário. Sem impacto visível hoje.
