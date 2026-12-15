# Desempenho da campanha

> Os gráficos de desempenho da página da campanha no painel (cadastros por dia e tarefas com mais retorno) e a visão geral da conta no dashboard: métricas, regras de contagem, fuso, período, endpoints, ferramentas MCP e as páginas.

**Created:** 2026-12-11
**Last Updated:** 2026-12-14

---

## Sumário

1. [Visão geral](#visão-geral)
2. [Métricas](#métricas)
3. [Regras de contagem](#regras-de-contagem)
4. [Fuso e período](#fuso-e-período)
5. [Endpoint](#endpoint)
6. [Ferramenta MCP](#ferramenta-mcp)
7. [Página da campanha](#página-da-campanha)
8. [Filtro por marca na lista](#filtro-por-marca-na-lista)
9. [Visão geral da conta (dashboard)](#visão-geral-da-conta-dashboard)
10. [Fora do escopo](#fora-do-escopo)
11. [Referência para desenvolvimento](#referência-para-desenvolvimento)

---

## Visão geral

Desde a feature 015, a página da campanha no painel (`/campaigns/:id`) mostra, além dos números totais (participantes, pontos, visualizações), dois gráficos:

- **Cadastros por dia**: quantos participantes novos a campanha teve em cada dia;
- **Tarefas com mais retorno**: os métodos de pontuar ordenados do que mais rendeu para o que menos rendeu.

Os dois vêm de uma única leitura do dono, `GET api/Campaign/performance/{campaignId}`, calculada na hora a partir dos dados existentes (não há tabela de métricas). A mesma leitura está no MCP como `campaign_get_performance`.

```mermaid
flowchart LR
    page["Página da campanha<br/>/campaigns/:id"] -->|JWT| api
    mcp["MCP<br/>campaign_get_performance"] -->|token pessoal vrt_pat_| api
    api["GET api/Campaign/performance/{campaignId}"] --> svc["CampaignPerformanceService"]
    svc --> clients[("clients<br/>created_at")]
    svc --> ce[("client_entries<br/>status = 1")]
    svc --> entries[("campaign_entries")]
```

---

## Métricas

| Métrica | O que é | Fonte |
|---|---|---|
| `totalParticipants` | Participantes válidos da campanha (não desqualificados) | `clients` |
| `daily[].registrations` | Participantes novos no dia (data local do cadastro no fuso da campanha) | `clients.created_at` |
| `entries[].completions` | **Retorno** da tarefa: quantidade de conclusões aprovadas. Tarefa diária conta cada dia cumprido | `client_entries` com `status = 1` |
| `entries[].points` | Pontos gerados pela tarefa (soma de `entries_earned` das conclusões aprovadas) | `client_entries.entries_earned` |
| `entries[].participants` | Participantes distintos que cumpriram a tarefa ao menos uma vez | `client_entries.client_id` |

"Cadastros" são participantes novos, não pontos nem visualizações. A medida principal do ranking de tarefas é `completions`; `points` e `participants` são informação complementar para comparar volume e valor.

---

## Regras de contagem

- **Desqualificados não contam**: participantes com `clients.is_disqualified` ficam fora da série diária, do total e das conclusões. Participantes excluídos somem dos dados (a exclusão é física).
- **Só conclusões aprovadas**: envios pendentes (`status = 2`) ou recusados (`status = 3`) de upload e compra manual não contam como retorno. Os pontos de uma tarefa moderada só entram aqui depois da aprovação, como no resto do sistema.
- **Todas as tarefas atuais**: o ranking traz todas as tarefas da campanha, inclusive as com zero conclusões (para o organizador ver o que não está funcionando). Tarefa excluída não aparece, mesmo que já tenha sido cumprida.
- **Ordem do ranking**: `completions` (maior primeiro) → `points` (maior primeiro) → ordem da tarefa na campanha (`sortOrder`) → `entryId`.
- **Dias sem cadastro** aparecem com `0`: a série não pula dias.

---

## Fuso e período

### Fuso

Os dias são contados no **fuso da campanha** (`campaigns.timezone`, id IANA), o mesmo usado pela regra de tarefa diária. Fuso vazio ou desconhecido cai em `America/Sao_Paulo` (e em UTC se nem esse existir no servidor). O fuso efetivamente usado volta em `timezone`. As datas gravadas (`clients.created_at`) estão em UTC e são convertidas uma a uma, inclusive em horário de verão.

### Período

| Limite | Regra |
|---|---|
| `from` | O menor entre a data local do início da campanha e a do primeiro cadastro. Sem início: a do primeiro cadastro |
| `to` | O menor entre a data local do fim da campanha e **hoje** no fuso. Sem fim: hoje. Nunca antes do último cadastro |
| Máximo | **366 dias**. Se o período for maior, ficam os últimos 366 (termina em `to`) |
| Vazio | Sem nenhum cadastro, ou com `from` depois de `to` (campanha que ainda não começou): `from`/`to` `null` e `daily: []` |

Consequências:

- campanha encerrada: o gráfico vai do início ao fim da campanha, não até hoje;
- campanha em andamento: vai até hoje;
- não há seletor de período nesta entrega.

---

## Endpoint

### `GET api/Campaign/performance/{campaignId}`

`[Authorize]` (JWT do painel ou token pessoal `vrt_pat_…`). Só o dono da campanha. Sem rate limit próprio.

**200**

```json
{
  "campaignId": 12,
  "timezone": "America/Sao_Paulo",
  "from": "2027-01-11",
  "to": "2027-01-14",
  "totalParticipants": 7,
  "daily": [
    { "date": "2027-01-11", "registrations": 3 },
    { "date": "2027-01-12", "registrations": 0 },
    { "date": "2027-01-13", "registrations": 1 },
    { "date": "2027-01-14", "registrations": 3 }
  ],
  "entries": [
    { "entryId": 40, "title": "Siga no Instagram", "entryType": 2, "completions": 6, "points": 18, "participants": 6 },
    { "entryId": 41, "title": "Visite o site", "entryType": 1, "completions": 4, "points": 8, "participants": 4 },
    { "entryId": 42, "title": "Código secreto", "entryType": 8, "completions": 0, "points": 0, "participants": 0 }
  ],
  "sucesso": true,
  "mensagem": null,
  "erros": null
}
```

- Datas no formato `yyyy-MM-dd` (dia local no fuso da campanha).
- Campanha sem participantes: `from`/`to` `null`, `daily: []`, `totalParticipants: 0` e `entries` com todas as tarefas zeradas.

**Erros**

| HTTP | Quando |
|---|---|
| `401` | Sem autenticação |
| `404` | Campanha inexistente ou de outro organizador: `{ "sucesso": false, "mensagem": "Campanha não encontrada." }` |

Os totais antigos (visualizações, conversão, indicações) continuam no GraphQL admin `campaignAnalytics`.

---

## Ferramenta MCP

`campaign_get_performance` (leitura, idempotente) é a 48ª ferramenta do servidor MCP (veja [`MCP.pt-BR.md`](MCP.pt-BR.md#conta-e-números)).

| Item | Valor |
|---|---|
| Entrada | `{ "campaignId": long }` (obrigatório, de `campaigns_list`) |
| Chamada | `GET api/Campaign/performance/{campaignId}` com o token do chamador |
| Saída | O JSON do endpoint sem `sucesso`/`mensagem`/`erros`, mais um resumo em texto (participantes, período e a tarefa com mais conclusões) |
| Erros | Campanha de outra conta ou inexistente → `NOT_FOUND` |

Entrada em `Tools/ToolRouteMap.cs`: `["campaign_get_performance"] = "GET api/Campaign/performance/{campaignId}"`.

---

## Página da campanha

Rota `/campaigns/:id` (`Pages/CampaignDetailPage`). Especificação visual em [`design/campaign-detail.md`](design/campaign-detail.md).

### Layout

A página usa container query, como o construtor:

| Largura do container | Layout |
|---|---|
| largo ≥ 1280 px | Conteúdo à esquerda; prévia à direita (coluna de 399 px, moldura de 375 px, fixa ao rolar) |
| médio 896–1279 px | Conteúdo à esquerda; prévia reduzida a 0,75 (coluna de 301 px) |
| estreito < 896 px | Uma coluna; botão "Ver prévia" no cabeçalho abre a prévia em modal |

Ordem do conteúdo: cabeçalho → números totais → **Cadastros por dia** → **Tarefas com mais retorno** → atalhos (participantes, ganhadores, editar) → código de incorporação.

**Encerrar campanha (feature 020).** Quem tem escrita vê o botão secundário "Encerrar campanha" enquanto o status não é Encerrada (3) nem Arquivada (5). A confirmação é na própria página ("Encerrar" / "Voltar"), sem modal; ao confirmar, o painel chama `POST api/Campaign/end/{id}`, o badge muda para "Encerrada" e a página pública passa a mostrar os ganhadores. Detalhes em [`E2E.pt-BR.md`](E2E.pt-BR.md#encerrar-campanha). Encerrar não altera a data de término (`endTime`), que é o que define o período do gráfico de cadastros (veja [Período](#período)).

### Prévia

É a mesma prévia do construtor: mesmo modelo (`buildPreviewModel`) e mesmo componente (`CampaignPreview` → `CampaignPageView`), montados a partir da campanha salva (tarefas, prêmios, marca e perfis). O mapeamento "campanha salva → formulário" foi extraído do construtor para `Services/campaignFormMapping.ts` e é usado pelos dois. A prévia é **somente visualização**: não faz requisições, não registra visualização, cadastro nem conclusão de tarefa.

### Gráficos

Componentes próprios em `Components/charts/` (SVG/HTML + Tailwind, sem biblioteca de gráficos, só cores do tema):

- **`DailyBarChart`** (Cadastros por dia): uma barra vertical por dia, datas curtas no idioma, rolagem horizontal quando há muitos dias (abre mostrando os mais recentes), subtítulo com total, período e fuso, destaque do melhor dia. Tooltip por foco e por hover; barras navegáveis pelo teclado.
- **`RankedBarList`** (Tarefas com mais retorno): uma linha por tarefa com ícone do tipo, título (truncado, completo no tooltip), barra proporcional às conclusões, "{n} conclusões" e "{pontos} pontos · {participantes} participantes". Tarefas com zero ficam no fim, com "Nenhuma conclusão".

Ambos têm:

- **tabela equivalente** para leitor de tela e pelo botão "Ver como tabela";
- **estados**: carregando (skeleton), vazio ("Ainda não há cadastros", com a data de início se a campanha ainda não começou; "Esta campanha ainda não tem tarefas") e erro com "Tentar de novo", sem afetar o resto da página.

---

## Filtro por marca na lista

Entregue na mesma feature:

- A lista de campanhas (`/campaigns`) ganhou o seletor **Marca** ("Todas as marcas" + marcas da conta), ao lado da busca e do status. Os três filtros se combinam.
- O filtro de marca é aplicado **no servidor** (GraphQL admin `campaigns` com `where: { brandId: { eq } }`); busca e status continuam no navegador.
- Os filtros ficam na URL (`?q=&status=&brand=`), então voltar de uma campanha preserva a seleção. "Limpar filtros" zera os três.
- No MCP, `campaigns_list` aceita `brandId` (opcional, de `brand_list`), combinado com `search` e `status`.

---

## Visão geral da conta (dashboard)

Desde a feature 018, o dashboard do painel (`/admin`, também em `/admin/dashboard`; `Pages/DashboardPage`) é a visão geral da conta. Especificação visual em [`design/dashboard.md`](design/dashboard.md).

### Blocos da página

Na ordem:

1. **Boas-vindas**: "Bem-vindo(a), {primeiro nome}". Sem campanhas, o subtítulo convida a criar a primeira (CTA); com campanhas, resume "X campanhas ativas e Y novos participantes nos últimos N dias".
2. **Alerta de cobrança**: aparece com assinatura pendente ou em atraso, ou com pedido pendente (`pendingOrderId`), e leva ao pagamento em `/account/plan/checkout?order={id}` (veja [`PLANOS.pt-BR.md`](PLANOS.pt-BR.md#para-o-organizador)).
3. **Plano e limites**: nome do plano, situação e próxima renovação, com "Gerenciar plano" e "Fazer upgrade" (fora do Enterprise). Campanhas e marcas aparecem como "X de Y" com barra (a partir de 80% em alerta, 100% em erro com CTA de upgrade; sem limite = "Ilimitado"), mais os membros do time. Time, MCP e ações sociais do Instagram aparecem como incluídos ou indisponíveis, com o plano necessário e link para `/#planos`.
4. **Estatísticas gerais**: seletor de período 7/30/90 dias; cartões de totais (campanhas ativas, participantes, novos no período, pontos, indicações, visualizações); gráfico diário de cadastros (`Components/charts/`, com tabela de dados equivalente); tabela por tipo de tarefa; as 5 campanhas com mais cadastros no período, com link para `/campaigns/{id}`.
5. **Atalhos** que já existiam.

Cada bloco tem skeleton próprio e erro isolado com "Tentar de novo".

```mermaid
flowchart LR
    dash["Dashboard<br/>/admin"] -->|JWT| ov
    dash -->|JWT| sub["GET api/Billing/subscription<br/>+ GET api/Billing/plans"]
    mcp["MCP<br/>dashboard_get_overview"] -->|token pessoal vrt_pat_| ov
    ov["GET api/Dashboard/overview"] --> svc["DashboardOverviewService"]
    svc --> acc["IAccessService<br/>ReadableOwnerIds"]
    svc --> camp[("campaigns")]
    svc --> clients[("clients")]
    svc --> refs[("referrals")]
    svc --> ce[("client_entries<br/>status = 1")]
```

### Plano e limites

Não há endpoint novo para esse bloco: ele reusa `GET api/Billing/subscription` (`planKey`, `status`, `planRenewsAt`, `overdue`, `pendingOrderId`, `usage`, `limits`), a mesma fonte da página do plano. O "plano necessário" de um recurso indisponível é o primeiro plano do catálogo (`GET api/Billing/plans`) que o libera.

### `GET api/Dashboard/overview`

`[Authorize]` (JWT do painel ou token pessoal `vrt_pat_…`), só leitura, exige e-mail confirmado. Por token pessoal, vale a regra do MCP no plano (`403` `PLAN_LIMIT_REACHED`, `limit: "mcp"`).

| Parâmetro | Obrigatório | Valores | Padrão |
|---|---|---|---|
| `days` | não | `7`, `30` ou `90` | `30` |
| `tz` | não | fuso IANA (ex.: `America/Sao_Paulo`) | ausente ou inválido usa o padrão de `CampaignTimeZone` (`America/Sao_Paulo`) |

**200**

```json
{
  "days": 30,
  "timezone": "America/Sao_Paulo",
  "from": "2026-11-14",
  "to": "2026-12-13",
  "totals": { "campaigns": 4, "activeCampaigns": 2, "participants": 1520, "points": 8400, "referrals": 310, "views": 12030 },
  "periodParticipants": 300,
  "daily": [ { "date": "2026-11-14", "registrations": 12 } ],
  "entryTypes": [ { "entryType": 52, "completions": 300, "points": 900, "participants": 280, "campaigns": 2 } ],
  "topCampaigns": [ { "campaignId": 10, "title": "Sorteio de Natal", "slug": "natal", "status": 2, "periodParticipants": 300, "totalParticipants": 900 } ],
  "sucesso": true
}
```

| Campo | Regra |
|---|---|
| Escopo | Campanhas de todos os donos que a conta lê (`IAccessService.ReadableOwnerIds`): as próprias e as dos times. Nenhum dado pessoal de participante |
| `from` / `to` | Período no fuso: de hoje − (`days` − 1) até hoje |
| `totals` | **Todo o histórico** das campanhas legíveis: `campaigns`, `activeCampaigns` (publicadas), `participants` e `points` (sem desqualificados), `referrals`, `views` (soma de `view_count`) |
| `periodParticipants` / `daily` | Cadastros no período, um item por dia com zeros incluídos (mesmo formato da feature 015) |
| `entryTypes` | Só os tipos com conclusões aprovadas no período; ordem: conclusões → pontos → tipo |
| `topCampaigns` | Até 5; ordem: cadastros no período → total de participantes → id |

As regras de contagem são as da página da campanha ([Regras de contagem](#regras-de-contagem)): desqualificados e envios pendentes/recusados ficam de fora. Conta sem campanhas recebe totais zerados, `daily` com zeros e listas vazias. O cálculo usa poucas consultas agrupadas no banco, independentes do número de campanhas.

| HTTP | `code` | Quando |
|---|---|---|
| `400` | `INVALID_PERIOD` | `days` fora de 7/30/90 |
| `401` | | Sem autenticação |
| `403` | `EMAIL_NOT_CONFIRMED` | E-mail da conta não confirmado |
| `403` | `PLAN_LIMIT_REACHED` | Chamada por token pessoal num plano sem MCP |

### Ferramenta MCP

`dashboard_get_overview` (leitura, idempotente) chama `GET api/Dashboard/overview` com `days` (opcional) e `timezone` (IANA, opcional, enviado como `tz`). Saída: o JSON sem `sucesso`/`mensagem`/`erros` mais um resumo em texto. `dashboard_get_analytics` (GraphQL) continua disponível. Veja [`MCP.pt-BR.md`](MCP.pt-BR.md#conta-e-números).

---

## Fora do escopo

Visualizações por dia, origem dos cadastros (indicação × direto), seletor de período na página da campanha (o dashboard tem 7/30/90 dias) e paginação completa no servidor da lista de campanhas.

---

## Referência para desenvolvimento

| Assunto | Arquivo |
|---|---|
| Endpoint | `backend/Viralt.API/Controllers/CampaignController.cs` (`Performance`) |
| Cálculo | `backend/Viralt.Domain/Services/CampaignPerformanceService.cs` |
| Fuso e data local | `backend/Viralt.Domain/Utils/CampaignTimeZone.cs` |
| DTOs | `backend/Viralt.DTO/Campaign/CampaignPerformanceInfo.cs` |
| Consultas | `IClientRepository.ListCreatedAtByCampaign`, `ICampaignEntryRepository.SummarizeApprovedCompletions` |
| Ferramenta MCP | `backend/Viralt.Mcp/Tools/AnalyticsTools.cs` |
| Página e gráficos | `frontend/src/Pages/CampaignDetailPage/`, `frontend/src/Components/charts/` |
| Especificação da feature | `specs/015-campaign-insights/` |
| Visão geral: endpoint | `backend/Viralt.API/Controllers/DashboardController.cs` |
| Visão geral: cálculo | `backend/Viralt.Domain/Services/DashboardOverviewService.cs` |
| Visão geral: DTOs | `backend/Viralt.DTO/Dashboard/` |
| Visão geral: consultas | `ICampaignRepository.ListSummariesByOwners`, `IClientRepository.SummarizeByCampaigns` / `ListCreatedAtByCampaigns`, `IReferralRepository.CountByCampaigns`, `ICampaignEntryRepository.SummarizeApprovedCompletionsByType` |
| Visão geral: página | `frontend/src/Pages/DashboardPage/` (design em `docs/design/dashboard.md`) |
| Visão geral: especificação | `specs/018-payment-wizard-dashboard/` |
