# Validação: feature 009

## T001: base antes da mudança

- `dotnet test`: 617 testes, 616 aprovados, 1 ignorado (S3Integration), 0 falhas.
- `npm test` (Vitest): 27 arquivos, 359 testes aprovados.
- `npm run build`: ok.

## T002: ACL privada no S3 local

- O S3 local do ambiente de teste é o `adobe/s3mock` (override `scratchpad/s3/docker-compose.minio.yml`),
  não o MinIO. O s3mock **não aplica ACL**: um objeto gravado com ACL privada continua legível pela
  URL direta. Não dá para provar a ACL localmente.
- Consequência: a privacidade local é validada pelo desenho (R3): a chave do arquivo nunca sai em
  nenhuma resposta pública, GraphQL ou HTML, e o arquivo só é servido pelo proxy autenticado e
  filtrado pelo dono. A ACL privada é conferida no teste unitário (`PutObjectRequest.CannedACL`).
- Pendência para produção: confirmar no DigitalOcean Spaces que um objeto `Private` sob
  `viralt/submissions/` responde `403` pela URL pública (bucket policy pode tornar tudo público).

## T010: gate de design (aprovado)

Entregas: `docs/design/components.md` §31–§33, `docs/design/entry-methods.md` §10, mockups
`entry-level3-cards.html`, `survey-editor.html` e `participant-submissions.html`.

- axe-core 2.1 A/AA (rerodado na sessão principal): 0 violações nos 3 mockups a 375 e 1280 px, sem
  rolagem horizontal; sem token novo.
- Indicação sem botão de cumprir; bloqueada esconde o link e explica. Painel de sucesso sem o ponto
  fixo ("Compartilhe a campanha…"). **Aprovado.**
- Envio: `input type="file"` nativo, conferência no `change`, estados Em análise (texto, não só cor)
  e Recusado com motivo em texto puro e reenvio. **Aprovado.**
- Pesquisa: `fieldset`/`legend`, "(obrigatória)" em texto, resumo de erros em `aria-live` com
  links para as perguntas. **Aprovado.**
- Fidelidade: recusa sem números. **Aprovado.**
- Moderação: abas Participantes/Envios (`?tab=envios`), selo "N em análise", Aprovar sem
  confirmação, Recusar com modal de motivo, foco no próximo pendente, imagem por Blob revogado.
  **Aprovado.**

## T045: Docker e quickstart

Ambiente: WSL2, `DB_PORT=5433`, `API_PORT=5001`, `VITE_API_URL=http://localhost:5001`,
`DB_MIGRATE_ON_STARTUP=true`, S3 local `adobe/s3mock`; migration `AddLevel3EntryMethods` aplicada na
subida (`/health` ok).

Fluxo de API (`scratchpad/s3/flow9.cjs`):

