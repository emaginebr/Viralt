# Research: Métodos de pontuar, novo fluxo de criação e preview

Base: mapeamento do código atual (2026-12-01). As referências `arquivo:linha` são do estado em `main`
após a feature 004.

## Estado atual (o que já existe)

| Peça | Situação |
|---|---|
| `campaign_entries` (`CampaignEntry`) | Já tem `title`, `entries` (pontos), `daily`, `mandatory`, `sort_order`, `target_url`, `entry_type`, `icon`, `instructions`. **Não** tem "desbloquear após N pontos". `entry_type` não tem enum (o seed usa 1 = site, 2 = Instagram, 3 = indicação) |
| CRUD do organizador | `api/CampaignEntry` insert/update/reorder/delete, `[Authorize]` e filtrado pelo dono (`CampaignEntryService`). Não valida nada. A leitura é via GraphQL admin `campaignById { campaignEntries }` |
| `client_entries` (`ClientEntry`) | **Bug bloqueante:** a PK é `entry_id`, com relação 1:1 com `CampaignEntry`. Só 1 linha por tarefa em toda a campanha: um 2º participante ou uma repetição diária dão violação de PK |
| Cumprimento | `PublicController.CompleteEntry` (lógica no controller). Faz "uma vez" e "diária" (janela móvel de 24 h). **Não** confere se a tarefa é da campanha do participante, se a campanha está ativa, obrigatória nem desbloqueio. Soma `Client.TotalEntries` fora de transação |
| GraphQL público | `campaign(slug)` expõe `campaignEntries` com todos os campos (`BindFieldsImplicitly`, incluindo `externalEntryId` e `clientEntry`). Exige `IsPublished` |
| Construtor | 5 passos (`basic, appearance, prizes, settings, review`), cerca de 30 `useState`, tudo salvo em `handlePublish`. Os prêmios são uma lista inline salva em loop. **Nenhuma UI de métodos de pontuar** |
| Página pública | Busca os próprios dados (não é dirigida por props). `EntryMethodCard` **não abre a URL**, ignora diária e obrigatória. Grid `lg:grid-cols-3` |
| Olho na lista | Vai para `/campaigns/:id` (detalhe admin). A rota pública é `/c/:slug` e a lista já traz `slug` |
| i18n | `frontend/public/locales/{pt,en,es}/translation.json` |

## Decisões

### R1. Pontos = `entries`; rótulo = `title`
- **Decision**: o campo "Pontos" usa a coluna existente `entries`, e o "Rótulo" usa `title`. `entry_label` e `entry_value` ficam como estão (sem uso novo).
- **Rationale**: clarificação 1 (pontos = entradas). Reaproveita colunas e GraphQL existentes sem renomear.
- **Alternatives**: coluna nova `points`, rejeitada por duplicar `entries`.

### R2. Desbloqueio: coluna nova `unlock_after_points`
- **Decision**: `unlock_after_points integer NOT NULL DEFAULT 0` em `campaign_entries`.
- **Rationale**: é campo comum a todas as ações (FR-001) e precisa ser validado e consultado pelo servidor. Guardar no saco chave/valor `campaign_entry_options` tiraria a tipagem.
- **Alternatives**: `CampaignEntryOption`, rejeitada.

### R3. Catálogo de ações: enum `EntryActionType` com valores estáveis
- **Decision**: o backend ganha o enum `EntryActionType` (`Viralt.DTO`), com `VisitPage = 1` e os demais tipos reservados com números fixos (lista em data-model §3). O backend só aceita tipos **habilitados** (nesta entrega: `VisitPage`). O frontend tem um catálogo estático (`entryActionCatalog.ts`) com categoria, ícone, rótulo padrão (chave i18n), campos próprios e `available`.
- **Rationale**: o valor 1 já é "visite nosso site" no seed, então mantém compatibilidade. Números fixos evitam migração de dados quando cada ação nova for habilitada.
- **Alternatives**: catálogo no banco, rejeitado (o catálogo é código: cada ação tem campos e regras próprias); strings em vez de int, rejeitado (a constitution pede enums como `integer`).

