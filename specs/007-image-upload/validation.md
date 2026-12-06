# Validação: feature 007

## T005: gate de design (2026-12-06)

**Aprovado.** Os itens D1–D5 estão em `docs/design/`: `components.md` §23–26, `tokens.md` §8.4 e
`theme.css`.

- **Mockups conferidos**:
  - `builder.html`, quadros D (1366 px), E (375 px) e F (estados do `ImageUpload`);
  - `public-campaign.html`, quadros E–H (Cobrir/Forte e Mosaico/Nenhuma, tons claro e escuro).
- **Sem campo de URL**: nenhum campo de imagem aceita link. O passo Aparência tem logo, capa e
  fundo, e o modo e a camada só aparecem depois que há um fundo.
- **Tokens novos**: `--overlay-none`, `--overlay-light`, `--overlay-medium` e `--overlay-strong`
  (claro 0/0,35/0,55/0,75; escuro 0/0,45/0,65/0,80), e as classes `campaign-bg-fixed` e
  `bg-transparency-grid`. O `react-developer` precisa copiar o `theme.css` de novo.
- **Contraste**: AA de pior caso independente da imagem. Todo texto fica em superfície sólida, e
  com fundo o header, o rodapé e as seções Tarefas, Prêmios e Ranking ganham painéis `bg-surface`.
  O par mais fraco é a borda de controle no tom claro, 3,71:1, que passa porque o mínimo para
  elementos de interface é 3:1.
- **Decisão aceita**: "Fixa ao rolar" aparece como "Cobrir" no preview e no widget, com uma nota no
  preview.
- **Pendência fora do escopo**: os mockups `home`, `auth`, `admin-list` e `widget` ainda usam a cópia
  antiga do tema. Não bloqueia a 007.

## T037 e T048: stack com S3 local e roteiro da API (2026-12-06)

- **Ambiente**: o Docker Hub e o quay.io recusaram as imagens do MinIO. O S3 de teste passou a ser o
  `adobe/s3mock`, num override no scratchpad (`s3/docker-compose.minio.yml`), com
  `PublicBaseUrl=http://localhost:9090/emagine`.
- **Migration**: `AddCampaignBackgroundOptions` aplicada pelo `MigrateOnStartup`. As colunas
  `bg_image_mode` (padrão 1) e `bg_overlay` (padrão 2) existem.
- **Roteiro da API** (`s3/flow.cjs`):

| Caso | Resultado |
|---|---|
| Upload PNG | 200, chave `campaigns/2/{32hex}.png`, URL responde 200 no S3 |
| PDF / SVG | 400 "Formato de imagem não suportado (use JPG, PNG, GIF ou WEBP)" |
| 6 MB (curl) | 400 |
| Sem token | 401 |
| Salvar logo e fundo, modo 2 / camada 0 | 200, `logoImageUrl` preenchido, `bgImageMode` 2, `bgOverlay` 0 |
| Trocar o logo com o fundo ainda usando a chave antiga | a chave antiga continua no S3 (200) |
| Remover o fundo, chave antiga sem nenhum uso | a chave antiga é apagada (404 no S3) |
| Link novo `https://…` | 400 "Imagem inválida: envie um arquivo" |
| Chave de outro usuário | 400 "Imagem inválida: envie um arquivo" |

- **Interface** (`axe/ui7.cjs`), no passo Aparência a 1366 px:
  - há 3 campos de envio (logo, capa e fundo) e nenhum campo de URL;
  - os 3 envios terminam com miniatura e preview;
  - o modo e a camada aparecem só quando há fundo;
  - a revisão mostra miniaturas;
  - "Atualizar campanha", após confirmação, envia só as chaves, e o banco grava as 3 chaves.

## T049 a T051: layout, acessibilidade e grep

- **Página pública `/c/demo`** (`axe/pub7.cjs`), nas combinações Cobrir/Forte (claro),
  Mosaico/Nenhuma (claro), Fixa/Média (escuro, `#0e1a2b`) e Cobrir/Nenhuma (escuro):
  - modo aplicado (cover/no-repeat/scroll; auto/repeat; cover/fixed);
  - `og:image` com a URL da capa;
  - **sem rolagem horizontal de 320 a 1920 px, nem com zoom de 200%**, em todas;
  - **axe 0 violações** a 375 e a 1280 px, em todas.
- **Construtor** (`axe/bld7.cjs`), nos passos Aparência, Prêmios e Revisar, a 375 e a 1280 px:
  - axe 0 violações;
  - nenhum `input[type=url]` de imagem;
  - sem rolagem horizontal.
- **Grep**:
  - Os `type="url"` que sobram são a URL da tarefa (`EntriesStep`) e os campos de termos e
    redirecionamento (`SettingsStep`), que não são imagem.
  - Nenhum hex novo em `.tsx`.
  - O `.env.example` só tem `VIRALT_S3_*` vazias, e nenhuma chave S3 está versionada.
- **Fora do escopo, observado**: os cartões de rádio (`Radio variant="card"`) mostram o ícone de
  check em todas as opções, inclusive nas não selecionadas. É o comportamento herdado do componente
  (igual ao tipo de campanha); a seleção é indicada pelo rádio e pelo fundo destacado.

## T054: números finais

| Verificação | Resultado |
|---|---|
| `dotnet test` (backend) | 403 aprovados, 1 ignorado (antes: 208) |
| `npm test` (frontend) | 21 arquivos, 290 testes (antes: 17 / 233) |
| `npm run build` | ok |
| Docker | API, app e S3 local reconstruídos; migration aplicada |
| Página pública e construtor | axe 0, sem rolagem horizontal |
| Documentação | `docs/IMAGENS.pt-BR.md` (novo), README e `CLAUDE.md` |
