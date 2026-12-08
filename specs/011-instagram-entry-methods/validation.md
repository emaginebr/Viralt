# Validação: feature 011

## T001: base antes da mudança

Mesmo código do `main` após o PR #12 (`1a807e8`). Desde a última rodada completa mudaram só
configuração e docs do S3 e as especificações desta feature.

- `dotnet test`: 1206 testes, 1205 aprovados, 1 ignorado (S3Integration), 0 falhas (rodado após a
  mudança do S3).
- `npm test`: 38 arquivos, 486 testes aprovados; `npm run build` ok (rodada final da feature 010; o
  frontend não mudou desde então).

## T008: gate de design (aprovado)

Entregas (`ux-designer`): `docs/design/entry-methods.md` §12, `docs/design/components.md` §37–§39,
mockups `instagram-entry-builder.html` e `instagram-entry-cards.html`.

- axe-core 2.1 A/AA (`scratchpad/axe/gate11.cjs`): 0 violações nos 2 mockups a 375 e 1280 px; sem
  rolagem horizontal.
- Sem cor de marca do Instagram: tile `primary` + selo `faInstagram`; o tipo 2 sai do
  `PLATFORM_TOKEN` do catálogo. **Aprovado.**
- "Diária" oculta em 2/53/54/55 com a linha fixa "Uma vez por participante"; modo em
  `fieldset`/`legend` com rádios nativos e estado "Escolhido" além da cor. **Aprovado.**
- Comprovante: link **ou** print em Comentar, Marcar amigos e Publicar; só print em Seguir, Curtir e
  Compartilhar (ações sem link próprio). O backend aceita os dois em todas. **Aprovado.**
- @ do participante vazio / pré-preenchido / travado (`readOnly`) após aprovação; erros em
  `role="alert"` com foco no campo. Moderação em cartão, sem modal. **Aprovado.**
- Observação: o link inline "Participantes › Envios" na nota fica abaixo de 44 px, coberto pela
  exceção de texto inline do WCAG 2.5.8.

## T029: Docker, S3 real e fluxo de API (`scratchpad/s3/flow11.cjs`)

Ambiente: WSL2, `docker compose up -d --build` com o `.env` do projeto (S3 real nyc3, pasta `viralt/`).
O `.env` local traz `DB_MIGRATE_ON_STARTUP=false` (padrão do `.env.example`); a migration foi aplicada
subindo a API com `DB_MIGRATE_ON_STARTUP=true` na linha de comando.

**Migração** (`scratchpad/s3/pre11.cjs`, criado no código do `main` antes de subir a feature): tarefa
tipo 2 **diária** concluída (+4). Depois da migration `20261207173035_InstagramEntryMethods`:
`daily = false`, 1 linha preservada com 4 pontos, nova conclusão → `already_completed`; índice
`ux_clients_campaign_instagram_handle` criado.

| Passo | Resultado |
|---|---|
| `daily: true` em 2 / 53 / 54 / 55 | 400 "daily: esta ação só pode ser feita uma vez" (os 4) |
| Perfil `@Marca`, `marca`, `https://instagram.com/marca/?hl=pt` | os 3 → `https://www.instagram.com/marca/` |
| Perfil de outro site / publicação no campo de perfil | 400 "informe um perfil do Instagram" |
| `minMentions` 0 / 6 | 400 / 400 |
| 57 sem hashtag nem perfil / 57 em Confiança / 52 em Comprovante | 400 / 400 / 400 |
| Reel com `?igsh=` | `https://www.instagram.com/reel/C9z8Y7x6W5v/` |
| GraphQL público `campaign` | `minMentions`, `requireVerification`, `entryLabel`, `targetUrl` normalizado; `entryValue` inexistente |
| Confiança: seguir / de novo | ok / `already_completed` |
| Confiança: visitar diária / de novo hoje | ok / `already_completed_today` |
| `complete-entry` em Comprovante (55) e no 57 | `PROOF_REQUIRED` / `PROOF_REQUIRED` |
| `submit-entry` numa tarefa em Confiança já concluída | `already_completed` |
| Comprovante sem link e sem arquivo / link de outro site / @ `ana souza` | `PROOF_REQUIRED` / `INVALID_PROOF_URL` / `INVALID_INSTAGRAM_HANDLE` |
| `@Ana.Souza` + link | pendente (status 2), 0 pontos |
| De novo / outra pessoa com `ANA.SOUZA` | `SUBMISSION_PENDING` / `INSTAGRAM_HANDLE_TAKEN` |
| `myParticipant.instagramHandle` / `leaderboard` com `instagramHandle` | `ana.souza` / campo inexistente |
| Moderação | @, `proofUrl`, `hasFile: false`, `requirement { targetUrl, minMentions: 2 }`; arquivo → 404 |
| Recusar comentário / reenviar | 200 / ok (nova linha pendente) |
| Aprovar marcar amigos / trocar o @ depois | status 1 (+3) / `INSTAGRAM_HANDLE_LOCKED` |
| `stats` seguir / marcar / comentar | 1·0·0 / 1·1·0 / 0·1·1 |
| Print PNG no S3 real | 200 ok; **URL pública do objeto → 403** (ACL privada confirmada no Spaces; fecha a pendência da feature 009) |