### R4. Corrigir `client_entries` para 1:N
- **Decision**: migration `ClientEntriesOneToMany`. A PK passa para `client_entry_id` (identity), com `CampaignEntry.ClientEntries` como coleção, índice `ix_client_entries_client_entry` em `(client_id, entry_id)` e `completed_at` NOT NULL.
- **Rationale**: sem isso nem o fluxo básico (2 participantes na mesma tarefa) funciona. É pré-requisito de FR-010.
- **Alternatives**: nenhuma viável.

### R5. Regras de cumprimento num serviço de domínio
- **Decision**: o novo `EntryCompletionService.Complete(token, entryId, entryValue)` substitui a lógica do controller. Ele roda numa única transação (`SaveChanges` único) e valida, nesta ordem:
  1. o participante existe pelo token secreto;
  2. a tarefa pertence à mesma campanha;
  3. a campanha está publicada e dentro do período (`StartTime`/`EndTime`) e não está encerrada;
  4. o tipo está habilitado;
  5. obrigatórias: se a tarefa não é obrigatória e há obrigatória não cumprida → erro `mandatory_pending`;
  6. desbloqueio: `Client.TotalEntries < UnlockAfterPoints` → `locked`;
  7. repetição: não diária já cumprida → `already_completed`; diária cumprida no mesmo dia-calendário do fuso da campanha → `already_completed_today`.

  Depois grava o `ClientEntry` com `EntriesEarned = Entries` e soma `Client.TotalEntries`.
- **Rationale**: FR-010 a FR-013 exigem que o servidor garanta as regras. A constitution pede a lógica no Domain, não no controller.
- **Alternatives**: manter no controller, rejeitada.

### R6. "Dia" = dia-calendário no fuso da campanha
- **Decision**: converte `DbClock.UtcNow()` e o `CompletedAt` (UTC) para `Campaign.Timezone` (ID IANA) com `TimeZoneInfo.FindSystemTimeZoneById`, e compara as datas. Se o fuso estiver vazio ou for inválido, usa `America/Sao_Paulo`.
- **Rationale**: decisão da spec (edge case "vira à meia-noite no fuso da campanha"). O .NET 8 resolve IANA no Linux e no Windows (ICU). O fuso já é escolhido no construtor.
- **Alternatives**: janela móvel de 24 h (atual), rejeitada por não ser o que o participante entende por "diária".

### R7. Obrigatórias: todas antes das demais
- **Decision**: enquanto houver alguma obrigatória não cumprida pelo participante, só as obrigatórias ficam disponíveis. O construtor impede obrigatória com `unlockAfterPoints > 0` (validado também no servidor).
- **Rationale**: spec US2-4 e FR-007/FR-011.

### R8. Validação do CRUD com FluentValidation
- **Decision**: `CampaignEntryValidator` (skill `dotnet-fluent-validation`) valida:
  - `title` com 1 a 300 caracteres;
  - `entries` ≥ 1;
  - `unlockAfterPoints` ≥ 0;
  - não pode ser `mandatory && unlockAfterPoints > 0`;
  - `entryType` habilitado;
  - para `VisitPage`, `targetUrl` absoluta http/https com até 500 caracteres.

  O aviso de "desbloqueio inalcançável" é só do frontend (não bloqueia).
- **Rationale**: o CRUD hoje aceita qualquer coisa, e a constitution recomenda FluentValidation.

### R9. Publicar exige ao menos uma tarefa
- **Decision**: o construtor bloqueia a publicação sem tarefas (pendência no passo Revisar). No servidor, a regra fica no update de status para publicada. Como hoje o construtor cria e publica num passo só (insert com `isPublished: true` antes das tarefas), o fluxo do construtor passa a ser:
  1. insert da campanha com `isPublished: false`;
  2. tarefas e prêmios;
  3. update `isPublished: true`.

  O servidor rejeita publicar (insert ou update com `isPublished: true`) sem tarefas.
- **Rationale**: FR-006 garantido também pela API. Campanhas antigas publicadas sem tarefas continuam publicadas (a regra vale para a transição para publicada).

### R10. GraphQL público: esconder campos internos e expor o desbloqueio
- **Decision**: `CampaignEntryType` passa a ignorar `externalEntryId`, `externalProvider`, `entryValue`, `clientEntries` e `campaignEntryOptions` no schema público, e expõe `unlockAfterPoints`. A ordenação continua no cliente por `sortOrder`.
- **Rationale**: a página precisa do desbloqueio, e os campos internos não devem vazar (hoje `clientEntry` permite navegar para dados de participantes).

