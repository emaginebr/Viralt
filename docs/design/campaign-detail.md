# Página da campanha com desempenho, filtro por marca e logo da marca (feature 015, T001)

Especificação de design da feature `specs/015-campaign-insights` (US1–US4, FR-001..FR-019), seguindo
`contracts/ui.md`, `contracts/api-performance.md` e `research.md` R4–R7. Destino: `react-developer`
(Tailwind 4 + tokens do `theme.css` + `frontend/src/Components/ui/`). **Não é código React.**

- **Sem token novo e sem biblioteca de gráficos** (R4). Só os tokens atuais (`tokens.md`):
  `primary`, `secondary`, `muted`, `muted-foreground`, `border`, `input`, `surface`, `surface-2`,
  `ring`. Nenhum hex no `.tsx`, nenhuma paleta padrão do Tailwind.
- **Componentes usados** (existentes): `PageContainer` (`variant="builder"`)/`PageHeader`,
  `Breadcrumb`, `Card`/`CardHeader`/`CardContent`, `Button`, `Badge`, `Alert`, `Select`, `Input`,
  `Table`, `Skeleton`/`SkeletonGroup`, `BrandLogoFrame`, `CampaignPreview`, `CampaignStatusBadge`,
  `EmbedCodeSection`, ícones FontAwesome, catálogo `Services/entryActionCatalog.ts`.
- **Componentes novos** (em `Components/charts/`): `DailyBarChart`, `RankedBarList` e o auxiliar
  `ChartCard` (moldura comum: título, subtítulo, "Ver como tabela", estados).
- Padrões de base: `components.md` §0 (foco `outline-ring`, alvo ≥ 44 px, `motion-safe:`),
  `builder-layout.md` (faixas por container e prévia), `brands.md` §1 (porta-retrato do logo).

---

## 1. Direção visual

**"Painel de bordo editorial"**: a página da campanha deixa de ser um cartão de números e vira uma
leitura de cima para baixo — *quanto* (números), *quando* (cadastros por dia), *o quê* (tarefas que
mais rendem) — com a campanha viva ao lado (prévia), na mesma posição do construtor. Gráficos
planos, sem gradiente, sem sombra própria: barras sólidas em `primary` sobre o cartão `surface`, um
único destaque (`secondary`) para o melhor dia / a melhor tarefa, sempre acompanhado de texto.

Prioridades (`ui-ux-pro-max`): acessibilidade (tabela equivalente, nada só por cor, teclado) →
toque (alvos ≥ 44 px nos controles; barras são alvos de teclado/hover, não de toque obrigatório) →
desempenho (SVG/HTML leve, 1 requisição para os dois gráficos) → layout → cor → movimento.

---

## 2. Página `/campaigns/:id`

### 2.1 Grid por faixa de container

O wrapper da página é um container nomeado, medido com `useContainerWidth` (como o construtor):

```
PageContainer variant="builder"
└ div ref=detailRef  class="@container/detail" data-band={band}
  ├ PageHeader (largura total)
  └ div class="grid items-start gap-6
              @builder-medium/detail:grid-cols-[minmax(0,1fr)_301px]
              @builder-wide/detail:grid-cols-[minmax(0,1fr)_399px]"
    ├ main column  class="@container/main flex min-w-0 flex-col gap-6"
    └ CampaignPreview (só medium/wide)
```

| Faixa (largura do container) | Grid | Prévia |
|---|---|---|
| largo ≥ 1280 px | `minmax(0,1fr)_399px` | `<CampaignPreview variant="panel" band="wide">` (moldura 375 px, sticky) |
| médio 896–1279 px | `minmax(0,1fr)_301px` | `<CampaignPreview variant="panel" band="medium">` (escala 0,75, sticky) |
| estreito < 896 px | uma coluna | `<CampaignPreview variant="button">` nas ações do `PageHeader` |

> Nota de API: o contrato fala em `variant="wide"`/`"medium"`; o componente real usa
> `variant="panel"` + `band`. Usar a API real. O `panel` já é `sticky` (mesmo `top` do construtor,
> `top-24`); não reaplicar `sticky` por fora. A prévia é a mesma do construtor
> (`buildPreviewModel` a partir de `campaignFormMapping`, R5): inerte, sem requisições (FR-009).

Wireframe (largo):

