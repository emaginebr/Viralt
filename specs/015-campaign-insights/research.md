# Research: 015-campaign-insights

Levantamento do código atual (2026-12-11) e decisões. Caminhos relativos à raiz do repositório.

## Estado atual (resumo)

- **Logo**: `CampaignService.cs:334` (REST) e `Viralt.GraphQL/Types/CampaignImageExtension.cs:22-31`
  (GraphQL admin e público) resolvem `logo legado ?? logo da marca`. `insert` já grava sem logo
  (:73-75), `update` preserva o legado (:92, :110) e `duplicate` copia o legado (:125-141,
  `validateImages:false`). Frontend: `campaignPreviewModel.ts:71`, `CampaignPreview/index.tsx:36`,
  `AppearanceStep.tsx:64-68,186` (`BrandLogoBlock`), `ReviewStep.tsx:94-95,149`, `WidgetPage:148`,
  `PublicCampaignPage:455`, `ConfirmParticipantEmailPage:251` (`resolveImageSrc(logoImageUrl, logoImage)`).
  E-mails não usam o logo da campanha (layout com logo Viralt fixo). Cleanup:
  `CampaignRepository.IsImageReferenced` conta `campaigns.logo_image` e `brands.logo_image`.
- **Lista de campanhas**: `CampaignSearchPage` carrega uma vez `campaigns(skip:0, take:50)` e filtra
  busca/status e pagina (9 por página) no navegador; filtros só em `useState`. A marca de cada item
  já vem (`brand { brandId name logoImageUrl }`, PR #24). MCP `campaigns_list` filtra no servidor
  (GraphQL `where` em `GraphQLQueries.CampaignsList`).
- **Analytics**: GraphQL admin `campaignAnalytics` (`AdminQuery.cs:90-113`) devolve só totais;
  usado por `analyticsService.ts` e pela ferramenta MCP `campaign_get_analytics`.
- **Dados**: `clients.created_at` e `client_entries.completed_at` em UTC (`DbClock.UtcNow`),
  `timestamp without time zone`. `clients.is_disqualified` = desqualificação; exclusão de
  participante é física. `client_entries.status` 1 aprovado / 2 pendente / 3 recusado;
  `entries_earned` = pontos. `CampaignEntryRepository.CountCompletionsByStatus` já agrupa
  conclusões por (entry, status). Fuso: `EntryCompletionService.ResolveTimeZone` (:602) e
  `LocalDate` (:610). Índice `ix_clients_campaign_referral (campaign_id, referral_token)` atende
  filtro por campanha.
- **Prévia**: `Components/CampaignPreview` (variantes `wide` 375 px, `medium` 375 px a 0,75,
  `button` → modal "Ver preview"); renderiza `CampaignPageView mode="preview"` inerte, sem
  requisições. O construtor monta o modelo com `buildPreviewModel(formState, savedCampaign, {brand,
  networks})` depois de mapear a campanha salva para o estado do formulário à mão
  (`CampaignBuilderPage/index.tsx:196-270`). Grid do construtor: `minmax(0,1fr)_301px` (médio) e
  `13rem_minmax(0,1fr)_399px` (largo); estreito usa botão.
- **Detalhe**: `CampaignDetailPage` carrega `campaignById` (com `campaignEntries`, sem prêmios) e
  `campaignAnalytics`; mostra 3 `StatCard`, 3 `ActionCard` e o código de incorporação.
- **Gráficos**: nenhuma biblioteca de gráficos no frontend.

## R1 — Onde calcular o desempenho

- **Decision**: novo endpoint REST do dono `GET api/Campaign/performance/{campaignId}` (dados em
  `CampaignPerformanceService` no Domain), devolvendo a série diária e o retorno por tarefa num só
  payload. Nova ferramenta MCP `campaign_get_performance` + entrada em `ToolRouteMap` (47 → 48
  ferramentas).
- **Rationale**: o cálculo depende do fuso da campanha (`TimeZoneInfo`), que não traduz para SQL no
  EF; no Domain reaproveita `ResolveTimeZone`/`LocalDate` e fica testável em unidade. Um payload
  único = uma ida ao servidor na página.
- **Alternatives**: estender `campaignAnalytics` no GraphQL (custo de consulta e lógica de fuso
  dentro do resolver; rejeitado); dois endpoints separados (duas idas; rejeitado).

## R2 — Série diária no fuso da campanha

- **Decision**: buscar só `created_at` dos participantes não desqualificados da campanha
  (projeção de uma coluna), converter cada um para a data local do fuso da campanha e agrupar em
  memória; preencher com zero todos os dias de `from` a `to`:
  - `from` = menor entre a data local do início da campanha e a do primeiro cadastro (sem início:
    a do primeiro cadastro);
  - `to` = menor entre a data local do fim da campanha e hoje no fuso (sem fim: hoje), nunca antes
    do último cadastro;
  - sem nenhum cadastro, ou `from` > `to` (campanha ainda não começou) → série vazia;
  - limite de segurança: no máximo 366 dias (os últimos 366 se o período for maior).
- **Rationale**: 10.000 datas = ~80 KB em memória, desprezível; resultado exato no fuso, inclusive
  horário de verão. SC-003 (2 s) folgado.
- **Alternatives**: `AT TIME ZONE` em SQL cru (fura o padrão de repositório e mapeamento de fuso
  IANA ↔ Windows; rejeitado); tabela de métricas diárias (complexidade e consistência; rejeitado).

## R3 — Retorno por tarefa

- **Decision**: uma consulta agrupada em `client_entries` com `status = 1`, `entry_id` da campanha
  e participante não desqualificado, por `entry_id`: `completions = count(*)`, `points =
  sum(entries_earned)`, `participants = count(distinct client_id)`. O resultado é unido às tarefas
  atuais da campanha (todas, inclusive sem conclusão → zeros), ordenado por `completions` desc,
  depois `points` desc, depois `sortOrder`. Tarefas excluídas (`entry_id` nulo) ficam fora.
- **Rationale**: a medida principal foi definida na spec (conclusões aprovadas); pontos e
  participantes distintos vêm da mesma consulta.
- **Alternatives**: reaproveitar `CountCompletionsByStatus` (não traz pontos nem distintos;
  estender seria a mesma consulta com mais colunas — o repositório ganha um método novo).

## R4 — Gráficos no frontend

- **Decision**: componentes próprios em SVG/HTML + Tailwind (`Components/charts/`:
  `DailyBarChart` com barras verticais e eixo de datas com rolagem horizontal quando há muitos
  dias; `RankedBarList` com barras horizontais por tarefa), sem biblioteca nova. Cada gráfico tem
  título, descrição e uma tabela equivalente (`sr-only` + botão "Ver como tabela"); cores só por
  tokens do tema; tooltip por foco e por hover.
- **Rationale**: só dois gráficos simples; evita ~100 KB de dependência, segue tokens e WCAG do
  design system (constitution VI) e não conflita com o "nenhuma cor fora do tema".
- **Alternatives**: Recharts/Chart.js (peso, estilização fora dos tokens; rejeitado).

## R5 — Prévia na página da campanha

- **Decision**: extrair do construtor o mapeamento "campanha salva → estado do formulário" para
  `Services/campaignFormMapping.ts` (função pura usada pelo construtor e pela página de detalhe) e
  montar a prévia com o mesmo `buildPreviewModel(...)` + `CampaignPreview`. A página de detalhe
  passa a carregar a campanha completa do dono (a mesma leitura que o construtor usa para editar,
  com tarefas, prêmios e marca completa) e as redes da marca. Layout com container query como no
  construtor: largo ≥ 1280 px → conteúdo + coluna de 399 px com a prévia `wide` (sticky); médio
  896–1279 → coluna de 301 px com `medium`; estreito < 896 → botão "Ver prévia" (variante
  `button`) no cabeçalho.
- **Rationale**: SC-006 exige prévia idêntica à do construtor: mesma função de modelo e mesmo
  componente garantem isso; a prévia já é inerte e sem requisições (FR-009).
- **Alternatives**: renderizar a página pública num `iframe` (conta visualização, duplica carga;
  rejeitado); novo modelo a partir de `CampaignInfo` (divergiria do construtor; rejeitado).

## R6 — Filtro por marca na lista

- **Decision**: seletor "Marca" (Todas + marcas da conta, de `useBrand().loadBrands`) ao lado da
  busca e do status; o filtro é aplicado **no servidor** passando `where: { brandId: { eq } }` à
  consulta `campaigns` (a busca e o status continuam como estão). Filtros (`brand`, `status`, `q`)
  passam a ficar na URL (`useSearchParams`), preservados ao voltar. MCP `campaigns_list` ganha o
  parâmetro opcional `brandId` (mesmo `where`; rota inalterada).
- **Rationale**: a lista só carrega as 50 campanhas mais recentes; filtrar a marca no navegador
  esconderia campanhas antigas da marca. Pelo servidor, o filtro de marca traz até 50 campanhas
  daquela marca.
- **Alternatives**: filtrar tudo no navegador (incompleto acima de 50; rejeitado); paginação
  completa no servidor para todos os filtros (fora do escopo; registrado como melhoria futura).

## R7 — Logo sempre da marca

- **Decision**: (a) leitura: `logoImageUrl` da campanha = logo da marca, em REST
  (`CampaignService`), GraphQL (`CampaignImageExtension`) e frontend (`campaignPreviewModel`,
  `AppearanceStep`, `ReviewStep`, páginas pública/widget/confirmação passam a usar só
  `logoImageUrl`/marca); (b) escrita: `insert`, `update` e `duplicate` gravam `logo_image = null`
  sempre (campo `logoImage` da entrada é ignorado); (c) dados: migration
  `DiscardCampaignLegacyLogo` com `UPDATE campaigns SET logo_image = NULL` (coluna mantida por
  compatibilidade, marcada como obsoleta); (d) arquivos: os arquivos S3 dos logos legados **não** são
  apagados automaticamente (ação irreversível; ficam fora do escopo).
- **Rationale**: decisão P1 = A (logo da marca na hora, legado descartado) e P2 = C (logo da marca
  opcional; sem logo a campanha mostra só o nome da marca).
- **Alternatives**: remover a coluna (quebra contratos e o MCP antigo; rejeitado); copiar o legado
  para a marca (opção B, recusada pelo usuário).

## R8 — Fora do escopo

Visualizações por dia, origem dos cadastros (indicação × direto), seletor de período, paginação de
servidor completa na lista, exclusão dos arquivos S3 de logos legados.