### R11. Preview: componente de apresentação compartilhado
- **Decision**: extrair o corpo da página pública para `Components/CampaignPageView` (puro, dirigido por props: campanha, prêmios, tarefas, estado do participante e callbacks opcionais). `PublicCampaignPage` o usa com dados reais, e o construtor o usa com um `CampaignPreviewModel` montado do estado do formulário em memória (`mode="preview"`, ações inertes, sem chamadas à API).

  Layout do preview:
  - ≥ 1280 px (`xl`): coluna fixa à direita, dentro de uma moldura de celular de 375 px, `sticky`;
  - abaixo disso: botão "Ver preview" que abre um `Modal` em tela cheia.

  Atualização a cada render, sem debounce (o estado já está em memória; SC-003 ≤ 1 s).
- **Rationale**: uma única fonte de layout garante que o preview é igual à página real. O GraphQL público exige `IsPublished`, então o preview não pode buscar rascunho no servidor.
- **Alternatives**: `<iframe>` de `/c/:slug?preview`, rejeitada (exigiria salvar antes e um modo rascunho no servidor).

### R12. Página pública mobile-first em coluna única
- **Decision**: a página passa a ser uma coluna centralizada (`max-w-xl`) em todas as larguras, com a ordem: hero → contador e status → inscrição ou progresso → tarefas → prêmios → ranking → termos. O cartão de tarefa ocupa a largura toda, com botão ≥ 44 px. Em desktop fica a mesma coluna, centralizada (FR-021). O `EntryMethodCard` ganha os estados:
  - disponível;
  - concluída;
  - concluída hoje (diária) — "de novo amanhã";
  - bloqueada — "faltam N pontos";
  - aguardando obrigatória;
  - obrigatória (selo).

  "Visitar página" abre `targetUrl` com `window.open(url, '_blank', 'noopener')` **no gesto do clique** (antes do `await`, para não ser bloqueado como pop-up) e então chama `complete-entry`.
- **Rationale**: a maioria chega pelo celular. A coluna única também é o formato do preview.

### R13. Fluxo do construtor em 7 passos
- **Decision**: `TABS = ['basic','entries','prizes','login','appearance','settings','review']`.
  - O passo **Login** recebe `nameRequired`/`emailRequired`/`phoneRequired` e `requireEmailVerification`, tirados de onde estão hoje.
  - **Settings** mantém rastreamento, boas-vindas, proteção (VPN e países), termos e redirecionamento.
  - **Entries** é uma lista inline como a de prêmios, com um botão "Adicionar método" que abre um `Modal` com o catálogo agrupado (só VisitPage selecionável, as demais com selo "em breve"). Ao escolher, um formulário é adicionado à lista. Reordenação por botões "subir/descer", acessível por teclado, sem drag-and-drop.
  - Salvamento no `handlePublish`, no mesmo padrão dos prêmios: insert/update/delete, depois `reorder`.
  - Leitura na edição via `campaignById { campaignEntries {...} }`.
  - Novo service/context/hook `campaignEntryService` / `CampaignEntryContext` / `useCampaignEntry` (skill `react-architecture`), inserido na cadeia de providers depois de `PrizeProvider`.
- **Rationale**: FR-014/FR-015/FR-016. Os botões de reordenação atendem WCAG sem biblioteca nova.

### R14. Olho → página pública
- **Decision**: em `CampaignSearchPage`, o olho vira `<a href="/c/{slug}" target="_blank" rel="noopener noreferrer">`, respeitando `VITE_SITE_BASENAME`, com `aria-label` "Abrir página pública de {título} (nova aba)". O detalhe admin continua acessível pelo título ou pelo link de analytics.

## Fora do escopo (registrado)

- `ExternalController` soma `EntriesEarned` em dobro na verificação. Não afeta VisitPage (sem verificação) e fica para a feature da ação que usar verificação.
- `Campaign.TotalEntries` e `TotalParticipants` desatualizados (pendência da 004).
- `MaxEntriesPerUser` não aplicado.
- `WidgetPage` não lista tarefas (segue com "abrir página completa").