```
┌ PageHeader ───────────────────────────────────────────────────────────────────────────────┐
│ Campanhas › Sorteio de Natal                                                               │
│ Sorteio de Natal  [Publicada]                          [Página pública ↗] [✎ Editar] [⋯]   │
│ /c/sorteio-natal · Sorteio · 01/12/2026 – 31/12/2026                                       │
└────────────────────────────────────────────────────────────────────────────────────────────┘
┌ coluna principal ───────────────────────────────────────────────┐ ┌ prévia 399 px ────────┐
│ [StatCard Participantes] [StatCard Pontos] [StatCard Visualiz.] │ │ Prévia · Só visualiz. │
│ ┌ Cadastros por dia ──────────────────────── [Ver como tabela] ┐│ │ ┌───────────────────┐ │
│ │ 128 cadastros de 01/12/2026 a 11/12/2026 · fuso America/S… ││ │ │  (página pública  │ │
│ │ Melhor dia: 08/12 (31 cadastros)                            ││ │ │   no formato de   │ │
│ │ 30┤          ▆                                              ││ │ │   celular)        │ │
│ │ 20┤      ▃ ▅ █ ▄                                            ││ │ │                   │ │
│ │ 10┤  ▂ ▄ █ █ █ █ ▆ ▃                                        ││ │ │                   │ │
│ │  0┼─▁─█─█─█─█─█─█─█─▂──                                     ││ │ └───────────────────┘ │
│ │    01/12  03/12  05/12  07/12  09/12  11/12                 ││ │      (sticky)         │
│ └──────────────────────────────────────────────────────────────┘│ └───────────────────────┘
│ ┌ Tarefas com mais retorno ───────────────── [Ver como tabela] ┐│
│ │ 1  [IG] Siga no Instagram   ████████████████████  64 conclusões                       ││
│ │         192 pontos · 64 participantes                       ││
│ │ 2  [🔗] Visite o site        ████████████          38 conclusões                       ││
│ │ 3  [#]  Código secreto      ░░░░░░░░░░░░░░░░░░░░  Nenhuma conclusão                   ││
│ └──────────────────────────────────────────────────────────────┘│
│ Gerenciar: [ActionCard ×3]                                       │
│ Código de incorporação (EmbedCodeSection)                        │
└──────────────────────────────────────────────────────────────────┘
```

### 2.2 Ordem do conteúdo (coluna principal)

Mesma ordem de DOM em todas as faixas (sem `order` de CSS):

1. **Cabeçalho** (`PageHeader`, fora do grid): breadcrumb, título, `CampaignStatusBadge`, slug,
   tipo, período e ações existentes (FR-019). No estreito, `CampaignPreview variant="button"` entra
   como primeira ação secundária (`Button variant="outline"`, ícone `faEye`, "Ver prévia").
2. **Números totais**: `StatCard` ×3 em `grid gap-4 @2xl/main:grid-cols-3` (sem mudança visual;
   trocar o container de `@container/page` para `@container/main`).
3. **Cadastros por dia**: `ChartCard` + `DailyBarChart` (§3).
4. **Tarefas com mais retorno**: `ChartCard` + `RankedBarList` (§4).
5. **Atalhos**: título "Gerenciar" + `ActionCard` ×3 em `grid gap-4 @2xl/main:grid-cols-3`.
6. **Código de incorporação** (`EmbedCodeSection`, sem mudança).

Os dois gráficos vêm de **uma** requisição (`GET api/Campaign/performance/{id}`), independente da
leitura da campanha e dos números totais: falha/carregamento dos gráficos não bloqueia o resto.

### 2.3 `ChartCard` (moldura comum)

```
<Card as="section" aria-labelledby="{id}-title" aria-describedby="{id}-desc" aria-busy={loading}>
  CardHeader:
    h2#{id}-title  font-display text-xl font-bold text-foreground
    p#{id}-desc    text-sm text-muted-foreground            (subtítulo)
    Button variant="ghost" size="sm" aria-expanded aria-controls="{id}-table"   (Ver como tabela)
  CardContent: gráfico | tabela | skeleton | vazio | erro
```

- "Ver como tabela" alterna **o mesmo conteúdo** entre gráfico e `Table` visível
  (rótulo vira "Ver como gráfico", ícone `faTable` ↔ `faChartColumn`). Com o gráfico visível, a
  tabela continua no DOM como `sr-only` (caminho canônico para leitor de tela); com a tabela
  visível, o gráfico sai do DOM. O botão só aparece com dados.