| Passo | Resultado |
|---|---|
| Indicação: segunda tarefa / diária / obrigatória | 400 com a mensagem do campo |
| Indicação, limite 2, três amigos | 2 linhas, 6 pontos; `complete-entry` → `REFERRAL_AUTOMATIC` |
| Indicação em campanha sem a tarefa | registrada, 0 pontos |
| Envio: `complete-entry` / sem arquivo / exe renomeado / 10 MB + 10 bytes | `FILE_REQUIRED` / `FILE_REQUIRED` / `INVALID_FILE_TYPE` / `FILE_TOO_LARGE` |
| Envio de imagem; reenvio | `status 2`, 0 pontos; `SUBMISSION_PENDING` |
| Compra com PDF e pedido | `status 2`, pedido `PED-123` na lista |
| Lista e arquivo (dono) | sem chave do arquivo; arquivo 200, `image/png`, `nosniff`, `private, no-store`, bytes iguais |
| `myEntries` / pedir `fileKey` | sem chave / erro de schema |
| Aprovar; aprovar de novo; recusar com motivo | +3 pontos; 409 `SUBMISSION_ALREADY_REVIEWED`; participante vê status 3 e o motivo |
| Reenvio após recusa | `status 2` |
| Outro dono: lista / arquivo / aprovar / newsletter | 404 / 404 / 404 / 404 |
| Pesquisa: sem perguntas / sem obrigatória / opção inexistente / completa | 400 / `INVALID_SURVEY` ("q1: responda esta pergunta") / `INVALID_SURVEY` / +3 |
| Respostas da pesquisa | `value: null`, `answers` com o texto das perguntas e `<script>` como texto |
| Newsletter: sem texto / `consent: false` / dois aceites | 400 / `CONSENT_REQUIRED` / ok |
| CSV | 200, `text/csv`, BOM `EF BB BF`, CRLF, `"'=HYPERLINK(""x"")"`, aspas escapadas |
| Fidelidade: mínimo 11 / quem esteve em outra campanha do dono (e-mail em caixa alta) / novo / só em campanha de outro dono | 400 / +3 / `LOYALTY_NOT_ELIGIBLE` sem números / `LOYALTY_NOT_ELIGIBLE` |
| Rate limit `entry-upload` | 429 a partir do 5º envio na janela (o 1º da janela veio do passo anterior) |
| HTML de `/c/<slug>` | sem chave de arquivo |

Regressão da feature 008 (`flow8.cjs`): tudo igual, exceto o tipo 3, que agora é aceito (esperado).

## T046: axe e interface (`scratchpad/axe/ui9.cjs`, `ref9.cjs`, `pick9.cjs`, `dbg9.cjs`)

| Tela | 375 px | 1280 px |
|---|---|---|
| Página pública com os 6 cartões, tom claro (inicial, pesquisa vazia, newsletter sem marcar) | 0 | 0 |
| Página pública, tom escuro (idem) | 0 | 0 |
| Cartão de indicação com link, Copiar e Compartilhar | 0 | 0 |
| Construtor, passo Como pontuar, com o editor de pesquisa aberto | 0 | 0 |
| Modal "Escolher ação" | 0 | 0 |
| Participantes, aba Envios, visualizador, modal Recusar | 0 | 0 |
| Modal "Respostas" com a pesquisa | 0 | 0 |

- Sem rolagem horizontal; nenhuma chave de arquivo no DOM.
- "Escolher ação": indisponíveis só Shopify e WooCommerce, mais "Indicar amigos" como "Já adicionada".
- Pesquisa vazia: "Faltam 2 respostas obrigatórias" com links para as perguntas.
- Envio recusado: "Recusado: Comprovante ilegível" e "Enviar de novo".
- Envios: selo "1 em análise", imagem por `blob:`, foco no motivo ao abrir Recusar, botão "Exportar
  newsletter (CSV)".
- Modal "Respostas": `<script>` como texto literal, sem elemento `script`.
- Pesquisa salva volta ao construtor com as 3 perguntas e as opções.

## Observações

- O cartão de indicação mostra o link só quando o navegador guardou o código público da inscrição
  (`viralt:participant:<slug>:ref`). Um participante que perdeu esse dado vê o botão alternativo
  "Indicar amigos".
- Consentimentos de uma tarefa de newsletter removida ficam no banco, mas não saem no CSV.
- A ACL privada não é aplicada pelo s3mock local; falta confirmar no Spaces (ver T002).

## T049: rodada final

- `dotnet test`: 863 testes, 862 aprovados, 1 ignorado (S3Integration), 0 falhas (antes: 616 aprovados).
- `npm test`: 33 arquivos, 421 testes aprovados (antes: 359), em duas execuções seguidas.
- `npm run build`: ok.
- Instabilidade: na primeira execução, rodando ao mesmo tempo que o `dotnet test`, 2 testes do
  frontend falharam por tempo; sozinho, o Vitest passa sempre. Mesmo sintoma do teste dos 7 passos
  que já tinha ganho 15 s na T009.