## T030: axe e interface (`scratchpad/axe/ui11.cjs`, `ui11b.cjs`)

| Tela | 375 px | 1280 px |
|---|---|---|
| Página pública com as 7 ações: participante novo, com recusa e com aprovado + pendente, tom claro | 0 | 0 |
| Página pública, tom escuro (mesmos três estados) | 0 | 0 |
| Cartão de comprovante com erro de @ inválido | — | 0 |
| Construtor, passo "Como pontuar" (lista com alvo e contagens; formulário aberto) | 0 | 0 |
| Participantes › Envios com item de Instagram | 0 | 0 |

- Sem rolagem horizontal em nenhuma tela.
- Cartões: "Seguir @viralt", "Abrir no Instagram" + "Já fiz" (Confiança), "Enviar comprovante"
  (Comprovante); "Em análise" no pendente; motivo da recusa visível com novo envio liberado.
- Erro de @ inválido: `role="alert"` "Este @ não é válido. Use só letras, números, ponto e _, até 30
  caracteres." e foco no campo do @.
- Moderação: @ com "Ver perfil", "Abrir comprovante" com a URL, "Sem print.", bloco "O que foi pedido"
  (publicação e palavra), Recusar/Aprovar.
- **Bug encontrado e devolvido ao `react-developer`**: a lista de tarefas mostrava "1 concluído" com 0
  aprovados (em pt o i18next usa `_one` para 0 e a chave tinha o "1" fixo; o design pede esconder
  zeros). A API devolvia o valor certo (`approved: 0, pending: 1, rejected: 1`).
- Correção conferida depois de reconstruir o app: a tarefa com `{0, 1, 1}` mostra "1 pendente · 1
  recusado"; o §12.7 do design foi alinhado (zeros nunca aparecem).
- Formulário aberto por "Editar": Seguir perfil com "Uma vez por participante" e sem "Diária";
  Visitar perfil e Publicar post com "Diária"; axe 0 nos três.

## T033: rodada final (em sequência)

- `dotnet test`: 1549 testes, 1548 aprovados, 1 ignorado (S3Integration), 0 falhas (antes: 1205).
- `npm test`: 42 arquivos, 564 testes aprovados (antes: 486).
- `npm run build`: ok.

## Observações

- O `.env` local tem `DB_MIGRATE_ON_STARTUP=false` (padrão do `.env.example`): subir uma feature com
  migration localmente exige `DB_MIGRATE_ON_STARTUP=true` na linha de comando ou no `.env`.
- Chaves `_one` com o número fixo ("1 …") de features anteriores (`summaryPointsPerInvite_one`,
  `summaryInviteLimit_one`, textos do convite por e-mail, `minutes_one`) mostram "1" quando o valor é
  0 em pt (o i18next usa `_one` para 0 e 1 em português). Não foram alteradas nesta feature.
- A página de edição da campanha abriu com Início/Término vazios na campanha criada pela API
  (comportamento anterior a esta feature; não investigado).

## Revisão: só confiança

O usuário pediu a remoção do seletor "Como conferir". Todas as ações de Instagram passam a ser concluídas na confiança, sem texto sobre verificação; saem o comprovante, o envio por `submit-entry`, o @ do participante (`clients.instagram_handle`) e os códigos `PROOF_REQUIRED`, `INVALID_PROOF_URL`, `INVALID_INSTAGRAM_HANDLE`, `INSTAGRAM_HANDLE_TAKEN` e `INSTAGRAM_HANDLE_LOCKED`. Resultados da revalidação abaixo.

- API: as 7 ações salvas com `requireVerification: true` voltam `false`; `submit-entry` numa tarefa 57 → `entry_type_unavailable`.
- Página pública (375 e 1280 px): as 7 tarefas mostram "Já fiz", nenhum campo de arquivo e nenhum texto sobre conferir, comprovante, confiança, moderação ou análise; axe 0 violações. Os 7 "Já fiz" clicados pela interface (inclusive Publicar post) creditaram 21 pontos na hora, todos com status aprovado.
- Construtor (375 e 1280 px): sem "Como conferir" nem textos de verificação; hashtags da 57 visíveis; axe 0 violações.
- Migração regenerada: `20261207202529_InstagramEntryMethods` (só `min_mentions`, `daily=false` no tipo 2 e `require_verification=false` nos tipos de Instagram; sem `instagram_handle`).
- Testes: backend 1472 aprovados, 1 ignorado (S3Integration), 0 falhas; frontend 573 aprovados; `npm run build` ok.