- Alvo do botão ≥ 44 px (`min-h-11`).

---

## 3. `DailyBarChart` — "Cadastros por dia"

### 3.1 Props (spec, não código)

| Prop | Tipo | Notas |
|---|---|---|
| `data` | `{ date: string /* yyyy-MM-dd */; registrations: number }[]` | já vem com os dias zerados |
| `locale` | `string` | `i18n.language` para `Intl.DateTimeFormat`/`NumberFormat` |
| `idPrefix` | `string` | ids de título/tabela/tooltip |
| `labels` | textos traduzidos (aria, tooltip) | |

As datas `yyyy-MM-dd` já estão no fuso da campanha: **formatar sem converter fuso** (montar a data
como UTC e formatar com `timeZone: 'UTC'`), senão o dia "anda" um para trás.

### 3.2 Dimensões e estrutura

```
div.flex (relative)
├ eixo Y   w-10 shrink-0 (fixo, fora da rolagem)  – rótulos text-xs tabular-nums text-muted-foreground, alinhados à direita
└ div.plot-scroll  min-w-0 flex-1 overflow-x-auto (overscroll-x-contain, scrollbar fina)
   └ div.plot  relative h-48 (192 px de área de barras) + faixa do eixo X h-6 (24 px)
      ├ linhas de grade (absolute, 1 px, bg-border, uma por marca do eixo Y; a do 0 em bg-input)
      ├ lista de barras  flex items-end h-48
      └ rótulos do eixo X  h-6 text-xs text-muted-foreground tabular-nums
```

- Altura total do gráfico: 216 px (+ subtítulo). No estreito, igual (o gráfico rola, não encolhe).
- **Coluna por dia** = `plotWidth / n`. Barra = 70 % da coluna, `max-w-8` (32 px), centrada,
  `rounded-t-sm`. Altura = `registrations / topoDoEixo × 192 px`.
- **Zero**: em vez de barra invisível, um traço de 2 px `bg-input` (o dia existe e é focável).
- **Rolagem**: quando `n > 60` **ou** a coluna ficaria < 10 px, cada coluna passa a ter largura
  fixa de 10 px (barra mínima **6 px** + 4 px de vão) e `.plot` ganha `width: n × 10px`; o eixo Y
  fica parado à esquerda. Ao montar (e ao trocar de dados), `scrollLeft = scrollWidth` sem animação:
  **abre no fim** (dias mais recentes). Mostrar um esmaecido de borda à esquerda quando há conteúdo
  rolado (`mask-image` linear 16 px), puramente decorativo.

### 3.3 Cores e destaque

| Elemento | Classe | Contraste |
|---|---|---|
| Barra | `bg-primary` | 5,74:1 sobre `surface` (≥ 3:1, SC 1.4.11) |
| Barra do **melhor dia** | `bg-secondary` + marcador de texto | ≈ 6:1 sobre `surface` |
| Barra em foco/hover | `bg-primary-hover` (ou `bg-secondary-hover`) + anel `outline-2 outline-offset-2 outline-ring` | |
| Grade | `bg-border` (decorativa) / linha do 0 `bg-input` | |
| Rótulos | `text-xs text-muted-foreground` | ≥ 4,5:1 |

- **Melhor dia** = maior `registrations`; empate → o mais recente. Destaque **nunca só por cor**:
  (a) linha de texto no subtítulo "Melhor dia: {date} ({count} cadastros)"; (b) um pequeno rótulo
  numérico sobre a barra (`text-xs font-semibold text-secondary`, ex. "31") quando houver ≥ 14 px de
  coluna; senão um marcador `faStar` 10 px acima da barra, `aria-hidden`; (c) o `aria-label` da barra
  termina com ", melhor dia".
- Sem animação de entrada. Se houver, só `motion-safe:` (crescer 200 ms com `ease-snappy`).

### 3.4 Eixo Y (3–5 marcas inteiras)

`max = maior valor`. Escolher o menor passo `step ∈ {1, 2, 5} × 10^k` (inteiro ≥ 1) tal que
`ceil(max / step) ≤ 4`; `topo = step × ceil(max / step)`; marcas `0, step, …, topo` (2 a 5 marcas;
se der só 2 — ex. max = 1 — usar `step = 1` com topo 2 para ter 3 marcas). Números com
`Intl.NumberFormat(locale)` (milhar com separador; acima de 9 999 usar `notation: 'compact'`).

