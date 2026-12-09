# Página da campanha: layout compacto para desktop e celular

> Pedido: "A página da campanha deve ter uma aparência para desktop e mobile. Esse novo layout deve
> visar dar menos barra de rolagem vertical do que está dando hoje."
>
> Mockup: [`mockups/campaign-page-layout.html`](./mockups/campaign-page-layout.html) (fluido; estados
> por parâmetro, §12). Tokens: [`theme.css`](./theme.css), **nenhum token novo**. Componentes:
> [`components.md` §40](./components.md#40-página-da-campanha-compacta). Substitui o layout de coluna
> única de [`entry-methods.md` §6](./entry-methods.md#6-página-pública-campaignpageview-cslug) e a
> regra "nada de `sticky`" do §4.1 (só no que este documento libera, §8).
>
> **Status: aprovado em 09/12/2026** (decisões no §13) e **implementado em 09/12/2026** na
> branch `012-campaign-page-layout`. Este documento descreve o que foi construído; as diferenças em
> relação à proposta aprovada e a medição na aplicação real estão no §16.

## 1. O problema medido (baseline)

Medição em 09/12/2026 com puppeteer na stack local (`http://localhost:3000/c/{slug}`), por
`document.documentElement.scrollHeight`. "Inscrito" = token de participante em
`localStorage['viralt:participant:{slug}']`.

| Campanha | Viewport | Visitante | Inscrito | Telas (visitante) |
|---|---|---|---|---|
| `demo` (3 tarefas, 2 prêmios, ranking 10) | 375 × 812 | **3325** | **3446** | 4,1 |
| `demo` | 1440 × 900 | **3293** | **3414** | 3,7 |
| `layout12` (9 tarefas, 5 prêmios, descrição longa) | 375 × 812 | **5215** | **5051** | 6,4 |
| `layout12` | 1440 × 900 | **5031** | **4895** | 5,6 |

`layout12` foi criada pela API com a conta demo para o teste (9 tarefas: site obrigatório,
Facebook, YouTube, perfil do Instagram, novidade diária, pergunta, código secreto, indicação e
TikTok; 5 prêmios; descrição de 5 linhas; regulamento).

Onde a altura vai (`layout12`, 375 px, visitante):

| Seção | Altura | % |
|---|---|---|
| Tarefas (9 cartões, **≈ 215 px cada**) | 1936 | 37 % |
| Prêmios (5 `PrizeCard`, **≈ 310 px cada**: imagem `h-36` + picote) | 1558 | 30 % |
| Inscrição | 498 | 10 % |
| Hero | 400 | 8 % |
| Contador | 150 | 3 % |
| Ranking, regulamento, header, rodapé, espaços | ≈ 670 | 12 % |

No desktop o quadro é o mesmo: a página é uma coluna de **576 px** (`max-w-xl`) no meio de 1440 px,
com 864 px de laterais vazias. Os dois culpados são o cartão de tarefa sempre aberto (botão largo +
linha de status em todas as tarefas, mesmo nas que o visitante ainda não pode fazer) e o cartão de
prêmio com imagem de 144 px.

## 2. Direção: "Painel de campanha"

Mesma identidade (hero escuro com foto e scrim, `brand-edge` no cartão de destaque, âmbar para
pontos, Fredoka nos títulos), com **densidade de painel**: cada item ocupa uma linha, o detalhe abre
sob demanda e o desktop usa a largura que tem.

Cinco mudanças fazem quase todo o ganho:

1. **Tarefa em linha compacta** (`EntryMethodCard density="compact"`, §6.4): ≈ 72 px fechada. Ações
   de link ("Visitar", "Curtir", "Seguir") ficam **na própria linha**; formulários (pergunta,
   código, pesquisa, envio, indicação, Instagram, agenda…) abrem num acordeão, uma por vez.
2. **Prêmio em linha** (`PrizeListItem`, §6.5): miniatura 56 px + posição + nome + quantidade ≈
   72 px (era 310).
3. **Duas colunas no desktop** (§4): inscrição/progresso e tarefas à esquerda; prêmios, ranking e
   regulamento à direita. O hero ocupa as duas colunas e já traz o contador.
4. **"Ver mais" / "Ver todos"** para conteúdo longo (§9): descrição em 3 linhas, 3 prêmios no
   celular (5 no desktop), ranking 3/5, e o visitante vê 4 tarefas + "Ver todas as N tarefas".
5. **Barra fixa no celular** (§6.8): "Participar agora" (visitante) ou pontos + "Próxima tarefa"
   (inscrito), só depois que o cartão de inscrição/progresso sai da tela.

## 3. Faixas pela largura do contêiner

A faixa é decidida **só** pela largura do `@container/page` (raiz do `CampaignPageView`), nunca pela
viewport, porque o mesmo componente vive no preview do construtor. Variantes padrão do Tailwind 4,
sem token novo:

| Faixa | `@container/page` | Grid | Coluna principal | Coluna lateral |
|---|---|---|---|---|
| `compact` | < **56rem** (896 px) | 1 coluna, `mx-auto max-w-2xl` (672 px) | largura toda | continua abaixo das tarefas |
| `split` | **56rem a 63,99rem** (`@4xl/page:`) | `grid-cols-[minmax(0,1fr)_20rem] gap-6` | ≥ 552 px | 320 px |
| `split-wide` | ≥ **64rem** (1024 px, `@5xl/page:`) | `grid-cols-[minmax(0,1fr)_24rem] gap-8` | ≥ 608 px | 384 px |

A `PublicCampaignPage` passa de `max-w-xl` para **`max-w-6xl`** (1152 px) no header, no `main` e no
rodapé, com `px-4 sm:px-6` (fora do `CampaignPageView` os breakpoints de viewport continuam
permitidos).

Medido no mockup (contêiner = viewport − padding, limitado a 1104 px):

| Viewport | Contêiner | Faixa | Principal | Lateral |
|---|---|---|---|---|
| 320 | 288 | compact | 288 | 288 (abaixo) |
| 375 | 343 | compact | 343 | 343 (abaixo) |
| 768 | 720 | compact | 672 (centrada) | 672 (abaixo) |
| 1024 | 976 | split | 632 | 320 |
| 1280 / 1440 / 1920 | 1104 | split-wide | 688 | 384 |
| preview do construtor (375 lógicos, `zoom` 0,75 ou 1) | 343 | compact | 343 | abaixo |

0 rolagem horizontal em todas as larguras acima.

## 4. Estrutura (DOM único, um grid)

A ordem do DOM é a **mesma** em todas as faixas, e é a ordem de leitura e de tabulação. O desktop só
põe a coluna lateral ao lado; nada é reordenado com `order` (WCAG 1.3.2 / 2.4.3).

```html
<div class="@container/page">                                         <!-- raiz do CampaignPageView -->
  <div class="mx-auto grid max-w-2xl gap-3 @sm/page:gap-4
              @4xl/page:max-w-none @4xl/page:grid-cols-[minmax(0,1fr)_20rem] @4xl/page:gap-6
              @5xl/page:grid-cols-[minmax(0,1fr)_24rem] @5xl/page:gap-8">
    <section data-tone="dark" class="@4xl/page:col-span-2">…hero + contador…</section>   <!-- 1 -->
    <div class="flex min-w-0 flex-col gap-3 @sm/page:gap-4 @4xl/page:gap-6">           <!-- coluna principal -->
      <section id="join">…inscrição…</section>   ou   <section>…progresso…</section>      <!-- 2 -->
      <section aria-labelledby="actions-title">…tarefas…</section>                       <!-- 3 -->
    </div>
    <aside aria-label="Prêmios e ranking" class="flex min-w-0 flex-col gap-3 @sm/page:gap-4 @4xl/page:gap-6">
      <section id="prizes">…</section>  <section>…ranking ou ganhadores…</section>  <section>…regulamento…</section>
    </aside>
    <div class="sticky bottom-0 z-10 @4xl/page:hidden">…barra do celular…</div>          <!-- §6.8 -->
  </div>
</div>
```

- Coluna principal e lateral são **dois itens** da mesma linha do grid (e não itens soltos com
  `row-span`): assim uma lateral mais alta nunca abre buraco entre a inscrição e as tarefas.
- Todo filho de grid tem `min-w-0`. Espaço entre seções: `gap-3` abaixo de 384 px de contêiner,
  `gap-4` a partir de `@sm/page:` (era `gap-8`), `gap-6` / `gap-8` no desktop.
- A coluna lateral **não é sticky** (decisão D3, §13): com 5 prêmios e ranking ela tem ≈ 940 px, mais
  que uma tela de 900 px.

## 5. Acima da dobra

| Viewport | O que aparece sem rolar (visitante) | Inscrito |
|---|---|---|
| 1440 × 900 | header, hero com título, descrição (3 linhas), contador e participantes; **formulário inteiro com o botão "Participar agora"**; 2–3 primeiras tarefas; os 5 prêmios | cartão de progresso (pontos + barra), 4 tarefas, prêmios |
| 375 × 812 | header, hero (título, 3 linhas, teaser "1º prêmio: … e mais 4 prêmios", contador), **formulário até o botão "Participar agora"** (base do cartão a 894 px, botão a ≈ 820 px) | progresso inteiro + primeira tarefa |

Antes, a 375 px o botão "Participar agora" ficava em ≈ 1130 px e a primeira tarefa em ≈ 1250 px.
Na implementação a base do botão "Participar agora" fica a **800 px** a 375 × 812 (§16.2).

## 6. Seções

### 6.1 Hero com contador (1)

Mantém o hero atual (foto + scrim, sempre `data-tone="dark"`, `rounded-xl`), mais baixo e com o
contador dentro:

| Parte | Classes |
|---|---|
| Caixa interna | `flex min-h-48 flex-col justify-end gap-3 p-3 @sm/page:gap-4 @sm/page:p-5 @4xl/page:min-h-60 @4xl/page:flex-row @4xl/page:items-end @4xl/page:justify-between @4xl/page:gap-8 @4xl/page:p-8` (era `min-h-72 @sm/page:min-h-80`) |
| Scrim | celular `bg-linear-to-b from-overlay/40 via-overlay/80 to-overlay/95`; desktop `@4xl/page:bg-linear-to-r @4xl/page:from-overlay/95 @4xl/page:via-overlay/80 @4xl/page:to-overlay/40` (texto à esquerda, foto respira à direita) |
| `h1` | `font-display text-2xl font-bold @sm/page:text-3xl @4xl/page:text-4xl break-words` |
| Descrição | `line-clamp-3 max-w-prose text-sm @sm/page:text-base` + botão "Ver mais" (§9.1) |
| Teaser de prêmios (só `compact`) | `<a href="#prizes">` `flex min-h-11 items-center gap-3 rounded-md bg-surface px-3 py-2 text-sm focus-ring @4xl/page:hidden`: troféu `text-accent`, "**1º prêmio: {nome}** e mais N prêmios", seta `fa-arrow-down`. Leva ao `#prizes` (que tem `tabindex="-1"` para receber o foco). Sem prêmios: não renderiza |
| Contador | `CountdownTimer variant="compact"` (§6.2) em `shrink-0 @4xl/page:w-80` |
| Vídeo do YouTube | sai do fluxo (era um bloco 16:9 de 300–400 px): botão `outline sm` "Assistir ao vídeo" (`fa-circle-play`) abaixo da descrição, abre o `Modal` com o `iframe` (carregado só ao abrir). Decisão D4 |

### 6.2 `CountdownTimer variant="compact"`

O `CountdownTimer` tem três variantes: `blocks` (padrão, 4 blocos grandes), **`inline`** (uma linha
só, usada no cabeçalho do `WidgetPage`; era a antiga `compact`, renomeada) e **`compact`** (o cartão
do hero, abaixo).

Cartão sólido `rounded-lg bg-surface p-2.5 @sm/page:p-3` (conjunto escuro do hero): linha "⏳ Termina
em" (`h2` `text-sm font-semibold`) com "**1.284** participantes" (`text-xs`) à direita (`mb-1.5
@sm/page:mb-2`); abaixo 4 blocos `grid grid-cols-4 gap-1.5`, cada um `flex flex-wrap items-baseline
justify-center gap-x-0.5 rounded-md bg-surface-2 px-0.5 py-1 text-center`: número e unidade **na
mesma linha** ("19 DIAS"), voltando a duas linhas só quando o bloco não comporta. Número
`font-display text-xl @4xl/page:text-2xl font-bold leading-tight tabular-nums`, rótulo
`text-[0.6875rem] uppercase text-muted-foreground`. Abaixo de 384 px de contêiner (sem `@sm/page:`)
o cartão usa `p-2.5`, e o hero, `p-3` com espaços `gap-3` (§6.1). ≈ 80–100 px (era 150 + 32 de
espaço). Texto para leitor de tela igual ao anterior (`sr-only`, blocos `aria-hidden`). Encerrada:
"🏁 Encerrada em {data}" + participantes. Agendada: "Começa em" com os mesmos blocos.

### 6.3 Inscrição (2, visitante) e progresso (2, inscrito)

**Inscrição**: mesmo cartão `brand-edge shadow-pop`, `p-4 @sm/page:p-5`, com `@container/join`.

- Cabeçalho em uma linha: `h2` "Participe da campanha" (`text-xl @sm/page:text-2xl`) + "Campos com *
  são obrigatórios." (`text-xs`) à direita, quebrando para baixo quando não cabe.
- Campos `grid gap-4 @lg/join:grid-cols-2` (Nome | E-mail lado a lado no desktop; telefone e data
  seguem o mesmo grid). Dicas de campo continuam ligadas por `aria-describedby`.
- Rodapé `flex flex-col gap-2 @lg/join:flex-row @lg/join:items-center @lg/join:justify-between`:
  botão `primary lg` (`w-full @lg/join:w-auto`) + "🔒 Seus dados só são usados para esta campanha."

**Progresso** (substitui o painel "Você está participando!" de 470 px):

```
[ícone 44] Você está participando!            Seus pontos
           Cada ponto é uma chance a mais.     12 pt        ← text-3xl text-gradient-brand
──────────────────────────────────────────────────────────
3 de 9 tarefas concluídas
[██████░░░░░░░░░░░░]                                       ← h-2 bg-muted / bg-brand-gradient, aria-hidden
Indique amigos: [Copiar link] [WhatsApp] [E-mail]          ← só sem tarefa de indicação (regra atual)
```

- `h2` "Você está participando!" continua com `tabindex="-1"` (alvo do foco depois da inscrição).
- A barra é decorativa; o texto "3 de 9 tarefas concluídas" carrega a informação.
- O campo de link de indicação sai daqui; "Copiar link" copia o mesmo `referralLink` (toast de
  sucesso já existente). Três botões `outline sm` em `flex flex-wrap gap-2`, `flex-1`.
- ≈ 150 px no desktop, ≈ 230 px no celular (era ≈ 470 / 480).

### 6.4 Tarefas (3) e `EntryMethodCard density="compact"`

Cabeçalho: `h2` "Ganhe mais pontos" (`text-xl @sm/page:text-2xl`) + à direita: visitante "9 tarefas ·
[inscreva-se para liberar](#join)" (link que rola até o cartão de inscrição e **foca direto o
primeiro campo** do formulário, como o "Participar agora" da barra, §6.8); inscrito "3 de 9
concluídas". O aviso "Comece pelas
tarefas obrigatórias" e o aviso de e-mail (§35.4) continuam entre o cabeçalho e a lista, sem mudança.

Lista `<ul class="mt-3 flex flex-col gap-2">` (era `gap-3`). Cada item:

```html
<li id="task-{id}" class="scroll-mt-4">
  <article aria-labelledby="task-{id}-t" class="rounded-lg shadow-sm {borda por estado}">
    <div class="flex items-center">
      <h3 class="min-w-0 flex-1">
        <!-- expansível: botão de disclosure; não expansível: o mesmo conteúdo num <div class="flex min-h-16 items-center gap-3 p-3"> -->
        <button type="button" aria-expanded="false" aria-controls="task-{id}-body"
                class="flex min-h-16 w-full items-center gap-3 rounded-lg p-3 text-left focus-ring">
          <span class="tile size-10 …" aria-hidden="true">…</span>
          <span class="min-w-0 flex-1">
            <span id="task-{id}-t" class="line-clamp-2 break-words font-semibold leading-snug">{título}</span>
            <span class="mt-1 flex flex-wrap items-center gap-1.5">{+N pontos} {Obrigatória} {Diária} {estado}</span>
          </span>
          <i class="fa-chevron-down … aria-expanded:rotate-180 motion-reduce:transition-none" aria-hidden="true"></i>
        </button>
      </h3>
      <!-- ação na linha (só tipos de link, disponível, inscrito): botão, não <a> -->
      <button type="button" class="mr-3 inline-flex min-h-11 shrink-0 … bg-accent …">
        <span>Curtir<span class="sr-only"> a página no Facebook: {título}, N pontos (abre em nova aba)</span></span>
        <i class="fa-arrow-up-right-from-square" aria-hidden="true"></i>
      </button>
    </div>
    <div id="task-{id}-body" class="@container/task border-t border-border p-3" hidden>…corpo atual…</div>
  </article>
</li>
```

| Regra | Especificação |
|---|---|
| Tile | `size-10` (era 44): mesmas cores por tipo (plataforma, Instagram com selo, `bg-surface-2 text-accent`, concluída `bg-surface text-success` + `fa-circle-check`) |
| Selos | `+N pontos` sai do canto e vai para a linha de selos, antes de Obrigatória/Diária. Os selos da linha são `span` de **20 px** de altura (`inline-flex items-center gap-1 whitespace-nowrap rounded-full px-2 py-0.5 text-xs font-semibold`), um tamanho abaixo do `Badge`, para a linha ficar em ≈ 72 px: pontos `bg-accent text-accent-foreground font-display tabular-nums`, Obrigatória `bg-primary text-primary-foreground`, Diária `bg-info-subtle text-info`. Indicação: "+5 pontos por indicação" |
| Estado na linha | Concluída "✓ Concluída" / diária feita "✓ Feita hoje · volte amanhã" (`text-xs font-semibold text-success`, no lugar do selo de pontos); em análise "⏳ Em análise". Inscrito com tarefa bloqueada: **motivo curto** em `text-xs text-muted-foreground` com `fa-lock`, "Após as obrigatórias" ou "Falta 1 ponto" / "Faltam N pontos"; a frase completa ("Conclua as obrigatórias primeiro", "Libera com N pontos" + barra) fica **dentro do painel** |
| Ação na linha | Só nos tipos de **link** (`LinkTypes`, Visitar página, Diária de link) **disponíveis** e com participante inscrito: `button` (não `<a>`) `inline-flex min-h-11 items-center gap-2 rounded-md bg-accent px-3 text-sm font-semibold` que mostra **só a primeira palavra** do CTA do catálogo (`entryActionCatalog`: "Visitar", "Curtir", "Inscrever-se", "Seguir"…); o resto do CTA, a plataforma, o título, os pontos e "(abre em nova aba)" ficam em `sr-only`, e o nome acessível começa pelo texto visível (WCAG 2.5.3). O clique é o mesmo do cartão confortável: `window.open(url, '_blank', 'noopener')` no próprio gesto e depois o crédito; enquanto credita mostra o spinner e `aria-busy` |
| Expansível | Tipos com corpo: pergunta, código, carteira, pesquisa, envio de arquivo, compra manual, newsletter, indicação, convite por e-mail, confirmar e-mail, Instagram (passos + "Já fiz"), agenda, personalizada com instruções, fidelidade, e qualquer tarefa com `description`. O corpo é **o conteúdo atual do cartão** abaixo do cabeçalho (formulários, `ReferralCard`, recap, mensagens `aria-live`) |
| Acordeão | Uma aberta por vez. Ao abrir outra, a anterior fecha (o que foi digitado fica no estado do React). Abre sozinha: a tarefa recém-desbloqueada que o participante tocou, ou a de um erro de envio. Não abre nada no carregamento (o mockup mostra a 6 aberta só como exemplo, `?open=6`) |
| Visitante | Linhas **sem ação e não expansíveis** (o cabeçalho da seção já diz "inscreva-se para liberar"); a linha mostra título, pontos e selos, **sem texto de bloqueio** ("Após as obrigatórias" não aparece: o visitante ainda não está esperando nada). Exceção: tarefa com mínimo de pontos (`unlockAfterPoints`) mostra "Faltam N pontos" também ao visitante (ele começa com 0). Mostra 4 + "Ver todas as N tarefas" (§9.3) |
| Bordas | disponível `border border-border bg-surface`; obrigatória pendente `border-2 border-primary`; concluída `border border-success/30 bg-success-subtle` |
| Corpo | `@container/task flex flex-col gap-3 border-t border-border p-3`, sempre montado (fechado = `hidden`, o que foi digitado fica). Os formulários **mantêm o layout anterior** (campo e botão empilhados). **Não implementado**: formulários de uma linha (`input` + botão) lado a lado a partir de `@md/task:` (`flex-col @md/task:flex-row @md/task:items-end`); fica como melhoria futura (§16.1, item 6). Tarefa de link com `description`: o painel mostra só a descrição |
| Erro / envio | mensagens continuam dentro do corpo (`aria-live`); se a tarefa estiver fechada quando chegar um erro, ela abre |
| Preview e widget | o preview usa `compact` (é o mesmo componente) e mostra as **linhas de visitante** (sem ação e sem painel, §8). O `WidgetPage` continua com `comfortable`; pode adotar `density="compact"` depois (fora do escopo) |

A densidade padrão do `EntryMethodCard` passa a ser `compact` na página e no preview. A densidade
atual (`comfortable`) fica disponível para o widget e para os testes existentes.

### 6.5 Prêmios: `PrizeListItem`

Seção `id="prizes" tabindex="-1"` em cartão `rounded-xl border border-border bg-surface p-4
@sm/page:p-5 shadow-sm`. Cabeçalho `h2` "Prêmios" (`text-xl`) + "5 prêmios · 31 unidades"
(`text-xs`). Lista ordenada `<ol class="mt-3 flex flex-col gap-2">`:

| Parte | Classes |
|---|---|
| Item | `flex items-center gap-3 rounded-lg bg-surface-2 p-2`; **1º prêmio** `brand-edge p-2` (destaque) |
| Miniatura | imagem `size-14 shrink-0 rounded-md object-cover alt=""` (o nome está no texto); sem imagem: `grid size-14 place-items-center rounded-md bg-surface text-2xl text-accent` + `fa-trophy` |
| Posição | `text-xs font-semibold uppercase tracking-wide` "1º prêmio" |
| Nome | `h3` `line-clamp-2 break-words font-display text-base font-semibold leading-snug` |
| Detalhe | `line-clamp-1 text-xs text-muted-foreground` "2 unidades · {descrição}"; "Mínimo de N pontos" quando houver (`minEntriesRequired`) entra no lugar da descrição |

A descrição completa do prêmio, quando cortada, fica no `title` da linha e no regulamento; não há
modal de detalhe (decisão D5, §13).

### 6.6 Ranking: lista compacta

`LeaderboardTable` ganha `variant="compact"` (lista, não tabela): `h2` "Quem mais pontuou" + legenda
"pontos" (`aria-hidden`); `<ol>` de linhas `flex min-h-11 items-center gap-3 rounded-md px-2`:
posição `size-7 rounded-full` (1º `bg-accent text-accent-foreground`, demais `bg-muted`), nome
`truncate text-sm`, pontos `font-semibold tabular-nums` + "pontos" em `sr-only`. O participante
atual `bg-accent-subtle` + "(você)". Mostra 3 no `compact` e 5 no `split`, com "Ver os 10
primeiros" (§9).

### 6.6a Ganhadores (campanha encerrada com sorteio)

Quando a campanha está encerrada e já tem ganhadores, a seção "Ganhadores" (`WinnerList`, novo em
`Components/CampaignPageView/WinnerList.tsx`) **ocupa o lugar do ranking** na lateral. Nunca aparece
no preview. Mesmo cartão e mesma densidade do ranking compacto:

| Parte | Classes |
|---|---|
| Título | `h2` "Ganhadores" `font-display text-xl font-bold` |
| Lista | `<ol class="mt-2 flex flex-col gap-0.5">`, linha `flex min-h-11 items-center gap-3 rounded-md px-2 py-1` |
| Marca | troféu em `grid size-7 place-items-center rounded-full bg-accent text-accent-foreground` (`aria-hidden`) |
| Texto | nome `truncate text-sm font-semibold` (+ `title`); título do prêmio abaixo, `truncate text-xs text-muted-foreground` (+ `title`) |
| Participante atual | `bg-accent-subtle` + "(você)" (só se inscrito) |
| Limite | 3 no `compact`, 5 no `split` + "Ver todos os N ganhadores" / "Ver menos" (`aria-expanded`, `aria-controls`, mesmo botão de texto do §9) |

Só campos públicos (GraphQL `winners(slug)`, sem autenticação): id do ganhador, id do participante,
nome de exibição (o mesmo do ranking), id e título do prêmio, data do sorteio. Nada de e-mail,
telefone ou outros dados de contato.

### 6.7 Regulamento

Uma linha só, em cartão `flex flex-wrap items-center justify-between gap-x-3 rounded-xl border
border-border bg-surface px-4 py-2 @sm/page:px-5`: `h2` "📄 Regulamento" (`text-sm font-semibold`)
e o link "Ler regulamento ↗" (`min-h-11`, `text-link underline`, "(abre em nova aba)" em `sr-only`).
≈ 60 px (era 118 + espaço).

### 6.8 Barra fixa do celular

Último filho do grid: `sticky bottom-0 z-10 @4xl/page:hidden`, **nunca `fixed`** (funciona dentro do
`overflow-y-auto` da tela do preview e da página). Conteúdo: `rounded-t-xl border border-b-0
border-border bg-surface px-4 py-2 shadow-lg` (superfície sólida, vale para qualquer fundo).

| Estado | Conteúdo |
|---|---|
| Visitante | botão `primary` `min-h-12 w-full` "🎟 Participar agora" → rola até o `#join` e **foca direto o primeiro campo** do formulário (`input`/`select`/`textarea`; sem campo, o próprio cartão) |
| Inscrito | `role="region" aria-label="Seu progresso"`: "**12 pt** · 3 de 9 tarefas" + barra `h-1.5` (decorativa) + botão `accent` `min-h-11` "Próxima tarefa ↓" → rola até a próxima tarefa disponível (obrigatória primeiro), abre-a se expansível e move o foco para o seu cabeçalho |
| Todas feitas, encerrada | não renderiza |

Aparece **só depois que o cartão de inscrição/progresso sai da tela por cima**
(`IntersectionObserver` sobre o cartão: oculta enquanto `isIntersecting` ou enquanto o cartão está
abaixo). Oculta = `hidden` (não ocupa espaço nem entra na tabulação). Rolagem com `behavior: 'auto'`
quando `prefers-reduced-motion`. No preview (`inert`) ela aparece igual, sem ação.

## 7. Estados da página

| Estado | Hero | Coluna principal | Lateral | Barra |
|---|---|---|---|---|
| Não inscrito (aberta) | selo Ativa + contador | Inscrição; tarefas sem ação, 4 + "Ver todas" | prêmios, ranking, regulamento | "Participar agora" |
| Inscrito | idem | Progresso; tarefas com ação na linha e acordeão | idem | pontos + "Próxima tarefa" |
| Todas as tarefas feitas | idem | Progresso com 🏆 "Você concluiu todas as tarefas!" e "Volte amanhã: a tarefa diária libera de novo." (só se houver diária) + "Indique amigos" (botões de compartilhar, mesmo com tarefa de indicação); a lista vira um botão `aria-expanded` "✓ Ver tarefas concluídas (9)" (`bg-success-subtle`), fechado | idem | não |
| Encerrada / pausada | selo Encerrada (ou Pausada) + "Encerrada em {data}" no lugar do contador | cartão "🏁 Inscrições encerradas" + "Esta campanha terminou em {data}. Os ganhadores serão avisados por e-mail." (pausada: "A participação está pausada no momento."); inscrito vê também os pontos finais; **sem** seção de tarefas para visitante, tarefas fechadas ("Ver tarefas (9)") para inscrito | idem; "Ganhadores" (§6.6a), quando houver, no lugar do ranking | não |
| Agendada | selo Agendada + "Começa em" | inscrição desabilitada com "As inscrições abrem em {data}" (regra atual) | idem | não |

## 8. Dentro do preview do construtor

- O preview tem sempre 375 px lógicos (painel com `zoom` 0,75/1 e modal `sm:w-[375px]`), então o
  `@container/page` mede 343 px: **sempre a faixa `compact`**. Nenhuma mudança em
  `CampaignPreview` ou em `builder-layout.md`.
- Regras do §4.1 de `entry-methods.md` que continuam: só variantes `@…/page`, nada de `sm:`/`md:`/
  `lg:`, `fixed`, `min-h-dvh` ou `h-screen` dentro do `CampaignPageView`. **Muda**: `sticky` passa a
  ser permitido só na barra do §6.8 (ela gruda no fundo da tela do preview, que é o contêiner com
  rolagem).
- O preview mostra o estado "visitante": as tarefas aparecem como **linhas de visitante** (título,
  pontos e selos, sem ação na linha e sem painel), coerente com D6 e US5. Isso substitui a regra das
  features 008/009 de mostrar o corpo "como se o participante estivesse inscrito"
  ([`components.md` §27.8 e §31.8](./components.md#318-preview-e-widget)), que continua valendo só
  para a densidade `comfortable`. O teaser de prêmios e "Ver mais" funcionam como leitura (o
  conteúdo é `inert`).
- Fora do escopo (decisão D6, §13): não há seletor "Celular | Computador" no preview; ele segue na
  faixa `compact`. Fica como evolução futura (o `CampaignPageView` já suportaria; precisaria de uma
  tela de 1024 px lógicos com `zoom` ≈ 0,37).

## 9. Conteúdo longo

| Caso | Regra |
|---|---|
| 9.1 Descrição longa | `line-clamp-3`; o botão "Ver mais" / "Ver menos" (`aria-expanded`, `aria-controls` = id do parágrafo, `min-h-11`, anel `ring-inverse` sobre o hero) só aparece se `scrollHeight > clientHeight` do parágrafo (medir no `ResizeObserver`). Quebras de linha do organizador preservadas (`whitespace-pre-line`) |
| 9.2 Título longo | `line-clamp` não: o `h1` quebra (`break-words`); no header da página continua `truncate` |
| 9.3 Muitas tarefas | Visitante: 4 + "Ver todas as N tarefas" (expande no lugar, `aria-expanded` na lista). Inscrito: todas visíveis (são o que ele vai fazer); a partir de 3 concluídas não diárias, elas descem para um grupo fechado "✓ Concluídas (N)" no fim da lista (decisão D2) |
| 9.4 Muitos prêmios | `compact`: 3 + "Ver todos os N prêmios"; `split`: 5 + o mesmo botão. Expande no lugar; "Ver menos" recolhe |
| 9.5 Ranking | 3 (`compact`) / 5 (`split`) + "Ver os 10 primeiros". Participante atual fora do recorte: linha extra no fim, separada por "…" (`aria-hidden`) |
| 9.6 Títulos de tarefa / prêmio | `line-clamp-2` + `break-words`; o nome completo vai no `aria-labelledby` (o texto cortado visualmente continua inteiro no DOM) |

Os botões "Ver …" usam `text-link underline underline-offset-2 min-h-11` + chevron, e o foco fica
no próprio botão depois de expandir. Itens ocultos usam `hidden` (fora da árvore de acessibilidade).

## 10. Temas e fundo

- **Tom**: nada muda em `campaignTheme.ts`. Todas as superfícies novas usam tokens (`surface`,
  `surface-2`, `border`, `muted`, `accent`, `primary` só como preenchimento). Conferido com
  `data-tone="dark"` e no padrão da marca (claro).
- **Hero**: sempre `data-tone="dark"`; o teaser e o contador são superfícies sólidas do conjunto
  escuro (nada de translucidez sobre a foto).
- **Imagem de fundo** (§24 de `components.md`): prêmios, ranking, regulamento, inscrição e progresso
  já são cartões sólidos; a seção de tarefas recebe `BG_PANEL_CLASSES` (como hoje); a barra do
  celular é sólida. Conferido com Cobrir e Mosaico (pior caso de contraste), tons claro e escuro.
- **Cor do organizador**: CTA "Participar agora" e selo Obrigatória continuam `bg-primary` (com o
  `primary-foreground` calculado); pontos e ações de tarefa continuam `accent`.

## 11. Acessibilidade e teclado

- Ordem de tabulação = ordem visual de leitura: hero (Ver mais, teaser, vídeo) → inscrição/progresso
  → tarefas (para cada linha: disclosure, depois ação) → "Ver todas" → prêmios → ranking →
  regulamento → barra (quando visível) → rodapé.
- Disclosure nativo (`button` + `aria-expanded` + `aria-controls`) dentro do `h3`: o nome do botão é
  o título + selos. Ação da linha é um elemento separado (nunca botão dentro de botão).
- Alvos: linha ≥ 64 px, ações e "Ver …" ≥ 44 px, CTA 48 px.
- Barras de progresso decorativas (`aria-hidden`), sempre com o número em texto.
- Anúncios atuais (`aria-live` do `main`) continuam; abrir/fechar acordeão não anuncia (o
  `aria-expanded` basta).
- `prefers-reduced-motion`: sem rotação do chevron (`motion-reduce:transition-none`), rolagem
  instantânea.
- Zoom 200 % (720 px CSS a 1440): faixa `compact`, sem rolagem horizontal.
- Verificado no mockup: **axe-core (`wcag2a`, `wcag2aa`, `wcag21a`, `wcag21aa`) 0 violações e 0
  rolagem horizontal** a 375 e 1440 px nos 10 cenários do §12, e com a barra fixa visível.

## 12. Metas mensuráveis

Medido no mockup (mesmos textos, 9 tarefas e 5 prêmios de `layout12`; 3 tarefas e 2 prêmios de
`demo`), com `scrollHeight`:

| Cenário | 375 × 812 hoje → novo | Redução | 1440 × 900 hoje → novo | Redução |
|---|---|---|---|---|
| `layout12` visitante | 5215 → **2199** | **−58 %** | 5031 → **1425** | **−72 %** |
| `layout12` inscrito (1 tarefa aberta) | 5051 → **2511** | **−50 %** | 4895 → **1501** | **−69 %** |
| `layout12` todas feitas | — → 1798 | — | — → 1425 | — |
| `layout12` encerrada | — → 1435 | — | — → 1425 | — |
| `demo` visitante | 3325 → **1847** | **−44 %** | 3293 → **1161** | **−65 %** |
| `demo` inscrito | 3446 → **1730** | **−50 %** | 3414 → **1161** | **−66 %** |

Em telas: celular de 6,4 para 2,7 telas; desktop de 5,6 para 1,6 telas (`layout12`, visitante).

**Critério de aceite para a implementação** (o formulário real de inscrição é ≈ 90 px mais alto que
o do mockup, por isso a folga de ≈ 10 %):

Resultado na aplicação real em 09/12/2026 (detalhe no §16.2):

- [x] `layout12` visitante: ≤ **2450 px** a 375 × 812 e ≤ **1600 px** a 1440 × 900 → **2149** e
      **1333**.
- [x] `layout12` inscrito com todas as linhas fechadas: ≤ **2450 px** a 375 e ≤ **1650 px** a 1440
      → **2352** e **1468**.
- [x] `demo` visitante: ≤ **2000 px** a 375 e ≤ **1300 px** a 1440 → **1715** e **1094**.
- [x] A 375 × 812, o botão "Participar agora" visível sem rolar (base a **800 px**).
- [x] A 1440 × 900, o botão "Participar agora" e o 1º prêmio visíveis sem rolar: base do botão a
      **638 px** (`layout12`) / **571 px** (`demo`) e base do 1º prêmio a **489 px** / **482 px**.
- [x] 0 rolagem horizontal de 320 a 1920 px (320, 375, 768, 1024, 1280, 1440, 1920).
- [x] axe 0 violações (A/AA) em todos os cenários medidos.

Mockup por estado (`docs/design/mockups/campaign-page-layout.html?…`): `state=visitor|registered|
done|closed`, `tone=light|dark`, `bg=cover|tile`, `data=rich|demo`, `open={id}`.

## 13. Decisões (aprovadas em 09/12/2026)

Todas as decisões foram aprovadas com a proposta; a alternativa fica registrada só como histórico.

| # | Decisão | Aprovado | Alternativa descartada |
|---|---|---|---|
| D1 | Largura da página | `max-w-6xl` (1152 px) com 2 colunas a partir de 896 px de contêiner | `max-w-5xl` (1024 px): lateral sempre 320 px, um pouco mais de rolagem |
| D2 | Tarefas concluídas | Descem para o grupo fechado "Concluídas (N)" quando houver ≥ 3 | Ficam na ordem do organizador (mais rolagem para quem já fez muitas) |
| D3 | Coluna lateral fixa (`sticky`) | Não (ela passa da altura da tela com 5 prêmios + ranking) | Fixar só o cartão de prêmios quando `min-height: 56rem` |
| D4 | Vídeo do YouTube | Botão "Assistir ao vídeo" no hero, abre modal | Manter o vídeo embutido na coluna lateral (16:9 de 384 px = 216 px) |
| D5 | Descrição do prêmio | 1 linha + `title`; descrição completa no regulamento; sem modal | Modal de detalhe ao tocar no prêmio |
| D6 | Preview "Computador" no construtor | Fora do escopo (preview segue `compact`) | Seletor Celular / Computador no preview |
| D7 | Visitante vê 4 tarefas | Sim, com "Ver todas as N tarefas" | Ver todas (≈ +400 px no celular com 9 tarefas) |

## 14. Arquivos afetados (para o `react-developer`)

| Arquivo | Mudança |
|---|---|
| `Pages/PublicCampaignPage/index.tsx` | `max-w-xl` → `max-w-6xl` e `px-4 sm:px-6` no header, `main` e rodapé; `pt-2` no `main` |
| `Components/CampaignPageView/index.tsx` | Grid do §4, ordem do DOM, hero do §6.1, progresso do §6.3, regulamento em linha, barra do §6.8, limites "Ver …" (§9) com a faixa vinda de `hooks/useContainerWidth.ts` (896 px; valor inicial `compact`) |
| `Components/CampaignPageView/` (novos) | `CampaignHero.tsx` (§6.1), `ClosedNotice.tsx` (§7), `ProgressCard.tsx` (§6.3), `TaskList.tsx` (lista, acordeão, "Ver todas", grupo de concluídas, `openNext()` da barra), `StickyBar.tsx` (§6.8), `WinnerList.tsx` (§6.6a), `pageFocus.ts` (rolagem com `prefers-reduced-motion`, `focusFirstField` do "Participar agora" e de "inscreva-se para liberar") |
| `Components/EntryMethodCard/index.tsx` (+ `cardStyles.ts`) | Prop `density?: 'compact' \| 'comfortable'` (§6.4); o corpo atual vira o painel do acordeão; estado aberto controlado pela `TaskList` (`expanded`, `onToggle`, `onRequestOpen`); `compactRowClasses`, `inlineActionClasses` |
| `Components/PrizeCard` → novo `Components/PrizeListItem` | §6.5 (o `PrizeCard` fica para o widget/outros usos) |
| `Components/CountdownTimer` | `variant="compact"` = cartão do hero (§6.2); a antiga `compact` de uma linha virou `inline` |
| `Pages/WidgetPage/index.tsx` | `CountdownTimer variant="inline"` (só a troca de nome) |
| `hooks/useLineClamp.ts`, `hooks/useContainerWidth.ts` | "Ver mais" só quando o texto foi cortado (§9.1); faixa `compact`/`split` do contêiner |
| `Components/LeaderboardTable` | `variant="compact"` (§6.6) |
| `Components/CampaignJoinForm` | Grid `@container/join` de 2 colunas (§6.3) |
| i18n (pt, en, es) | Textos do §15 |
| `test/*` | Testes que procuram o painel "Indique amigos" ou o `PrizeCard` na página |

## 15. Textos (pt) e chaves sugeridas

| Chave | pt |
|---|---|
| `public.description_more` / `public.description_less` | Ver mais / Ver menos |
| `public.prize_teaser` | 1º prêmio: {{title}} |
| `public.prize_teaser_more` | e mais {{count}} prêmio / e mais {{count}} prêmios |
| `public.prizes_summary` | {{prizes}} prêmios · {{units}} unidades |
| `public.prizes_show_all` | Ver todos os {{count}} prêmios |
| `public.show_less` | Ver menos |
| `public.tasks_count_locked` | {{count}} tarefas · inscreva-se para liberar |
| `public.tasks_show_all` | Ver todas as {{count}} tarefas |
| `public.tasks_done_group` | Ver tarefas concluídas ({{count}}) |
| `public.progress_tasks` | {{done}} de {{total}} tarefas concluídas |
| `public.all_done_title` | Você concluiu todas as tarefas! |
| `public.all_done_daily` | Volte amanhã: a tarefa diária libera de novo. |
| `public.leaderboard_show_more` | Ver os {{count}} primeiros |
| `public.terms_read` | Ler regulamento (já existe) |
| `public.watch_video` | Assistir ao vídeo |
| `public.sticky_join` | Participar agora |
| `public.sticky_progress_label` | Seu progresso |
| `public.sticky_progress` | {{points}} pt · {{done}} de {{total}} tarefas |
| `public.next_task` | Próxima tarefa |
| `public.closed_title` | Inscrições encerradas |
| `public.closed_text` | Esta campanha terminou em {{date}}. Os ganhadores serão avisados por e-mail. |
| `public.paused_text` | A participação está pausada no momento. |
| `public.ended_on` | Encerrada em {{date}} |
| `entryMethod.state.doneTodayRow` | Feita hoje · volte amanhã |
| `entryMethod.state.waitingMandatoryRow` | Após as obrigatórias |
| `entryMethod.state.lockedRow` | Falta {{count}} ponto / Faltam {{count}} pontos |
| `entryMethod.points_per_referral` | +{{count}} pontos por indicação (já existe como `referral.pointsBadge`) |
| `public.winners_title` | Ganhadores |
| `public.winners_show_all` | Ver {{count}} ganhador / Ver todos os {{count}} ganhadores |

## 16. Implementação (09/12/2026)

### 16.1 Diferenças em relação à proposta aprovada

| # | Ponto | Proposta | Implementado |
|---|---|---|---|
| 1 | `CountdownTimer` | `variant="compact"` novo | A antiga `compact` de uma linha (cabeçalho do widget) foi renomeada para **`inline`**; `compact` é o cartão do hero. Abaixo de 384 px de contêiner: hero `p-3` e espaços menores, contador `p-2.5`, blocos com número e unidade na mesma linha ("19 DIAS"), seções com `gap-3` (`gap-4` a partir de 384 px) (§4, §6.1, §6.2) |
| 2 | Linhas de tarefa | Estado de bloqueio com a frase inteira na linha; ação `<a>` com CTA curto | Visitante: só pontos e selos, sem texto de bloqueio (exceto "Faltam N pontos" de tarefa com mínimo de pontos). Inscrito: motivo curto ("Após as obrigatórias" / "Falta(m) N ponto(s)"), frase completa no painel. Selos `span` de 20 px. Ação na linha é **`button`** (`window.open` + crédito), mostra só a primeira palavra do CTA ("Visitar", "Curtir", "Inscrever-se") e o CTA completo em `sr-only` (§6.4) |
| 3 | Foco | "Participar agora" foca o primeiro campo | "Participar agora" (barra) **e** o link "inscreva-se para liberar" focam direto o primeiro campo do formulário (`pageFocus.focusFirstField`) (§6.4, §6.8) |
| 4 | Encerrada com ganhadores | "ganhadores no lugar do ranking" (sem detalhe) | Nova lista compacta "Ganhadores" (`WinnerList`): troféu, nome, título do prêmio, 3/5 + "Ver todos os N ganhadores", "(você)"; só campos públicos (§6.6a) |
| 5 | Preview do construtor | "estado visitante como hoje" | Linhas de visitante, sem painéis (coerente com D6/US5). Substitui, para a densidade `compact`, o "corpo como se inscrito" de `components.md` §27.8 e §31.8 (§8) |
| 6 | Formulários nos painéis | Lado a lado a partir de `@md/task:` | **Não implementado**: os formulários ficam como antes (empilhados). Melhoria futura (§6.4 "Corpo") |

### 16.2 Medição na aplicação real

Puppeteer na stack local, `document.documentElement.scrollHeight`, mesmas campanhas do §1 (inscrito
com todas as linhas fechadas). Telas = altura ÷ altura da viewport.

| Cenário | 375 × 812 antes → depois | Redução | 1440 × 900 antes → depois | Redução |
|---|---|---|---|---|
| `layout12` visitante | 5215 → **2149** (2,6 telas) | **−59 %** | 5031 → **1333** (1,5 tela) | **−74 %** |
| `layout12` inscrito | 5051 → **2352** | **−53 %** | 4895 → **1468** | **−70 %** |
| `demo` visitante | 3325 → **1715** | **−48 %** | 3293 → **1094** | **−67 %** |
| `demo` inscrito | 3446 → **1788** | **−48 %** | 3414 → **1107** | **−68 %** |

- A 375 × 812 (visitante), a base do botão "Participar agora" fica a **800 px**: visível sem rolar.
- axe-core (`wcag2a`, `wcag2aa`, `wcag21a`, `wcag21aa`): **0 violações** em todos os cenários.
- **0 rolagem horizontal** de 320 a 1920 px.
- A 1440 × 900 (visitante), base do botão "Participar agora" a **638 px** (`layout12`) / **571 px**
  (`demo`) e base do 1º prêmio a **489 px** / **482 px**: ambos visíveis sem rolar.
- Todos os critérios de aceite do §12 atendidos. No visitante a
  página real ficou abaixo do mockup (2149 × 2199 a 375; 1333 × 1425 a 1440).
