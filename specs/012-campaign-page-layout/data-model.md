# Data Model: Layout compacto da página da campanha

Sem entidades persistidas novas, sem mudanças de API. Os dados vêm dos mesmos objetos que o
`CampaignPageView` já recebe (campanha, tarefas, prêmios, ranking, participante).

## Estado de UI (no navegador)

| Estado | Dono | Valores | Regras |
|---|---|---|---|
| `pageBand` | `CampaignPageView` (`useContainerWidth`) | `compact` (< 896), `split` (896–1023), `split-wide` (≥ 1024) | inicial `compact`; preview sempre `compact` |
| `openEntryId` | `TaskList` | id da tarefa ou `null` | uma aberta; `null` no carregamento; abre por erro de envio ou "Próxima tarefa" |
| `showAllTasks` | `TaskList` | bool | só visitante com > 4 tarefas |
| `showDoneGroup` | `TaskList` | bool | grupo existe se inscrito e concluídas não diárias ≥ 3, ou se tudo concluído |
| `showAllPrizes` | `CampaignPageView` | bool | botão só quando prêmios > limite (3 compact / 5 split) |
| `showAllLeaders` | `LeaderboardTable` | bool | botão só quando entradas > limite (3 / 5) |
| `descriptionExpanded` | `CampaignHero` | bool | botão só quando o texto está cortado (`useLineClamp`) |
| `videoOpen` | `CampaignHero` | bool | `iframe` montado só quando `true` |
| `stickyVisible` | `StickyBar` | bool | `compact`, modo `live`, cartão de inscrição/progresso acima da tela, campanha aberta e há tarefa pendente (ou visitante) |

## Estado da página (derivado)

| Estado | Condição | Coluna principal | Barra |
|---|---|---|---|
| Visitante | campanha aberta, sem token | Inscrição + 4 tarefas sem ação | "Participar agora" |
| Inscrito | aberta, token, tarefas pendentes | Progresso + tarefas (acordeão) | pontos + "Próxima tarefa" |
| Tudo concluído | aberta, nenhuma tarefa disponível hoje | Progresso "Você concluiu…" + lista recolhida | nenhuma |
| Encerrada / pausada | status encerrada ou pausada | `ClosedNotice` (+ pontos finais e tarefas recolhidas se inscrito) | nenhuma |
| Agendada | início no futuro | Inscrição desabilitada (regra atual) | nenhuma |

## Linha de tarefa (derivada por tarefa)

| Campo | Origem |
|---|---|
| ícone, título, pontos, selos | catálogo (`entryActionCatalog`) + tarefa |
| estado na linha | `entryMethodState` (concluída, feita hoje, bloqueada por obrigatória/pontos) |
| `inlineAction` | tipo de link disponível + inscrito + modo `live` |
| `expandable` | tipo com corpo (formulário, instruções, descrição) + inscrito |