### 3.5 Eixo X (`dd/MM`)

- Formato: `Intl.DateTimeFormat(locale, { day: '2-digit', month: '2-digit', timeZone: 'UTC' })`
  (pt/es `dd/MM`, en `MM/dd` — aceitar o padrão do idioma).
- **Sem rolagem**: `maxLabels = floor(plotWidth / 48px)`; `every = ceil(n / maxLabels)`; rotular os
  índices `n-1, n-1-every, …` (ancorado no **último dia**, que sempre tem rótulo). O primeiro dia
  ganha rótulo só se ficar ≥ 48 px longe do vizinho.
- **Com rolagem**: rótulo a cada 7 dias, ancorado no último dia.
- Rótulo centrado na coluna, `whitespace-nowrap`; 1 dia só → um rótulo, barra única centrada com
  largura máxima (32 px).

### 3.6 Tooltip

- Um único elemento visual (`absolute`, `pointer-events-none`, `rounded-md bg-foreground
  text-background px-2 py-1 text-xs shadow-md`, seta opcional) posicionado acima da barra ativa,
  mantido dentro do cartão (clamp horizontal).
- Texto: **"{date}: {count} cadastros"** com data longa (`dd/MM/yyyy` + dia da semana curto, ex.
  "seg., 08/12/2026: 31 cadastros"); pluralização i18next (`_one`: "1 cadastro").
- Abre com **foco** (teclado) e **hover** (ponteiro); fecha com `Esc`, `blur` e `pointerleave`. O
  tooltip é `aria-hidden="true"`: o mesmo texto já está no `aria-label` da barra.
- Toque: tocar numa coluna mostra o tooltip daquela coluna (área de toque = coluna inteira e altura
  total do plot, não só a barra).

### 3.7 Teclado (roving tabindex)

- Lista de barras: `role="list"` com `aria-label` = título do gráfico; cada coluna é
  `role="listitem"` com `tabIndex` 0 (ativa) / -1 (demais) e `aria-label`
  "{data longa}: {n} cadastros[, melhor dia]".
- Ao entrar com Tab, a coluna ativa é o **último dia** (onde o gráfico abre).
- `←`/`→` dia anterior/seguinte; `Home`/`End` primeiro/último; `PageUp`/`PageDown` −7/+7 dias. A
  coluna focada recebe `scrollIntoView({ block: 'nearest', inline: 'nearest' })` dentro da rolagem.
- Foco visível: `outline-2 outline-offset-2 outline-ring` na coluna (não só troca de cor).
- O contêiner de rolagem **não** recebe `tabIndex` próprio (o teclado rola via barras).

### 3.8 Subtítulo e tabela

- Subtítulo: **"{total} cadastros de {from} a {to} · fuso {timezone}"** (datas `dd/MM/yyyy`, fuso
  IANA como vem da API, ex. `America/Sao_Paulo`). Segunda linha: "Melhor dia: {date} ({count}
  cadastros)".
- Tabela (`Table`, caption = título + subtítulo): colunas **Data** (`rowHeader`, data longa) |
  **Cadastros** (`numeric`). Ordem cronológica. Em período longo, a tabela visível fica em
  `max-h-96 overflow-y-auto` com cabeçalho sticky.

---

## 4. `RankedBarList` — "Tarefas com mais retorno"

### 4.1 Dados e ordenação

`entries[]` (`entryId`, `title`, `entryType`, `completions`, `points`, `participants`), já
ordenadas pela API. No frontend, garantir: `completions` desc → `points` desc → título; zeros sempre
no fim. Todas as tarefas aparecem (sem "ver mais"; 20+ tarefas = lista longa, legível).

### 4.2 Linha

`ol` (lista ordenada; `aria-label` = título), cada `li`:

```
li  grid grid-cols-[1.5rem_2.25rem_minmax(0,1fr)] gap-x-3 gap-y-1 items-center py-3 border-b border-border last:border-0
├ posição   text-sm font-semibold tabular-nums text-muted-foreground      "1", "2"…  (aria-hidden; o ol já numera)
├ ícone     tile size-9 rounded-md  (entryActionTileStyle / ícone do tipo pelo entryActionCatalog; aria-hidden)
└ corpo     flex min-w-0 flex-col gap-1.5
   ├ linha 1  flex items-baseline justify-between gap-3
   │  ├ título   truncate text-sm font-semibold text-foreground   title={título completo}
   │  └ valor    shrink-0 text-sm font-semibold tabular-nums text-foreground   "{n} conclusões"
   ├ barra    h-2 w-full rounded-full bg-muted  >  fill h-full rounded-full bg-primary  width={completions/max × 100%}
   └ detalhe  text-xs text-muted-foreground tabular-nums  "{points} pontos · {participants} participantes"
```

- Proporção relativa à **maior** `completions` (a 1ª linha = 100 %). Fill mínimo 4 px quando
  `completions > 0`.
- 1º lugar: fill `bg-secondary` e um `Badge variant="neutral"` "Mais retorno" ao lado do título
  (texto, não só cor), apenas se `completions > 0` e sem empate no topo.
- **Zero**: barra só com o trilho `bg-muted` (sem fill), valor "Nenhuma conclusão" em
  `text-muted-foreground font-normal`, detalhe omitido. Ficam no fim.
- Título truncado: texto completo no atributo `title` e no nome acessível da linha (`li` com
  `aria-label` "{posição}º {título}: {n} conclusões, {points} pontos, {participants} participantes"
  ou "…: nenhuma conclusão"). A linha não é focável (não há ação); o detalhe completo está também
  na tabela.
- Contraste: fill `primary` vs trilho `muted` ≈ 4,8:1 (≥ 3:1); textos ≥ 4,5:1.

### 4.3 Subtítulo e tabela

- Subtítulo: "Conclusões aprovadas por tarefa. Envios pendentes ou recusados e participantes
  desqualificados não contam."
- Tabela: **Tarefa** (`rowHeader`, título completo + tipo em `text-xs`) | **Conclusões** |
  **Pontos** | **Participantes** (todas `numeric`). Mesma ordem da lista.

---

## 5. Estados (os dois cartões)

| Estado | Condição | Conteúdo |
|---|---|---|
| Carregando | requisição em curso | `SkeletonGroup label="Carregando desempenho…"`: no diário, 14 barras `Skeleton` de alturas variadas em `h-48` + linha `h-4 w-1/2` no subtítulo; nas tarefas, 3 linhas (tile `size-9` + 2 linhas de texto + trilho `h-2`). Sem "Ver como tabela". |
| Vazio (diário) | `totalParticipants = 0` e início futuro | ícone `faCalendarDay` 24 px `text-muted-foreground` + **"A campanha começa em {date}"** + "Os cadastros aparecem aqui dia a dia, no fuso da campanha." |
| Vazio (diário) | `totalParticipants = 0` | ícone `faChartColumn` + **"Ainda não há cadastros"** + mesma frase de apoio |
| Vazio (tarefas) | `entries.length = 0` | ícone `faListCheck` + **"Esta campanha ainda não tem tarefas"** + link-botão "Adicionar tarefas" (`Button variant="outline" size="sm"` para a edição da campanha, passo tarefas se a rota aceitar) |
| Sem conclusões | tarefas existem, todas zero | lista normal (todas "Nenhuma conclusão") + nota `text-sm text-muted-foreground` "Nenhuma tarefa foi concluída ainda." acima da lista |
| Erro | falha da requisição de desempenho | em **cada** cartão: `Alert variant="danger"` compacto "Não foi possível carregar o desempenho." + `Button variant="outline" size="sm"` **"Tentar de novo"** (ícone `faRotateRight`); refaz a requisição única e os dois cartões voltam ao skeleton. O resto da página continua. |

Vazios: bloco centrado `flex flex-col items-center gap-2 py-10 text-center`, altura parecida com a
do gráfico (evita salto de layout). 404 na leitura de desempenho = mesmo tratamento de erro (a
página já trata 404 da campanha).

---

## 6. Acessibilidade (WCAG 2.2 AA)

- **Contraste**: textos ≥ 4,5:1 (`foreground`, `muted-foreground`); barras e fill ≥ 3:1 contra o
  fundo/trilho (§3.3, §4.2); anel `ring` ≥ 3:1.
- **Equivalente textual**: cada gráfico tem tabela (`sr-only` ou visível) com caption; título `h2`
  ligado por `aria-labelledby`; subtítulo por `aria-describedby`.
- **Nomes acessíveis**: barras e linhas com `aria-label` completo; ícones `aria-hidden`; botão
  "Ver como tabela" com `aria-expanded`/`aria-controls`.
- **Não só cor**: melhor dia e melhor tarefa sempre com texto ("Melhor dia…", "Mais retorno"); zeros
  com traço + texto "Nenhuma conclusão".
- **Teclado**: roving tabindex no diário (§3.7); tooltip aparece no foco; `Esc` fecha; ordem de Tab
  segue a ordem visual.
- **Foco visível**: `outline-2 outline-offset-2 outline-ring` em barras, botões e links.
- **Carregamento anunciado**: `aria-busy` no cartão + `SkeletonGroup` com rótulo.
- **Movimento**: qualquer transição só em `motion-safe:`.
- **Reflow** (SC 1.4.10): a 320 px CSS, o diário rola dentro do próprio cartão (rolagem em uma
  direção só); nada força rolagem horizontal da página.

---

## 7. Lista `/campaigns` — filtro "Marca"

- Barra de filtros (`role="search"`): grid passa de `sm:grid-cols-[1fr_12rem_auto]` para
  `sm:grid-cols-[1fr_12rem_14rem_auto]` quando o seletor de marca existe (busca | status | **marca**
  | limpar).
- `Select` nativo, label **"Marca"**; opções: **"Todas as marcas"** (`value=""`) + marcas da conta
  por nome (pt-BR `localeCompare`).
- **Logo 20 px**: `<option>` nativa não mostra imagem; o logo da marca **selecionada** aparece como
  adorno à esquerda dentro do controle (`absolute left-3 size-5 rounded-sm object-contain bg-surface
  ring-1 ring-border`, `alt=""`), e o `select` ganha `pl-10`. Sem logo, ou em "Todas as marcas",
  nenhum adorno (padding normal). Se o `Select` não aceitar adorno, acrescentar uma prop
  `startAdornment` ao componente de `ui/` (mudança pequena, reutilizável).
- **Visibilidade**: oculto com 0 marcas (e o grid volta ao de 3 colunas); exibido com 1+.
  Carregando marcas: `Select` `disabled` com "Carregando marcas…". Falha ao carregar marcas: oculta
  o seletor (a lista continua funcionando).
- URL: `?q=&status=&brand=`; `brand` que não está na lista (marca excluída) → tratar como "Todas" e
  remover da URL (`replace`). "Limpar filtros" zera os três e aparece se qualquer um estiver ativo.
- Trocar a marca recarrega a lista (servidor); durante a recarga, a tabela mostra o skeleton de
  linhas existente e o `Select` continua habilitado.
- **Vazio filtrado**: se o filtro de marca está ativo e não há resultado → **"Nenhuma campanha desta
  marca."** + `Button variant="outline"` "Limpar filtros". Sem filtro de marca, mantém as mensagens
  atuais.

---

## 8. Construtor — bloco de logo (Aparência e Revisão)

O logo da campanha **é** o logo da marca (R7); o logo legado sai de cena (remover o caminho
`legacyLogo`/`brandLogoLegacy`).

**Aparência** (`BrandLogoBlock`):

```
Logo
┌ rounded-md border border-border bg-surface-2 p-4 (flex, @sm:flex-row) ─────────────────┐
│ [BrandLogoFrame size="lg"]  Logo da marca {brand}. Ele aparece na página, na prévia,     │
│                             no widget e nos e-mails.                                     │
│                             [✎ Alterar na marca ↗]                                       │
└──────────────────────────────────────────────────────────────────────────────────────────┘
```

- Com logo: `BrandLogoFrame size="lg"` com `alt` "Logo da marca {brand}".
- Sem logo: o porta-retrato mostra a inicial (comportamento atual do `BrandLogoFrame`) e o texto
  vira **"Esta marca não tem logo"** + "A campanha aparece sem logo, só com o nome da marca."; botão
  "Adicionar logo na marca" (ícone `faPlus`).
- Link **"Alterar na marca"** (ícone `faPen`): `NewTabLink variant="outline"` para a página de
  edição da marca. **Atenção**: a rota existente é `/brands/{id}` (não `/brands/{id}/edit`); usar
  `brandPageHref(brand.brandId)` de `Services/brandTarget.ts` (`/brands/{id}?from=builder`), abrindo
  em nova aba como hoje, com o aviso "(abre em nova aba)" no nome acessível.
- Sem marca escolhida: mantém o bloco atual ("Escolha a marca no passo Básico" + botão).

**Revisão** (`ReviewStep`, linha "Logo"): miniatura `BrandLogoFrame size="sm"` do logo da marca (ou
"Esta marca não tem logo" em `text-muted-foreground`) + link `text-link underline` "Alterar na
marca" para o mesmo destino. Nunca usar `appearance.logoImage`.

---

## 9. Chaves de i18n sugeridas (pt)

```
campaignDetail.performance.loading            Carregando desempenho…
campaignDetail.performance.failed             Não foi possível carregar o desempenho.
campaignDetail.performance.retry              Tentar de novo
campaignDetail.performance.showTable          Ver como tabela
campaignDetail.performance.showChart          Ver como gráfico
campaignDetail.daily.title                    Cadastros por dia
campaignDetail.daily.subtitle                 {{total}} cadastros de {{from}} a {{to}} · fuso {{timezone}}
campaignDetail.daily.subtitle_one             1 cadastro de {{from}} a {{to}} · fuso {{timezone}}
campaignDetail.daily.bestDay                  Melhor dia: {{date}} ({{count}} cadastros)
campaignDetail.daily.bestDay_one              Melhor dia: {{date}} (1 cadastro)
campaignDetail.daily.bar                      {{date}}: {{count}} cadastros
campaignDetail.daily.bar_one                  {{date}}: 1 cadastro
campaignDetail.daily.bestSuffix               , melhor dia
campaignDetail.daily.colDate                  Data
campaignDetail.daily.colRegistrations         Cadastros
campaignDetail.daily.empty                    Ainda não há cadastros
campaignDetail.daily.startsOn                 A campanha começa em {{date}}
campaignDetail.daily.emptyHint                Os cadastros aparecem aqui dia a dia, no fuso da campanha.
campaignDetail.entries.title                  Tarefas com mais retorno
campaignDetail.entries.subtitle               Conclusões aprovadas por tarefa. Envios pendentes ou recusados e participantes desqualificados não contam.
campaignDetail.entries.completions            {{count}} conclusões
campaignDetail.entries.completions_one        1 conclusão
campaignDetail.entries.none                   Nenhuma conclusão
campaignDetail.entries.detail                 {{points}} pontos · {{participants}} participantes
campaignDetail.entries.top                    Mais retorno
campaignDetail.entries.noneYet                Nenhuma tarefa foi concluída ainda.
campaignDetail.entries.row                    {{rank}}º {{title}}: {{completions}} conclusões, {{points}} pontos, {{participants}} participantes
campaignDetail.entries.rowNone                {{rank}}º {{title}}: nenhuma conclusão
campaignDetail.entries.colTask                Tarefa
campaignDetail.entries.colCompletions         Conclusões
campaignDetail.entries.colPoints              Pontos
campaignDetail.entries.colParticipants        Participantes
campaignDetail.entries.empty                  Esta campanha ainda não tem tarefas
campaignDetail.entries.add                    Adicionar tarefas
campaignDetail.preview.open                   Ver prévia
campaignSearch.brandLabel                     Marca
campaignSearch.brandAll                       Todas as marcas
campaignSearch.brandLoading                   Carregando marcas…
campaignSearch.emptyBrand                     Nenhuma campanha desta marca.
campaignBuilder.appearance.brandLogo          Logo da marca {{brand}}. Ele aparece na página, na prévia, no widget e nos e-mails.
campaignBuilder.appearance.brandLogoMissing   Esta marca não tem logo
campaignBuilder.appearance.brandLogoMissingHint  A campanha aparece sem logo, só com o nome da marca.
campaignBuilder.appearance.brandLogoAlt       Logo da marca {{brand}}
campaignBuilder.appearance.brandLogoChange    Alterar na marca
campaignBuilder.appearance.brandLogoAdd       Adicionar logo na marca
```

Plurais com sufixos i18next (`_one`/`_other`); números via `Intl.NumberFormat`. Remover
`campaignBuilder.appearance.brandLogoLegacy` (pt/en/es). en/es: traduzir as mesmas chaves.
