# Métodos de pontuar, construtor em 7 passos, preview e página pública (T002)

> **Atualização da feature 006 (tema escuro).** O comportamento, a anatomia, os estados e a
> acessibilidade deste documento continuam valendo. Foram **substituídos**: as classes de cor e de
> borda (`border-2 border-foreground`, `shadow-pop` com borda, `bg-secondary` como painel) → ver
> [`components.md` §21 e o apêndice A](./components.md#21-padrões-públicos-página-da-campanha-widget-preview);
> o layout do construtor (§4.2 grid por `xl:`/`2xl:`, §4.3 moldura e §5 passos) → ver
> [`builder-layout.md`](./builder-layout.md) e o stepper em [`components.md` §14](./components.md#14-stepper-do-construtor).
> Versão original em [`archive/bilhete-premiado/entry-methods.md`](./archive/bilhete-premiado/entry-methods.md).


> Feature `specs/005-campaign-entry-methods`. Fonte funcional: `contracts/builder-ui.md`,
> `data-model.md` §3–§6 e `spec.md`. Tokens: [`theme.css`](./theme.css) e [`tokens.md`](./tokens.md).
> Componentes base: [`components.md`](./components.md). Mockup:
> [`mockups/entry-methods.html`](./mockups/entry-methods.html).
>
> Especificação de design, não código React. Implementação: `react-developer` (T023, T024, T036,
> T041, T047, T048, T049). **Status: aguardando aprovação.**

## 0. Direção e regras gerais

- **Direção**: a mesma "Bilhete Premiado" (pop editorial). No **painel** (construtor) o registro é
  sóbrio: cards `shadow-sm`, sem `shadow-pop`. No **lado público** (cartão de tarefa, página) a
  assinatura aparece no selo de pontos (`Badge points`) e no CTA de inscrição.
- **Só tokens existentes.** Nenhuma cor nova. Valores arbitrários são usados apenas para medidas
  (`w-[375px]`, `rounded-[2.5rem]`), nunca para cor.
- **Ícones**: FontAwesome 6 (Solid e Brands, já no `package.json` 6.6). Ícone decorativo com
  `aria-hidden="true"`; ícone sozinho em botão exige nome acessível.
- **Alvos**: tudo que é clicável tem `min-h-11` (44 px) ou `size-11`. Cartões públicos usam botões
  de `min-h-12` (48 px). Entre alvos, `gap-2` ou mais.
- **Foco**: `focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-ring`
  (components.md §0). Sobre `bg-secondary`, `outline-ring-inverse`.
- **Indisponível mas explicável → `aria-disabled="true"`** (continua focável, o leitor de tela lê o
  motivo pelo `aria-describedby`). `disabled` nativo só quando o motivo já está no rótulo de outro
  controle próximo (ver §1.3, "Liberar após").
- **Nunca só cor**: todo estado tem texto e ícone de forma distinta.
- **Movimento**: só `motion-safe:` (fade/pop de 200 ms). Nada de animar altura.
- **Textos**: pt-BR abaixo; as chaves i18n seguem `contracts/builder-ui.md` §5 (pt, en, es). Prever
  ~30% a mais de largura para o espanhol: nenhum texto em largura fixa.

---

## 1. Passo "Métodos de pontuar" (`EntriesStep`)

Arquivo alvo: `Pages/CampaignBuilderPage/steps/EntriesStep.tsx`. Usa o mesmo invólucro dos outros
passos (`Card` com `CardTitle` "Métodos de pontuar" e `CardDescription`).

**CardDescription**: "Defina as tarefas que o participante cumpre para ganhar pontos. Cada ponto é
uma chance a mais no sorteio ou uma posição melhor no ranking."

**Container queries.** O formulário pode ficar estreito (≈ 430 px a 1280 px, §4.2). Por isso o
conteúdo do passo usa `@container/step` na raiz, e os grids internos usam variantes de container
(`@md/step:`, `@lg/step:`), não de viewport. `@md` = 28 rem (448 px), `@lg` = 32 rem (512 px).

### 1.1 Estado vazio

```html
<div class="flex flex-col items-center gap-4 rounded-md border-2 border-dashed border-input bg-surface px-4 py-8 text-center">
  <span aria-hidden="true" class="grid size-14 place-items-center rounded-full border-2 border-foreground bg-accent text-2xl text-accent-foreground shadow-pop-sm">
    <i class="fa-solid fa-list-check"></i>
  </span>
  <h3 class="font-display text-xl font-bold">Como o participante ganha pontos</h3>
  <ol class="grid w-full max-w-md gap-3 text-left text-sm @md/step:grid-cols-3">
    <li class="flex items-start gap-2"><span class="… size-7 rounded-full bg-secondary text-secondary-foreground font-semibold tabular-nums" aria-hidden="true">1</span>Ele se inscreve na campanha.</li>
    <li …>2 … Cumpre as tarefas que você definir (ex.: visitar seu site).</li>
    <li …>3 … Ganha pontos a cada tarefa. Mais pontos, mais chances.</li>
  </ol>
  <p class="max-w-md text-sm text-muted-foreground">Adicione pelo menos uma tarefa para publicar a campanha.</p>
  <Button variant="primary" leftIcon="fa-plus">Adicionar método de pontuar</Button>
</div>
```

- O número de cada passo é decorativo (`aria-hidden`); a `<ol>` já dá a ordem ao leitor de tela.
- O botão abre o modal "Escolher ação" (§2). Ao fechar sem escolher, o foco volta a ele (Radix).

### 1.2 Lista de tarefas

```
<p class="sr-only" aria-live="polite" id="entries-live"></p>      ← anúncios do passo (§1.6)
<div class="flex flex-wrap items-baseline justify-between gap-2">
  <h3 class="font-display text-lg font-bold">Tarefas <span class="text-muted-foreground tabular-nums">(2)</span></h3>
  <p class="text-sm text-muted-foreground tabular-nums">Até 4 pontos por participante</p>
</div>
<ol class="flex flex-col gap-4"> <li> EntryItem </li> … </ol>
<Button variant="outline" leftIcon="fa-plus" class="self-start">Adicionar método de pontuar</Button>
```

- "Até N pontos por participante" soma as tarefas não diárias + uma vez cada diária; com alguma
  diária, acrescentar "(+ tarefas diárias)". É só informativo.
- A ordem da `<ol>` é a ordem pública e do preview.

### 1.3 Item de tarefa (`<fieldset>`)

```html
<li id="entry-{key}">
<fieldset class="rounded-lg border border-border bg-surface shadow-sm"
          aria-describedby="entry-{key}-summary">
  <!-- Cabeçalho -->
  <div class="flex flex-wrap items-center gap-3 border-b border-border px-4 py-3">
    <span aria-hidden="true" class="grid size-10 shrink-0 place-items-center rounded-md bg-muted text-lg">
      <i class="fa-solid fa-arrow-up-right-from-square"></i>
    </span>
    <legend class="float-left min-w-0 flex-1 font-display text-base font-bold">
      <span class="text-muted-foreground tabular-nums">1.</span> Visitar página
      <span class="block truncate font-sans text-sm font-normal text-muted-foreground" id="entry-{key}-summary">Visite nosso site · 3 pontos · Diária</span>
    </legend>
    <div class="ml-auto flex items-center gap-1" role="group" aria-label="Ações da tarefa 1">
      <Button variant="ghost" size="icon" aria-label="Mover “Visite nosso site” para cima"><i class="fa-solid fa-arrow-up"></i></Button>
      <Button variant="ghost" size="icon" aria-label="Mover “Visite nosso site” para baixo"><i class="fa-solid fa-arrow-down"></i></Button>
      <Button variant="ghost" size="sm" class="text-danger hover:bg-danger-subtle" leftIcon="fa-trash"
              aria-label="Remover “Visite nosso site”">Remover</Button>
    </div>
  </div>
  <!-- Campos -->
  <div class="flex flex-col gap-5 p-4 @lg/step:p-5"> … </div>
</fieldset>
</li>
```

> `float-left` no `<legend>` é o truque padrão para posicioná-lo dentro de um contêiner flex sem o
> encaixe na borda do `fieldset`. Alternativa equivalente: `<legend class="sr-only">` + um título
> visual `aria-hidden`, como já é feito no passo Configurações.

**Campos** (componentes `Input`/`Checkbox` de `ui/`, com `Field` = label + hint + erro):

| Campo | Componente e classes | Rótulo (pt) | Hint / descrição | Regras |
|---|---|---|---|---|
| Rótulo (`title`) | `Input`, `maxLength=300` | Rótulo | "Texto que o participante vê no botão da tarefa." | Pré-preenchido com o `defaultLabel` da ação ("Visite nosso site"). Obrigatório |
| Pontos (`entries`) | `Input type="number" min=1 step=1 inputMode="numeric" class="tabular-nums"` | Pontos | "Quantos pontos o participante ganha ao cumprir." | Padrão 1. ≥ 1 |
| URL (`targetUrl`) | `Input type="url" inputMode="url" autoComplete="url" class="font-mono"` com `leftAddon` ícone `fa-link` | URL da página | "Abre em nova aba quando o participante tocar na tarefa." | Só VisitPage. http/https absoluta. Placeholder `https://seusite.com.br` |
| Diária (`daily`) | `Checkbox` variante `card` | Diária | "Pode ser feita uma vez por dia." | — |
| Obrigatória (`mandatory`) | `Checkbox` variante `card` | Obrigatória | "O participante precisa cumprir esta antes das outras. Fica liberada desde o início." | Ao marcar: "Liberar após" vira 0 e fica desabilitado |
| Liberar após (`unlockAfterPoints`) | `Input type="number" min=0 step=1 class="tabular-nums"`, `rightAddon` texto "pontos" | Liberar após | "0 = liberada desde o início." | ≥ 0. Desabilitado (nativo) quando Obrigatória |

Layout dos campos:

```
<div class="grid gap-5 @md/step:grid-cols-[minmax(0,1fr)_9rem]"> Rótulo | Pontos </div>
URL (linha inteira)
<div class="grid gap-3 @md/step:grid-cols-2"> Diária | Obrigatória </div>   ← checkbox card
<div class="@md/step:max-w-60"> Liberar após </div>
```

Ícones nos checkbox card (à esquerda do texto, `aria-hidden`): Diária `fa-rotate`, Obrigatória
`fa-asterisk`.

**"Liberar após" desabilitado por Obrigatória**: o input recebe `disabled` e o hint troca para
"Tarefas obrigatórias ficam liberadas desde o início." (ícone `fa-lock`, `text-muted-foreground`).
O hint continua ligado por `aria-describedby`. O motivo também está na descrição do checkbox
Obrigatória, que é o controle imediatamente anterior, por isso o `disabled` nativo é aceitável aqui.
Ao desmarcar Obrigatória, o input volta a 0 habilitado (não restaura valor antigo).

### 1.4 Subir, Descer e Remover

| Botão | Componente | Comportamento | Acessibilidade |
|---|---|---|---|
| Subir | `ghost size="icon"` (`size-11`), `fa-arrow-up` | Troca com o item anterior | `aria-label="Mover “{rótulo}” para cima"`. No 1º item: `aria-disabled="true"` (não `disabled`), sem ação |
| Descer | idem, `fa-arrow-down` | Troca com o próximo | `aria-label="Mover “{rótulo}” para baixo"`. No último: `aria-disabled="true"` |
| Remover | `ghost size="sm"`, `text-danger hover:bg-danger-subtle`, `fa-trash` + texto "Remover" | Não salva: remove na hora. Já salva (`entryId`): abre `ConfirmModal` | `aria-label="Remover “{rótulo}”"`. Separado de Subir/Descer por `gap-1` + `ml-1` (destrutivo no fim do grupo) |

- **Por que `aria-disabled` em Subir/Descer**: depois de subir até o topo, o foco continua no mesmo
  botão. Com `disabled` nativo o foco se perderia para o `body`. Classes:
  `aria-disabled:opacity-50 aria-disabled:cursor-default` (o ícone é o único conteúdo e o nome está
  no `aria-label`). **Sem** `pointer-events-none`: o handler ignora o clique, e o botão continua
  focável.
- **Foco após mover**: segue o item (o mesmo botão no item na nova posição).
- **Foco após remover**: vai para o `<legend>`/título do próximo item; se era o último, para o
  anterior; se a lista ficou vazia, para o botão "Adicionar método de pontuar" do estado vazio.
- **ConfirmModal (tarefa salva)**: título "Remover tarefa?"; descrição "“{rótulo}” sai da página da
  campanha. Os pontos que os participantes já ganharam com ela continuam valendo."; botões
  "Cancelar" (`outline`, foco inicial) e "Remover" (`danger`).
- Mobile (< `@md/step`): o grupo de ações quebra para uma linha própria, alinhado à direita
  (`flex-wrap` no cabeçalho). "Remover" mantém o texto visível.

### 1.5 Validação e avisos inline

Todos ficam logo abaixo do campo, com ícone + texto, `id="{campo}-{key}-error|warning"` ligado por
`aria-describedby` (concatenado com o hint). Erros aparecem no `blur` do campo e ao tentar avançar ou
publicar; avisos aparecem assim que a condição existe.

| Caso | Tipo | Visual | Texto (pt) | ARIA |
|---|---|---|---|---|
| Rótulo vazio | Erro (bloqueia publicar) | `text-sm text-danger`, `fa-circle-exclamation`; input `border-danger` | "Informe o rótulo da tarefa." | `aria-invalid="true"` |
| URL inválida | Erro | idem | "Informe uma URL completa, começando com http:// ou https://." | `aria-invalid="true"` |
| Pontos < 1 | Erro | idem | "Os pontos precisam ser 1 ou mais." | `aria-invalid="true"` |
| Liberar após < 0 | Erro | idem | "Use 0 ou mais. 0 libera desde o início." | `aria-invalid="true"` |
| Desbloqueio inalcançável | **Aviso (não bloqueia)** | `flex gap-2 rounded-md bg-warning-subtle px-3 py-2 text-sm text-foreground`, ícone `fa-triangle-exclamation text-warning` | "Esta tarefa nunca será liberada: as outras tarefas somam só {N} pontos." | **Sem** `aria-invalid`; só `aria-describedby` no input "Liberar após" |

- **Cálculo do aviso** (contrato): `unlockAfterPoints` > soma de `entries` das demais tarefas.
  Recomendação a confirmar com o produto: se alguma das demais for diária, o desbloqueio é
  alcançável com o tempo; nesse caso, não mostrar o aviso.
- O fieldset com erro ganha `border-danger` e, no cabeçalho, um `Badge danger` "Com erros"
  (`fa-circle-exclamation`). O passo na lista de passos recebe o status `error` (§5).
- Ao clicar "Próximo" com erro no passo: **não bloqueia** a navegação (só a publicação bloqueia,
  contrato §1), mas mostra um `Alert warning` no topo do passo: "Há tarefas com problemas. Corrija
  antes de publicar." com links âncora para cada campo com erro.

### 1.6 Anúncios (`aria-live="polite"` do passo)

| Evento | Texto anunciado |
|---|---|
| Tarefa adicionada | "Tarefa “Visite nosso site” adicionada na posição 2." (foco vai para o campo Rótulo) |
| Movida | "“Visite nosso site” movida para a posição 1 de 3." |
| Removida | "Tarefa “Visite nosso site” removida." |

---

## 2. Modal "Escolher ação" (`EntryActionPicker`)

> **Redesenho colorido (substitui esta §2).** O picker foi redesenhado para usar a **cor de marca**
> de cada plataforma no bloco do ícone, com **busca** no topo e o estado "Em breve" marcado por um
> **cadeado** discreto. A especificação visual atual, a decisão "só o bloco do ícone colorido" e o
> mapa `key`→token de cor estão em [`entry-picker-redesign.md`](./entry-picker-redesign.md); os
> tokens `--color-platform-*` em [`theme.css`](./theme.css) e a exceção de hex em
> [`tokens.md`](./tokens.md) §2.5. O texto abaixo é a versão anterior (comportamento, estados e
> acessibilidade continuam valendo; muda a estética).

Arquivo alvo: `Components/EntryActionPicker/index.tsx`, sobre o `Modal` (Radix Dialog). Catálogo:
`entryActionCatalog.ts` (data-model §4).

### 2.1 Estrutura

| Parte | Especificação |
|---|---|
| Modal | `size="lg"` (`max-w-2xl`). Título "Escolher ação". Descrição: "Escolha o que o participante vai fazer para ganhar pontos. Por enquanto, só “Visitar página” está disponível; as outras ações chegam em breve." |
| Corpo | `flex flex-col gap-6`. Uma `<section aria-labelledby="cat-{id}">` por categoria, nesta ordem: Redes sociais, Engajamento, Compras, Outros |
| Título da categoria | `<h3 id="cat-{id}" class="mb-3 flex items-center gap-2 font-sans text-sm font-semibold uppercase tracking-wide text-muted-foreground">` + ícone + nome + contagem `tabular-nums` ("Redes sociais · 31") |
| Grade | `<ul class="grid grid-cols-2 gap-2 sm:grid-cols-3">` (`role="list"`) |
| Item | `<button type="button">` dentro de `<li>` (ver 2.2) |
| Footer | Só "Cancelar" (`outline`). A escolha acontece no clique do item |

Ícones das categorias: Redes sociais `fa-share-nodes`, Engajamento `fa-hand-pointer`, Compras
`fa-cart-shopping`, Outros `fa-shapes`.

### 2.2 Item da grade

```html
<!-- Disponível -->
<button type="button" class="flex min-h-16 w-full items-center gap-3 rounded-md border-2 border-foreground bg-surface p-3 text-left
        shadow-pop-sm transition-colors duration-150 hover:bg-primary-subtle focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-ring">
  <span aria-hidden="true" class="grid size-10 shrink-0 place-items-center rounded-md bg-accent text-lg text-accent-foreground"><i class="fa-solid fa-arrow-up-right-from-square"></i></span>
  <span class="min-w-0 text-sm font-semibold">Visitar página</span>
</button>

<!-- Em breve -->
<button type="button" aria-disabled="true" aria-describedby="picker-soon-note"
        class="flex min-h-16 w-full items-center gap-3 rounded-md border border-border bg-muted p-3 text-left cursor-default focus-visible:outline-2 …">
  <span aria-hidden="true" class="grid size-10 shrink-0 place-items-center rounded-md bg-surface text-lg text-muted-foreground"><i class="fa-brands fa-instagram"></i></span>
  <span class="flex min-w-0 flex-col gap-1">
    <span class="text-sm font-semibold text-muted-foreground">Instagram</span>
    <Badge variant="neutral" icon="fa-clock" class="self-start">Em breve</Badge>
  </span>
</button>
<p id="picker-soon-note" class="sr-only">Esta ação ainda não está disponível.</p>
```

- Disponível vs. em breve se distinguem por **borda dupla + sombra pop + selo "Em breve" em texto**,
  não só pela cor. Contraste: `muted-foreground` sobre `muted` = 6,30:1 (AA), sem `opacity` no texto.
- Item "Em breve": continua focável (`aria-disabled`), o clique não faz nada e não fecha o modal. O
  nome acessível fica "Instagram, Em breve" (o selo está dentro do botão).
- Dentro de cada categoria, os itens disponíveis vêm primeiro; o resto em ordem alfabética do nome
  traduzido.
- **Foco inicial** (`initialFocus`): no item "Visitar página" (o único disponível), com
  `scrollIntoView({ block: 'center' })`. Assim, no celular, o usuário não precisa rolar 30 itens de
  redes sociais.
- Escolher: fecha o modal, adiciona o item no fim da lista, foca o campo Rótulo do item novo e
  anuncia (§1.6). O retorno de foco padrão do Radix é sobrescrito nesse caso
  (`onCloseAutoFocus` → `preventDefault`).
- Teclado: `Tab` percorre os itens na ordem visual (grade simples, sem roving tabindex — são
  ~49 itens, mas o foco inicial já está no disponível). `Esc` fecha.

### 2.3 Comportamento no celular (< `sm`, 640 px)

- O modal vira **tela cheia**: `inset-0 max-w-none h-dvh max-h-dvh rounded-none p-0 translate-y-0
  top-0` (nova variante `size="full"` do `Modal`, ver §4.4, reutilizada aqui só abaixo de `sm`:
  `size={isMobile ? 'full' : 'lg'}`).
- Cabeçalho fixo: `sticky top-0 z-10 flex items-center gap-2 border-b border-border bg-surface px-4 py-3`
  com o título e o X (`size-11`, `aria-label="Fechar"`). Corpo com `overflow-y-auto px-4 py-4`.
- Grade de 2 colunas (≈ 165 px por item a 375 px). Nomes longos quebram linha (sem `truncate`).
- Sem footer: o X e o `Esc`/gesto de voltar fecham.

### 2.4 Catálogo: nomes e ícones sugeridos (pt-BR)

A categoria canônica é a do `data-model.md` §3; para 26–45 ("Redes sociais / Outros") a sugestão
abaixo vale até o `entryActionCatalog.ts` decidir. `fa-brands` quando a marca existe no FA 6.6;
senão um `fa-solid` genérico.

| Categoria | Ações (ícone) |
|---|---|
| Redes sociais | Instagram (`fa-brands fa-instagram`), Facebook (`fa-facebook`), YouTube (`fa-youtube`), TikTok (`fa-tiktok`), X (`fa-x-twitter`), Pinterest (`fa-pinterest`), Threads (`fa-threads`), Twitch (`fa-twitch`), LinkedIn (`fa-linkedin`), Telegram (`fa-telegram`), Discord (`fa-discord`), Bluesky (`fa-bluesky`), Kick (`fa-solid fa-tv`), Reddit (`fa-reddit`), Spotify (`fa-spotify`), SoundCloud (`fa-soundcloud`), Tumblr (`fa-tumblr`), Medium (`fa-medium`), Snapchat (`fa-snapchat`), Vimeo (`fa-vimeo-v`), Bandcamp (`fa-bandcamp`), Substack (`fa-solid fa-newspaper`), Podcast (`fa-solid fa-podcast`), Patreon (`fa-patreon`), Steam (`fa-steam`), Goodreads (`fa-goodreads`) |
| Engajamento | **Visitar página** (`fa-solid fa-arrow-up-right-from-square`, disponível), Indicar amigos (`fa-user-plus`), Assinar newsletter (`fa-envelope-open-text`), Enviar arquivo (`fa-cloud-arrow-up`), Campo bônus no formulário (`fa-pen-to-square`), Código secreto (`fa-key`), Comentar no blog (`fa-comment`), Baixar o app (`fa-mobile-screen-button`), Deixar avaliação (`fa-star-half-stroke`), Responder pesquisa (`fa-square-poll-vertical`), Adicionar à agenda (`fa-calendar-plus`) |
| Compras | Compra na Shopify (`fa-brands fa-shopify`), Compra na WooCommerce (`fa-solid fa-bag-shopping`), Compra manual (`fa-receipt`) |
| Outros | Crie a sua (`fa-wand-magic-sparkles`), Carteira de cripto (`fa-wallet`), Bônus de fidelidade (`fa-medal`), Etsy (`fa-brands fa-etsy`), eBay (`fa-ebay`), Eventbrite (`fa-solid fa-ticket`), RSS (`fa-rss`), Financiamento coletivo (`fa-hand-holding-dollar`), Product Hunt (`fa-brands fa-product-hunt`) |

`defaultLabel` de Visitar página: "Visite nosso site".

---

## 3. `EntryMethodCard` (participante)

Arquivo alvo: `Components/EntryMethodCard/index.tsx` (substitui §18.3 de components.md). Novas
props: `state: 'available' | 'done' | 'doneToday' | 'locked' | 'waitingMandatory' | 'closed'`,
`pointsToUnlock?: number`, `joined: boolean`, `mode: 'live' | 'preview'`, `loading?: boolean`,
`onComplete?`, `onJoinFirst?`.

### 3.1 Anatomia (mobile-first, uma coluna)

```html
<li>
<article aria-labelledby="em-{id}-title" class="flex flex-col gap-3 rounded-lg border border-border bg-surface p-4 shadow-sm">
  <div class="flex items-start gap-3">
    <span aria-hidden="true" class="grid size-11 shrink-0 place-items-center rounded-md bg-muted text-xl">
      <i class="fa-solid fa-arrow-up-right-from-square"></i>
    </span>
    <div class="flex min-w-0 flex-1 flex-col gap-1.5">
      <h3 id="em-{id}-title" class="font-sans text-base font-semibold break-words">Visite nosso site</h3>
      <div class="flex flex-wrap gap-1.5">   <!-- selos, só se houver -->
        <Badge variant="primary" icon="fa-asterisk">Obrigatória</Badge>
        <Badge variant="info" icon="fa-rotate">Diária</Badge>
      </div>
    </div>
    <Badge variant="points" class="shrink-0">+3 pontos</Badge>
  </div>
  <button … class="… w-full min-h-12" aria-describedby="em-{id}-status">…</button>
  <p id="em-{id}-status" class="flex items-center gap-2 text-sm">…texto de apoio…</p>  <!-- só se houver -->
</article>
</li>
```

- Selo de pontos: `Badge points` "+1 ponto" / "+N pontos" (plural i18n), `tabular-nums`.
- Selo **Obrigatória**: `Badge primary` + `fa-asterisk`. Selo **Diária**: `Badge info` + `fa-rotate`.
- Tarefa obrigatória ainda não cumprida (`available`): o card ganha destaque
  `border-2 border-primary` e o texto de apoio "Comece por esta tarefa." (`fa-arrow-right`,
  `text-primary`). Destaque por borda mais espessa **e** texto, não só cor.
- Botão: largura total, `min-h-12` (48 px), `text-base font-semibold`, `rounded-md`.
- Texto de apoio: `text-sm`; ícone `aria-hidden`; ligado ao botão por `aria-describedby`.

### 3.2 Os 6 estados

| Estado | Card | Botão (texto, ícone, classes) | Interação | Texto de apoio (ícone) |
|---|---|---|---|---|
| `available` | `bg-surface border-border` (obrigatória: `border-2 border-primary`) | "Visitar página", `rightIcon fa-arrow-up-right-from-square`, Button `accent` + `border-2 border-foreground shadow-pop-sm` | Ativo. Abre `targetUrl` em nova aba **no próprio clique** e credita | — (obrigatória: "Comece por esta tarefa.") |
| `done` | `bg-success-subtle border-success/30` | "Concluída", `leftIcon fa-circle-check`, `bg-surface text-success border border-success/40` | `aria-disabled="true"`, sem ação | — |
| `doneToday` | `bg-success-subtle border-success/30` | "Concluída hoje", `fa-circle-check`, mesmas classes de `done` | `aria-disabled="true"` | "Disponível de novo amanhã" (`fa-clock`, `text-muted-foreground`) |
| `locked` | `bg-surface border-border` | "Visitar página", `leftIcon fa-lock`, `bg-muted text-muted-foreground border border-border` | `aria-disabled="true"` | "Faltam {N} pontos para liberar" / "Falta 1 ponto para liberar" (`fa-lock`, `text-foreground font-semibold`) + barra (abaixo) |
| `waitingMandatory` | `bg-surface border-border` | "Visitar página", `leftIcon fa-lock`, classes de `locked` | `aria-disabled="true"` | "Conclua as tarefas obrigatórias primeiro" (`fa-list-check`) |
| `closed` | `bg-surface border-border` | "Visitar página", `leftIcon fa-flag-checkered`, classes de `locked` | `aria-disabled="true"` | "Campanha encerrada" (`fa-flag-checkered`) |

Regras transversais:

- **`aria-disabled`, não `disabled`**: o botão segue focável e o leitor lê "Visitar página,
  indisponível, Faltam 3 pontos para liberar". Classes: `aria-disabled:cursor-default
  aria-disabled:shadow-none`, sem `opacity` no texto (contraste `muted-foreground`/`muted` = 6,30:1;
  `success`/`surface` = 6,16:1). O handler ignora o clique quando `aria-disabled`.
- **Barra de progresso do `locked`**: `mt-1 h-1.5 w-full overflow-hidden rounded-full bg-muted`
  com preenchimento `h-full rounded-full bg-primary` em `width: {total/unlock}%`; `aria-hidden`
  (o texto já diz quanto falta).
- **Nome acessível do botão ativo**: texto visível "Visitar página" + `<span class="sr-only">:
  Visite nosso site, +3 pontos (abre em nova aba)</span>`. Começa pelo texto visível (WCAG 2.5.3).
- **Visitante não inscrito** (`joined=false`, estado calculado `available`): o botão fica com o
  visual `available`, mas sem o ícone de nova aba, e o texto de apoio é "Inscreva-se para ganhar
  pontos" (`fa-user-plus`, `text-muted-foreground`). O clique não abre a URL: chama `onJoinFirst`,
  que rola até o formulário de inscrição e foca o primeiro campo. A dica também é anunciada pela
  região `aria-live` da página.
- **Carregando** (crédito em andamento, depois de abrir a aba): `aria-busy="true"`, Spinner `sm` no
  lugar do ícone, rótulo "Registrando…", largura mantida.
- **Sucesso**: o card troca para `done`/`doneToday`; o selo "+N pontos" faz
  `motion-safe:animate-pop-in`; a região `aria-live="polite"` da página anuncia "+3 pontos! Você tem
  8 pontos." O foco **fica** no botão (agora `aria-disabled`, "Concluída").
- **Erro do servidor** (`code`): toast `error` com `entryMethod.errors.<code>`; o card volta ao
  estado anterior.

### 3.3 Versão preview (`mode="preview"`)

- Mesmo visual dos estados (o preview mostra `available`, ou `locked` quando o desbloqueio > 0,
  conforme T046), mas **inerte**: sem `onClick`, sem `href`, sem chamadas.
- A inércia vem do contêiner do preview (`inert`, §4.3); o card em si não precisa de
  `aria-disabled`. Visualmente não muda nada (o organizador precisa ver a página como ela será).
- O selo de pontos e os selos Obrigatória/Diária refletem o formulário em tempo real.

---

## 4. Preview (`CampaignPreview`)

Arquivo alvo: `Components/CampaignPreview/index.tsx`. Renderiza o `CampaignPageView` com
`mode="preview"`.

### 4.1 Requisito crítico: o `CampaignPageView` não pode usar breakpoints de viewport

Dentro da moldura de 375 px, num monitor de 1440 px, `sm:`/`md:`/`lg:` **são verdadeiros**: o
preview mostraria o layout de desktop. Por isso:

- a raiz do `CampaignPageView` tem `@container/page`;
- toda responsividade interna usa variantes de container (`@sm/page:`, `@md/page:`), nunca `sm:`,
  `md:`, `lg:`;
- nada de `fixed`, `min-h-dvh`, `h-screen` ou `sticky` dentro do `CampaignPageView` (o header e o
  skip link ficam na `PublicCampaignPage`, fora dele). **Exceção desde a feature 012**: a barra do
  celular ([`campaign-page-layout.md` §6.8](./campaign-page-layout.md#68-barra-fixa-do-celular)) é
  `sticky bottom-0` (nunca `fixed`) e gruda no fundo da tela do preview, que é o contêiner com
  rolagem. Nenhum outro `sticky` é permitido.

~~Com a coluna única `max-w-xl` (§6), quase não há variação.~~ Desde a feature 012 a página tem as
faixas `compact` / `split` pela largura do `@container/page` ([`campaign-page-layout.md`
§3](./campaign-page-layout.md#3-faixas-pela-largura-do-contêiner)); o preview (343 px de contêiner)
fica sempre na `compact` e mostra as tarefas como linhas de visitante (§8 daquele documento).

### 4.2 Layout do construtor (≥ 1280 px, `xl`)

Largura útil a 1280 px: 1280 − 256 (sidebar) − 64 (padding `lg:px-8`) = **960 px**. Três colunas
de tamanho natural (passos 16 rem + preview 400 px) deixariam ~250 px para o formulário. Solução:

| Faixa | Grid | Passos | Formulário | Preview |
|---|---|---|---|---|
| `xl` (1280–1535) | `xl:grid-cols-[11rem_minmax(0,1fr)_19rem] xl:gap-6` | 176 px, rótulos em até 2 linhas | ≈ 430 px (container queries, §1) | moldura de 304 px: conteúdo de **375 px lógicos** renderizado com `zoom: 0.75` |
| `2xl` (≥ 1536) | `2xl:grid-cols-[13rem_minmax(0,1fr)_25rem] 2xl:gap-8` | 208 px | ≈ 560 px | moldura de 400 px, `zoom: 1` |
| `lg` (1024–1279) | `lg:grid-cols-[16rem_1fr]` (como hoje) | vertical | — | botão "Ver preview" |
| < `lg` | uma coluna, passos em abas horizontais | — | — | botão "Ver preview" |

- O `zoom` é aplicado ao **conteúdo** dentro da tela da moldura (não à moldura), então o layout
  continua sendo calculado a 375 px; só a renderização é reduzida. `zoom` é suportado nos três
  motores (Firefox 126+). Classe: `xl:[zoom:0.75] 2xl:[zoom:1]`.
- **Decisão para aprovação**: reduzir o preview a 75% entre 1280 e 1535 px. Alternativa sem `zoom`:
  preview a 100% e formulário de ~330 px nessa faixa (pior para preencher).

### 4.3 Moldura de celular (coluna `xl`)

```html
<aside class="hidden xl:block" aria-labelledby="preview-title">
  <div class="sticky top-24 flex flex-col gap-3">
    <div class="flex items-center justify-between gap-2">
      <h2 id="preview-title" class="flex items-center gap-2 font-sans text-sm font-semibold">
        <i class="fa-solid fa-mobile-screen text-muted-foreground" aria-hidden="true"></i> Preview
      </h2>
      <Badge variant="neutral" icon="fa-eye">Somente visualização</Badge>
    </div>
    <!-- moldura -->
    <div class="rounded-[2.25rem] border-[10px] border-secondary bg-secondary shadow-lg 2xl:border-[12px] 2xl:rounded-[2.75rem]">
      <div class="mx-auto mb-1.5 h-1.5 w-16 rounded-full bg-secondary-hover" aria-hidden="true"></div>  <!-- alto-falante -->
      <div role="region" aria-label="Preview da página da campanha" aria-describedby="preview-note"
           tabindex="0"
           class="h-[min(48rem,calc(100dvh-11rem))] w-[281px] overflow-y-auto overscroll-contain rounded-[1.5rem] bg-background 2xl:w-[375px]
                  focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-ring-inverse">
        <div inert class="w-[375px] xl:[zoom:0.75] 2xl:[zoom:1]" style="--color-primary: … (tema da campanha)">
          <CampaignPageView mode="preview" … />
        </div>
      </div>
    </div>
    <p id="preview-note" class="text-xs text-muted-foreground">Atualiza enquanto você edita. Nada é salvo nem registrado aqui.</p>
  </div>
</aside>
```

- `sticky top-24` (abaixo da top bar de 64 px). A altura da tela acompanha o viewport e rola por
  dentro (`overscroll-contain` para não rolar a página junto).
- A **região** é focável (`tabindex="0"`) para rolar pelo teclado (mesma regra da Table §8); o
  conteúdo é `inert` (nenhum controle interno recebe foco ou clique). O anel usa `ring-inverse` por
  estar sobre a moldura `secondary`.
- `inert` também tira o conteúdo da árvore de acessibilidade. Isso é intencional: o preview é um
  apoio visual; o equivalente textual completo está no passo "Revisar e publicar". O
  `aria-describedby` deixa isso claro: acrescentar ao `#preview-note` um `sr-only` "O resumo em
  texto está no passo Revisar e publicar."
- Tema: o contêiner interno recebe as mesmas variáveis de tema da página pública (tokens.md §1.1).
- Atualização: a cada render, sem debounce visível (SC-003 ≤ 1 s). Sem animação de troca.
- Campos vazios mostram placeholders discretos no preview: título vazio → "Título da campanha"
  (`text-muted-foreground`); sem tarefas → o cartão vazio "As tarefas aparecem aqui."

### 4.4 Abaixo de 1280 px: botão "Ver preview" e modal tela cheia

**Botão.** O rodapé do passo (Anterior / Próximo) vira uma barra fixa abaixo de `xl`:

```
<div class="sticky bottom-0 z-20 -mx-4 flex flex-wrap items-center gap-2 border-t border-border bg-surface/95 px-4 py-3 backdrop-blur-sm
            sm:mx-0 sm:rounded-b-lg xl:static xl:border-t xl:bg-transparent">
  <Button variant="outline" leftIcon="fa-mobile-screen" class="xl:hidden" aria-haspopup="dialog">Ver preview</Button>
  <div class="ml-auto flex gap-2"> Anterior (outline) · Próximo (secondary) </div>
</div>
```

- Abaixo de `sm`, o rótulo pode encurtar para "Preview" visualmente, mas o nome acessível continua
  "Ver preview" (`<span class="sr-only">Ver </span>Preview`).
- Respeitar `env(safe-area-inset-bottom)` no padding inferior (`pb-[max(0.75rem,env(safe-area-inset-bottom))]`).

**Modal** (`Modal size="full"`, nova variante; mudança em `Components/ui/Modal.tsx`):

| Parte | Classes |
|---|---|
| `Content` `full` | `fixed inset-0 z-50 flex h-dvh max-h-dvh w-full max-w-none translate-y-0 flex-col rounded-none bg-background p-0 motion-safe:data-[state=open]:animate-fade-in` |
| Cabeçalho | `flex items-center gap-3 border-b border-border bg-surface px-4 py-3`: `Title` "Preview" (`font-display text-lg font-bold`), `Description` "Assim os participantes veem a página." (`text-sm text-muted-foreground`), e à direita Button `outline` `leftIcon fa-xmark` "Fechar" (texto visível, não só X) |
| Corpo | `flex-1 overflow-y-auto`. < `sm`: o `CampaignPageView` ocupa a tela inteira (o aparelho já é um celular, sem moldura). ≥ `sm`: fundo `bg-muted`, moldura de 375 px centralizada (`mx-auto my-6`, mesma moldura do §4.3, `zoom:1`, altura `calc(100dvh-8rem)`) |
| Conteúdo | `inert`, como no §4.3, com a mesma região `aria-label="Preview da página da campanha"` |

- `Esc` e "Fechar" fecham; o foco volta ao botão "Ver preview" (Radix). Ao fechar, a posição de
  rolagem do formulário é preservada (o modal não desmonta o formulário).
- O modal não tem footer nem ações: é só visualização.

---

## 5. Passos do construtor e selo "Opcional"

`TABS = ['basic','entries','prizes','login','appearance','settings','review']`, sobre as Tabs
"etapas" (components.md §12 e §21).

| # | Passo (pt) | Ícone | Selo | Status |
|---|---|---|---|---|
| 1 | Informações básicas | `fa-circle-info` | — | `complete` com título; `error` em Revisar sem título |
| 2 | Métodos de pontuar | `fa-list-check` | contagem `Badge neutral` (ex.: 2) | `complete` com ≥ 1 tarefa válida; `error` se houver tarefa inválida |
| 3 | Prêmios | `fa-trophy` | contagem | como hoje (sorteio sem prêmio = `error` em Revisar) |
| 4 | Login | `fa-right-to-bracket` | **Opcional** | nunca `error` |
| 5 | Aparência | `fa-paintbrush` | **Opcional** | nunca `error` |
| 6 | Configurações | `fa-gear` | **Opcional** | nunca `error` |
| 7 | Revisar e publicar | `fa-clipboard-check` | — | — |

**Selo "Opcional"**: `Badge neutral` sem ícone, texto "Opcional", `text-xs`.

- Vertical (`lg`+): o rótulo vira `flex min-w-0 flex-col items-start gap-1`, com o selo **abaixo**
  do nome (cabe nas colunas de 11 rem e 13 rem). Rótulos quebram linha, sem `truncate`.
- Horizontal (< `lg`): selo à direita do nome, na mesma linha (`inline-flex gap-2`).
- O selo é texto visível dentro da aba, então entra no nome acessível ("Login, Opcional"). Não usar
  `aria-hidden` nele (diferente do selo de contagem, que já tem `sr-only` próprio).
- Status `complete`/`error` continuam com `fa-check` / `fa-circle-exclamation` + `sr-only`
  ("concluída", "com erros").
- No topo de cada passo opcional, uma linha `text-sm text-muted-foreground` com `fa-circle-info`:
  "Passo opcional. Se pular, valem os padrões." (Login: "…padrão: nome e e-mail obrigatórios, sem
  verificação de e-mail.")
- "Próximo" nunca é bloqueado por passos opcionais nem por erros (§1.5).

**Revisar e publicar** (resumo de tarefas): `<ol class="mt-2 divide-y divide-border">` com cada
tarefa em `flex flex-wrap items-center gap-2 py-2`: rótulo (`font-semibold`), "3 pontos"
(`tabular-nums`) e os selos Diária/Obrigatória/"Libera com 5 pontos" (`Badge neutral fa-lock`).
Pendência sem tarefa: link "Adicione pelo menos um método de pontuar" que leva ao passo 2.

---

## 6. Página pública (`CampaignPageView`, `/c/:slug`)

> **Substituído** por [`campaign-page-layout.md`](./campaign-page-layout.md) (feature 012,
> implementada em 09/12/2026): duas colunas a partir de 56rem de contêiner, hero com contador,
> cartões de tarefa e de prêmio compactos, ganhadores no lugar do ranking na campanha encerrada e
> barra fixa no celular. O texto abaixo é só histórico; o `WidgetPage` continua com o cartão
> `comfortable`.

Coluna única, centralizada, em **todas** as larguras.

```
<header class="mx-auto flex h-16 w-full max-w-xl items-center justify-between gap-4 px-4">   (PublicCampaignPage)
<main id="main" tabindex="-1" class="mx-auto w-full max-w-xl px-4 pb-16">
  <p class="sr-only" aria-live="polite">{anúncios}</p>
  <div class="@container/page flex flex-col gap-8">  ← CampaignPageView
     1. hero · 2. status/contador · 3. inscrição ou progresso · 4. Tarefas · 5. prêmios · 6. ranking · 7. termos
  </div>
</main>
```

| # | Seção | Especificação |
|---|---|---|
| 1 | Hero | `<section aria-labelledby="campaign-title">` como hoje (imagem, scrim `overlay`, `rounded-xl border-2 border-foreground shadow-pop`), `min-h-72 @sm/page:min-h-80`, `p-5 @sm/page:p-6`. `h1` `font-display text-3xl font-extrabold @sm/page:text-4xl` (sem `text-5xl`: a coluna tem 576 px). Descrição `text-base`, `max-w-prose` |
| 2 | Status e contador | Card `rounded-lg border border-border bg-surface p-5 shadow-sm`: `CountdownTimer` (§18.1) + "N participantes" (`tabular-nums`). Encerrada: "Campanha encerrada" com `fa-flag-checkered` |
| 3a | Inscrição (não inscrito) | Card `border-2 border-foreground shadow-pop p-5` com o formulário (§18.4), `id="join"`; o primeiro campo é o alvo do `onJoinFirst` |
| 3b | Progresso (inscrito) | Card `border-2 border-foreground shadow-pop`: "Você tem" + **N pontos** (`font-display text-4xl font-extrabold tabular-nums`), dica "Cumpra mais tarefas para ganhar pontos.", e o bloco de indicação (como hoje). Título "Você está participando!" com `tabindex="-1"` |
| 4 | **Tarefas** | `<section aria-labelledby="tasks-title">`: `h2` "Tarefas" (`font-display text-2xl font-bold`) + "Cumpra tarefas para ganhar pontos." (`text-sm text-muted-foreground`). Se houver obrigatória pendente: `Alert info` "Comece pelas tarefas obrigatórias." `<ul class="mt-4 flex flex-col gap-3">` de `EntryMethodCard`. Vazio: "Nenhuma tarefa por enquanto." |
| 5 | Prêmios | `h2` "Prêmios"; `<ul class="flex flex-col gap-5">` de `PrizeCard` (uma coluna; o bilhete tem altura de imagem fixa, §18.2) |
| 6 | Ranking | `h2` "Ranking" (só nos tipos com ranking); `<ol>` de linhas `flex min-h-11 items-center gap-3`, posição `tabular-nums`, participante atual com `bg-accent-subtle` + texto "(você)" |
| 7 | Termos | `<section aria-labelledby="terms-title">` com `h2` `text-lg`; texto longo em `<details>` ("Ler regulamento"), `summary` com `min-h-11` |

- Largura mínima: sem rolagem horizontal a 320 px. Nenhuma largura fixa maior que a coluna; URLs e
  rótulos longos com `break-words`.
- Todos os alvos ≥ 44 px (os botões de tarefa têm 48 px).
- O vídeo do YouTube, se houver, fica dentro do hero ou logo após (decisão do dev: após o hero, antes
  do status), `aspect-video`.
- `WidgetPage` não muda de layout por esta spec (só herda o novo `EntryMethodCard`).

### 6.1 Atalho do olho (lista de campanhas)

Link (`<a>`, não botão) com Button `ghost size="icon"`, `fa-eye`, `target="_blank" rel="noopener
noreferrer"`, `aria-label="Abrir página pública de {título} (abre em nova aba)"` e `title` igual.

---

## 7. Checklist de acessibilidade (WCAG 2.1 AA)

| Requisito | Onde |
|---|---|
| Alvos ≥ 44 × 44 px (2.5.5 recomendado, 2.5.8 AA) | Todos os botões (`min-h-11`, `size-11`); botões de tarefa `min-h-12`; itens do catálogo `min-h-16` |
| Foco visível (2.4.7) | Anel `ring` padrão; `ring-inverse` sobre a moldura `secondary` |
| Ordem e retorno de foco (2.4.3) | §1.4 (mover/remover), §2.2 (escolher ação), §4.4 (modal preview) |
| `aria-live` (4.1.3) | Passo: adicionada/movida/removida (§1.6). Página: "+N pontos! Você tem X pontos.", "Inscreva-se para ganhar pontos" |
| `aria-describedby` | Hints e erros dos campos; aviso de desbloqueio; texto de apoio dos cartões; nota "Em breve" do catálogo; nota do preview |
| `aria-disabled` | Itens "Em breve"; Subir/Descer nas pontas; botões de tarefa indisponíveis |
| `aria-invalid` | Só erros (não no aviso de desbloqueio) |
| Não depender só de cor (1.4.1) | Estados com texto + ícone de forma distinta; disponível vs. em breve com borda/sombra + selo; obrigatória com borda 2 px + selo + texto |
| Contraste (1.4.3 / 1.4.11) | Pares usados já validados em tokens.md §4 (sem `opacity` em texto informativo) |
| Rótulo no nome (2.5.3) | Botão de tarefa começa por "Visitar página" |
| Nova aba avisada (3.2.5 boa prática) | `sr-only` "(abre em nova aba)" no botão de tarefa e no olho |
| Movimento (2.3.3) | Só `motion-safe:` |
| Reflow (1.4.10) | Página a 320 px sem rolagem horizontal; container queries no construtor |

## 8. Decisões que precisam de aprovação

1. **`zoom: 0.75` no preview entre 1280 e 1535 px** (§4.2), para caber 3 colunas com a sidebar.
2. **`CampaignPageView` só com container queries** (§4.1). Sem isso, o preview não é fiel.
3. **Nova variante `Modal size="full"`** (§4.4), reutilizada pelo catálogo no celular (§2.3).
4. **Botões de tarefa indisponíveis com `aria-disabled`** (focáveis) em vez de `disabled` (§3.2).
5. **Foco inicial do catálogo em "Visitar página"** (§2.2).
6. Ocultar o aviso de desbloqueio inalcançável quando alguma outra tarefa for diária (§1.5) —
   regra a confirmar com o produto.

---

## 9. Ações de link (feature 008, D1)

> Feature `specs/008-simple-entry-methods` (T003). Fonte funcional: `spec.md` (mapa de
> complexidade, FR-002, FR-008, FR-011), `contracts/frontend-ui.md` e `data-model.md` §1. Cores e
> ícones: [`entry-picker-redesign.md`](./entry-picker-redesign.md) §4 e o catálogo
> `frontend/src/Services/entryActionCatalog.ts` (fonte dos ícones; a tabela antiga do §2.4 fica só
> como histórico). Cartões de resposta (tipos 6, 7, 8, 22 e 49): [`components.md` §27–§28](./components.md#27-cartão-público-das-ações-com-resposta-feature-008-d2).
> **Status: aguardando o gate T007.**

Esta feature libera **40 ações** além de Visitar página: as **35 de link** (nível 1, sistema de
honra, mesmo mecanismo de Visitar página) e as **5 de resposta** (nível 2). Para cada uma, o
`react-developer` precisa de três coisas novas: o **texto do botão** (`ctaKey`), o **ícone** e o
**par de cor do bloco do ícone**. Este capítulo é a fonte das três.

### 9.1 Regras do texto do botão (CTA)

- **Chave i18n**: `entryActions.<key>.cta`, nos três idiomas (pt, en, es). `ctaKey` no catálogo =
  `entryActions.<key>.cta`.
- **Verbo de ação no infinitivo** (padrão de botão no pt e no es; no en, a forma base), curto:
  até **30 caracteres** em todos os idiomas. Nada de "Clique aqui", nada de ponto final.
- **Nome da plataforma no texto** quando o verbo sozinho é genérico ("Seguir no Instagram",
  "Seguir no Spotify"). Pode faltar quando o verbo já é próprio da plataforma ("Inscrever-se no
  canal", "Entrar na comunidade"): o nome da plataforma continua no ícone **e** no nome acessível
  (ver §9.4).
- O CTA é o **texto visível do botão** do cartão no estado `available` e também nos estados
  bloqueados (`locked`, `waitingMandatory`, `closed`) e no "inscreva-se primeiro". Nos estados
  `done`/`doneToday` o botão continua "Concluída"/"Concluída hoje" (§3.2). Ele substitui o nome da
  ação, que era o texto do botão até a feature 007.
- O **rótulo da tarefa** (`title`, escrito pelo organizador, padrão `defaultLabel`) continua sendo o
  título do cartão. CTA e rótulo não se repetem: o rótulo diz o que é ("Siga-nos no Instagram"),
  o CTA diz o que o botão faz ("Seguir no Instagram").
- O botão tem `whitespace-nowrap` (Button base). Com 30 caracteres em `text-base font-semibold`,
  o maior CTA ("Añadir a la lista de deseados", 29) ocupa ≈ 245 px; o botão do cartão a 320 px de
  viewport tem ≈ 256 px. Por segurança, o botão do cartão usa `whitespace-normal text-balance`
  (quebra em 2 linhas em vez de estourar), mantendo `min-h-12`.

### 9.2 Tabela das 41 ações disponíveis (Visitar página + 40 novas)

Ícone = o do catálogo (`fa-brands` para marcas, `fa-solid` para o resto). Tile = par de cor do
bloco do ícone, aplicado via `style` (`background: var(<cor>)`, `color: var(<ink>)`), igual ao
seletor. Abreviações: `P:<k>` = `--color-platform-<k>` / `--color-platform-<k>-ink`;
`accent` = `--color-accent` / `--color-accent-foreground`; `secondary` = `--color-secondary` /
`--color-secondary-foreground`.

**Nível 1: link (35 novas + Visitar página)**

| Tipo | `key` | CTA pt | CTA en | CTA es | Ícone | Tile | Placeholder do link |
|---|---|---|---|---|---|---|---|
| 1 | `visitPage` (já existia) | Visitar página | Visit page | Visitar página | `faArrowUpRightFromSquare` | `accent` | `https://seusite.com.br` |
| 2 | `instagramFollow` | Seguir no Instagram | Follow on Instagram | Seguir en Instagram | `faInstagram` | `P:instagram` | `https://instagram.com/seuperfil` |
| 9 | `facebook` | Curtir no Facebook | Like on Facebook | Dar me gusta en Facebook | `faFacebook` | `P:facebook` | `https://facebook.com/suapagina` |
| 10 | `youtube` | Inscrever-se no canal | Subscribe to the channel | Suscribirse al canal | `faYoutube` | `P:youtube` | `https://youtube.com/@seucanal` |
| 11 | `tiktok` | Seguir no TikTok | Follow on TikTok | Seguir en TikTok | `faTiktok` | `P:tiktok` | `https://tiktok.com/@seuperfil` |
| 12 | `x` | Seguir no X | Follow on X | Seguir en X | `faXTwitter` | `P:x` | `https://x.com/seuperfil` |
| 13 | `pinterest` | Seguir no Pinterest | Follow on Pinterest | Seguir en Pinterest | `faPinterest` | `P:pinterest` | `https://pinterest.com/seuperfil` |
| 17 | `threads` | Seguir no Threads | Follow on Threads | Seguir en Threads | `faThreads` | `P:threads` | `https://threads.net/@seuperfil` |
| 18 | `twitch` | Seguir na Twitch | Follow on Twitch | Seguir en Twitch | `faTwitch` | `P:twitch` | `https://twitch.tv/seucanal` |
| 19 | `linkedin` | Seguir no LinkedIn | Follow on LinkedIn | Seguir en LinkedIn | `faLinkedin` | `P:linkedin` | `https://linkedin.com/company/suaempresa` |
| 20 | `telegram` | Entrar no Telegram | Join on Telegram | Unirse en Telegram | `faTelegram` | `P:telegram` | `https://t.me/seucanal` |
| 21 | `blogComment` | Comentar no blog | Comment on the blog | Comentar en el blog | `faCommentDots` | `accent` | `https://seublog.com.br/post` |
| 23 | `discord` | Entrar no Discord | Join on Discord | Unirse en Discord | `faDiscord` | `P:discord` | `https://discord.gg/convite` |
| 24 | `downloadApp` | Baixar o app | Download the app | Descargar la app | `faMobileScreenButton` | `accent` | `https://apps.apple.com/…` |
| 25 | `leaveReview` | Avaliar | Leave a review | Dejar una reseña | `faStar` | `accent` | `https://g.page/r/…/review` |
| 26 | `bluesky` | Seguir no Bluesky | Follow on Bluesky | Seguir en Bluesky | `faBluesky` | `P:bluesky` | `https://bsky.app/profile/seuperfil` |
| 27 | `kick` | Seguir na Kick | Follow on Kick | Seguir en Kick | `faVideo` | `P:kick` | `https://kick.com/seucanal` |
| 28 | `reddit` | Entrar na comunidade | Join the community | Unirse a la comunidad | `faReddit` | `P:reddit` | `https://reddit.com/r/suacomunidade` |
| 29 | `spotify` | Seguir no Spotify | Follow on Spotify | Seguir en Spotify | `faSpotify` | `P:spotify` | `https://open.spotify.com/artist/…` |
| 30 | `soundcloud` | Seguir no SoundCloud | Follow on SoundCloud | Seguir en SoundCloud | `faSoundcloud` | `P:soundcloud` | `https://soundcloud.com/seuperfil` |
| 31 | `tumblr` | Seguir no Tumblr | Follow on Tumblr | Seguir en Tumblr | `faTumblr` | `P:tumblr` | `https://seublog.tumblr.com` |
| 32 | `medium` | Seguir no Medium | Follow on Medium | Seguir en Medium | `faMedium` | `P:medium` | `https://medium.com/@seuperfil` |
| 33 | `etsy` | Visitar a loja | Visit the shop | Visitar la tienda | `faEtsy` | `P:etsy` | `https://etsy.com/shop/sualoja` |
| 34 | `eventbrite` | Inscrever-se no evento | Register for the event | Inscribirse en el evento | `faTicket` | `P:eventbrite` | `https://eventbrite.com/e/…` |
| 35 | `rss` | Assinar o feed | Subscribe to the feed | Suscribirse al feed | `faRss` | `P:rss` | `https://seusite.com.br/feed` |
| 36 | `patreon` | Apoiar no Patreon | Support on Patreon | Apoyar en Patreon | `faPatreon` | `P:patreon` | `https://patreon.com/seuperfil` |
| 37 | `steam` | Adicionar à lista de desejos | Add to wishlist | Añadir a la lista de deseados | `faSteam` | `P:steam` | `https://store.steampowered.com/app/…` |
| 38 | `snapchat` | Seguir no Snapchat | Follow on Snapchat | Seguir en Snapchat | `faSnapchat` | `P:snapchat` | `https://snapchat.com/add/seuperfil` |
| 39 | `ebay` | Visitar a loja | Visit the store | Visitar la tienda | `faEbay` | `P:ebay` | `https://ebay.com/str/sualoja` |
| 40 | `podcast` | Ouvir o podcast | Listen to the podcast | Escuchar el podcast | `faPodcast` | `P:podcast` | `https://seupodcast.com.br` |
| 41 | `bandcamp` | Seguir no Bandcamp | Follow on Bandcamp | Seguir en Bandcamp | `faBandcamp` | `P:bandcamp` | `https://seuperfil.bandcamp.com` |
| 42 | `substack` | Assinar no Substack | Subscribe on Substack | Suscribirse en Substack | `faNewspaper` | `P:substack` | `https://seuperfil.substack.com` |
| 43 | `crowdfunding` | Apoiar o projeto | Back the project | Apoyar el proyecto | `faHandHoldingDollar` | `secondary` | `https://catarse.me/seuprojeto` |
| 44 | `productHunt` | Votar no Product Hunt | Upvote on Product Hunt | Votar en Product Hunt | `faProductHunt` | `P:producthunt` | `https://producthunt.com/posts/…` |
| 45 | `vimeo` | Seguir no Vimeo | Follow on Vimeo | Seguir en Vimeo | `faVimeoV` | `P:vimeo` | `https://vimeo.com/seuperfil` |
| 48 | `goodreads` | Seguir no Goodreads | Follow on Goodreads | Seguir en Goodreads | `faGoodreads` | `P:goodreads` | `https://goodreads.com/author/show/…` |

**Nível 2: resposta do participante (5 novas)**

O CTA destas é o texto do botão **fora do formulário** (participante não inscrito, tarefa bloqueada
ou encerrada). Com a tarefa `available` e o participante inscrito, o cartão mostra o formulário e o
botão de envio próprio (coluna "Botão no formulário"), especificado em
[`components.md` §27](./components.md#27-cartão-público-das-ações-com-resposta-feature-008-d2).

| Tipo | `key` | `kind` | CTA pt | CTA en | CTA es | Botão no formulário (pt / en / es) | Ícone | Tile |
|---|---|---|---|---|---|---|---|---|
| 6 | `createYourOwn` | `custom` | Fiz | I did it | Lo hice | (é o próprio CTA: "Fiz") | `faWandMagicSparkles` | `secondary` |
| 7 | `bonusFormField` | `question` | Responder | Answer | Responder | Enviar / Send / Enviar | `faListCheck` | `accent` |
| 8 | `secretCode` | `secretCode` | Enviar código | Submit code | Enviar código | Enviar / Send / Enviar | `faKey` | `accent` |
| 22 | `cryptoWallet` | `wallet` | Informar carteira | Add wallet | Agregar billetera | Enviar / Send / Enviar | `faWallet` | `secondary` |
| 49 | `addToCalendar` | `calendar` | Adicionar à agenda | Add to calendar | Agregar al calendario | (abre o menu de agenda) | `faCalendarPlus` | `accent` |

Contagem: 35 (link) + 5 (resposta) = **40 novas**; com Visitar página, **41 disponíveis**
(`ENABLED_TYPES`). Os níveis 3 e 4 (tipos 3, 4, 5, 14, 15, 16, 46, 47) continuam "Em breve" e **não**
ganham CTA nesta feature.

> **Feature 009.** As 6 ações do nível 3 (3, 4, 5, 16, 46, 47) foram liberadas: CTA, ícone e tile em
> [`components.md` §31.1](./components.md#311-catálogo-ícone-tile-e-cta); construtor no §10. Só 14 e 15
> continuam “Em breve”.

> **Observação sobre `kick`.** O catálogo usa `faVideo` (o FA 6 não tem a marca Kick), com a cor
> `--color-platform-kick`. O §2.4 antigo sugeria `fa-tv`: vale o catálogo.

### 9.3 Cartão público das ações de link

Mesma anatomia e os mesmos 6 estados do §3 (com as classes do tema em
[`components.md` §21](./components.md#21-padrões-públicos-página-da-campanha-widget-preview)).
Mudam três coisas:

1. **Bloco do ícone na cor da plataforma.** O tile do cartão (`size-11 rounded-md text-xl`) passa de
   `bg-surface-2 text-accent` para o par da tabela §9.2, aplicado via `style`, com o aro hairline do
   seletor: `ring-1 ring-inset ring-foreground/10`. Decorativo (`aria-hidden`).
   - **No tom escuro** (`data-tone="dark"`), as marcas quase pretas (TikTok, X, Threads, Medium,
     Steam) ficam com ≈ 1:1 contra `surface` `#1c1330`. Isso é aceitável porque o tile é
     decorativo (o glifo branco continua ≥ 17:1 sobre a cor dele, e o nome da tarefa está em texto),
     e o aro `ring-foreground/10` vira um contorno claro que desenha a borda do tile. Nos tons
     claros, o mesmo aro desenha a borda de Snapchat e Kick (≈ 1,1–1,4:1 contra o branco).
   - Estados `done`/`doneToday`: o tile volta a `bg-surface text-success` com `fa-circle-check`
     (como hoje). A cor de marca não aparece no cartão concluído; o sinal de "feito" é o verde + o
     ícone + o texto "Concluída".
2. **Botão com o CTA** (§9.1). As classes do botão **não mudam**: continua `accent`
   (`bg-accent text-accent-foreground`, 10,44:1 nos dois tons). **A cor da plataforma nunca vai no
   botão**: branco sobre várias marcas não fecha 4,5:1 (Bluesky 3,62, Reddit 3,44, SoundCloud 3,21,
   Etsy 3,13) e o texto do botão precisa de AA.
3. **Nome acessível** do botão ativo: CTA visível + `sr-only` com a plataforma quando o CTA não a
   cita, o rótulo, os pontos e o aviso de nova aba. Começa pelo texto visível (WCAG 2.5.3):

   ```html
   <button …>Inscrever-se no canal<span class="sr-only"> (YouTube): Inscreva-se no nosso canal do YouTube, +3 pontos (abre em nova aba)</span>
     <i class="fa-solid fa-arrow-up-right-from-square" aria-hidden="true"></i></button>
   ```

   A plataforma entre parênteses só entra quando o CTA não tem o nome dela (`youtube`, `reddit`,
   `etsy`, `ebay`, `eventbrite`, `rss`, `podcast`, `crowdfunding`, `blogComment`, `downloadApp`,
   `leaveReview`); usa `entryActions.<key>.name`.

**Tarefa de link sem URL** (seed antigo, ex.: Instagram criado antes desta feature): não aparece na
página pública nem no widget. No preview do construtor aparece com o cartão normal (o erro está no
formulário ao lado).

### 9.4 Construtor: campo de link das ações de nível 1

Igual ao campo URL de Visitar página (§1.3), com duas trocas:

| Item | Visitar página | Demais ações de link |
|---|---|---|
| Rótulo | URL da página | **Link** |
| Hint | Abre em nova aba quando o participante tocar na tarefa. | Abre em nova aba quando o participante tocar em “{{cta}}”. |
| Placeholder | `https://seusite.com.br` | coluna "Placeholder do link" da §9.2 (chave `entryActions.<key>.urlPlaceholder`; o mesmo texto nos 3 idiomas, só muda "seuperfil"/"yourprofile"/"tuperfil") |
| Erros | `urlRequired`, `urlInvalid`, `urlTooLong` | os mesmos; `urlRequired` vira "Informe o link." (chave nova `linkRequired`) |

O resumo da tarefa recolhida mostra o link (host + caminho, `truncate`), como Visitar página hoje.
Sem link: "Link não informado" (`summaryNoLink`) com `fa-circle-exclamation text-danger`.

### 9.5 Modal "Escolher ação"

O seletor colorido já está pronto ([`entry-picker-redesign.md`](./entry-picker-redesign.md)). Com
41 ações disponíveis, mudam só:

- **Descrição do modal**: "Escolha o que o participante vai fazer para ganhar pontos. As ações
  marcadas com “Em breve” ainda não estão disponíveis."
- **Foco inicial**: o primeiro item disponível da primeira categoria (Redes sociais → Instagram),
  não mais Visitar página. A busca continua opcional.
- O mosaico fica quase todo com cards elevados (disponíveis); os 8 "Em breve" mantêm cadeado,
  card sem elevação e selo.

## 10. Nível 3: construtor (feature 009, D2)

> Feature `specs/009-level3-entry-methods` (T004). Fonte: `spec.md` US6 e edge cases,
> `contracts/frontend-ui.md` §"Construtor", `contracts/api.md` §1 e `data-model.md`. Mockup:
> [`mockups/survey-editor.html`](./mockups/survey-editor.html). Cartões públicos:
> [`components.md` §31](./components.md#31-cartões-públicos-do-nível-3-feature-009-d1); moderação:
> [`components.md` §32](./components.md#32-envios-e-moderação-na-tela-de-participantes-feature-009-d3).
> Sem token novo. **Status: aguardando o gate T010.**

As 6 ações deixam de ter o selo "Em breve" (47 disponíveis, só Shopify e WooCommerce continuam). O
item de tarefa segue o §1.3 e o components.md §28: linhas **Rótulo | Pontos** e **Diária |
Obrigatória | Liberar após**; a linha de URL é trocada pelos campos do `kind`. Validação local
espelha o servidor (`entryMethodValidation.ts`), com o padrão do §1.5 (erro no `blur` e ao avançar
ou publicar, `aria-invalid` + `aria-describedby`, fieldset com "Com erros").

### 10.1 Campos por ação

| Tipo / `kind` | Campo (`prop`) | Componente | Rótulo (pt) | Hint (pt) | Regras / erro (pt) |
|---|---|---|---|---|---|
| 3 `referral` | Pontos (`entries`) | o de sempre | **Pontos por indicação** (troca o rótulo) | "Quantos pontos o participante ganha a cada amigo que se inscrever pelo link dele." | ≥ 1 |
| 3 `referral` | Limite (`referralLimit`) | `Input type="number" min=1 max=1000 inputMode="numeric" tabular-nums` + `rightAddon` "indicações", placeholder "Sem limite", `@md/step:max-w-72` | Limite de indicações (opcional) | "Quantas indicações de cada participante valem pontos (1 a 1000). Vazio = sem limite." | Fora de 1–1000: "Use um número de 1 a 1000, ou deixe vazio." Vazio → `null` |
| 3 `referral` | (nota) | `bg-surface-2` `fa-circle-info` | — | "Os pontos entram sozinhos quando um amigo se inscreve pelo link do participante. Cada campanha pode ter só uma tarefa de indicação." | — |
| 4 `newsletter` | Consentimento (`entryLabel`) | `Textarea rows={2} maxLength={300}` + contador `{n}/300` | Texto de consentimento * | "O participante marca uma caixa com este texto. Guardamos o texto que cada um aceitou." | Obrigatório: "Escreva o texto de consentimento." Placeholder "Ex.: Quero receber novidades da Loja X por e-mail." |
| 4 `newsletter` | (nota) | `bg-surface-2` `fa-file-csv` | — | "Só participantes com e-mail podem assinar. A lista sai em “Exportar newsletter (CSV)”, na tela de participantes." | — |
| 5 `upload` | O que enviar (`instructions`) | `Textarea rows={3} maxLength={500}` + contador | O que enviar * | "Aparece no cartão, acima do campo de arquivo. Aceitamos JPG, PNG, WEBP, GIF e PDF até 10 MB." | Obrigatório: "Diga o que o participante deve enviar." Placeholder "Ex.: Envie uma foto sua com o produto." |
| 5 e 16 | (nota) | `bg-surface-2` `fa-user-check` | — | "Você aprova ou recusa cada envio em Participantes › Envios. Os pontos entram só na aprovação." ("Participantes › Envios" é link para `/campaigns/{id}/participants?tab=envios` quando a campanha já existe) | — |
| 16 `purchase` | Instruções (`instructions`) | `Textarea rows={2} maxLength={500}` | Instruções (opcional) | "Aparece no cartão como “Como comprovar”. Sem instruções, o cartão mostra só o campo do comprovante." | Placeholder "Ex.: Envie a foto da nota fiscal ou o print do pedido." |
| 16 `purchase` | Rótulo do pedido (`entryLabel`) | `Input maxLength={300}` | Rótulo do número do pedido (opcional) | "Preencha para mostrar um campo de número do pedido (o participante pode deixar vazio). Vazio = sem esse campo." | Placeholder "Ex.: Número do pedido" |
| 46 `survey` | Introdução (`instructions`) | `Textarea rows={2} maxLength={500}` + contador | Introdução (opcional) | "Aparece no cartão, acima das perguntas." | — |
| 46 `survey` | Perguntas (`survey.questions`) | editor do §10.3 | Perguntas | "Até 10 perguntas." | §10.4 |
| 47 `loyalty` | Mínimo (`minPreviousCampaigns`) | `Input type="number" min=1 max=10 inputMode="numeric" tabular-nums` + `rightAddon` "campanhas" (1: "campanha"), padrão **1**, `@md/step:max-w-72` | Mínimo de campanhas anteriores | "De 1 a 10. Contamos as suas outras campanhas em que o e-mail do participante aparece. Ele não vê quais nem quantas." | Fora de 1–10 ou vazio: "Use um número de 1 a 10." |

Ordem dos campos = ordem da tabela, entre Rótulo/Pontos e Diária/Obrigatória.

### 10.2 Diária desabilitada (indicação, newsletter, fidelidade)

Para os tipos 3, 4 e 47 o checkbox card **Diária** fica `disabled` (nativo) e muda de aparência e
de texto, no mesmo padrão do "Liberar após" desabilitado do §1.3:

```
flex min-h-11 cursor-default items-start gap-3 rounded-md border border-dashed border-border bg-surface-2 p-3
```

- Título com `fa-lock` no lugar de `fa-rotate`; descrição (ligada por `aria-describedby`):
  - 3: "Indicações valem uma vez por amigo: esta tarefa não pode ser diária."
  - 4: "A assinatura vale uma vez só: esta tarefa não pode ser diária."
  - 47: "O bônus vale uma vez só: esta tarefa não pode ser diária."
- Texto em contraste normal (`text-sm` + `muted-foreground` na descrição, ≥ 7:1 sobre
  `surface-2`); só o quadrado do checkbox fica apagado (navegador). O motivo é lido no fluxo normal,
  mesmo sem foco no checkbox.
- Ao trocar a ação de uma tarefa já marcada como diária (não acontece hoje, mas o estado pode vir
  de um seed): o valor vira `false` e o passo anuncia "Esta ação não pode ser diária. A opção foi
  desmarcada.".

### 10.3 Editor de pesquisa

Dentro do item de tarefa, abaixo da Introdução:

```html
<section aria-labelledby="sv-{key}-qh" class="flex flex-col gap-3">
  <div class="flex flex-wrap items-baseline justify-between gap-2">
    <h4 id="sv-{key}-qh" class="font-display text-base font-bold">Perguntas <span class="tabular-nums text-muted-foreground">(3 de 10)</span></h4>
    <p class="text-sm text-muted-foreground">Até 10 perguntas.</p>
  </div>
  <ol class="flex flex-col gap-4">
    <li><fieldset class="min-w-0 rounded-lg border border-border bg-surface-2 p-3 @md/step:p-4">   ← com erro: border-2 border-danger
      <div class="mb-3 flex flex-wrap items-center gap-2">
        <legend class="float-left min-w-0 flex-1 whitespace-nowrap font-sans text-base font-semibold">Pergunta 1</legend>
        <div class="ml-auto flex items-center gap-1" role="group" aria-label="Ações da pergunta 1">
          [Subir: ghost icon size-11, aria-label "Mover pergunta 1 para cima"]
          [Descer: idem]
          [Remover: ghost sm text-danger, fa-trash + "Remover", aria-label "Remover pergunta 1", ml-1]
        </div>
      </div>
      Texto da pergunta * (Input maxLength 300)
      Tipo de resposta (fieldset + 3 rádios em cartão)
      Obrigatória (checkbox card, sem ícone)
      [Opções (só escolha)]
    </fieldset></li>
  </ol>
  <Button variant="outline" leftIcon="fa-plus" class="self-start">Adicionar pergunta</Button>
</section>
```

| Parte | Especificação |
|---|---|
| Texto da pergunta | `Input maxLength={300}`, rótulo "Texto da pergunta" + `*` com `sr-only` "(obrigatório)", placeholder "Ex.: Onde você nos conheceu?" |
| Tipo de resposta | `fieldset` + `legend` "Tipo de resposta"; 3 rádios nativos em cartão (`min-h-11 rounded-md border border-input bg-background px-3`; marcado: `border-2 border-primary bg-primary-subtle`; foco `has-[:focus-visible]`). Ícones `aria-hidden`: Texto livre `fa-font`, Escolha única `fa-circle-dot`, Múltipla escolha `fa-square-check`. Grid `@md/step:grid-cols-3` (empilhado abaixo). Setas trocam |
| Texto livre | sem opções; nota `bg-surface-2` `fa-font`: "O participante escreve a resposta, até 300 caracteres." |
| Obrigatória | checkbox card "Obrigatória" / "O participante precisa responder para enviar." Padrão: **marcada** na pergunta nova |
| Opções (escolha) | `fieldset` + `legend` "Opções" + dica "De 2 a 10 opções, até 100 caracteres cada." `<ol>` de linhas `flex flex-wrap items-center gap-2`: marcador `fa-regular fa-circle` (única) / `fa-square` (múltipla) `aria-hidden`; `<label class="sr-only">Opção 1 da pergunta 2</label>`; `Input maxLength={100}` `min-w-40 flex-1 basis-40`; grupo Subir/Descer/Remover (só ícone, `size-11`, `aria-label` "Mover opção 1 para cima"/"…para baixo"/"Remover opção 1"). Abaixo de ≈ 340 px de largura útil o grupo de botões quebra para a linha de baixo, alinhado à direita (`ml-auto`), e o campo fica com a largura toda |
| Adicionar opção | Button `outline sm` `fa-plus` "Adicionar opção" abaixo da lista |

**Pergunta nova** ("Adicionar pergunta"): tipo **Escolha única**, obrigatória, 2 opções vazias, `id`
gerado (`q` + 6 caracteres `[a-z0-9]`, único na pesquisa; opções `o` + 6). Uma pesquisa nova
(tarefa recém-adicionada) já começa com **1 pergunta** assim.

**Limites**:
- 10 perguntas: "Adicionar pergunta" fica `aria-disabled` (continua focável) e a dica ao lado do
  título troca para "Máximo de 10 perguntas." (`aria-describedby` no botão).
- 10 opções: idem com "Adicionar opção" e "Máximo de 10 opções.".
- 2 opções: os "Remover opção" ficam `aria-disabled` com `aria-describedby` na dica, que ganha a
  frase "Com 2 opções, nenhuma pode ser removida.".
- 1 pergunta: "Remover pergunta" **continua ativo** (o organizador pode recomeçar); a pesquisa vazia
  mostra o erro do §10.4 e o estado vazio "Nenhuma pergunta ainda." com o botão "Adicionar
  pergunta".

### 10.4 Validação (espelha `CampaignEntryValidator`)

| Caso | Onde | Texto (pt) |
|---|---|---|
| Nenhuma pergunta | abaixo do título "Perguntas" (`role` normal; ligado ao botão "Adicionar pergunta") | "Inclua pelo menos 1 pergunta." |
| Texto da pergunta vazio | no campo | "Escreva a pergunta." |
| Escolha com menos de 2 opções | abaixo da lista de opções | "Inclua pelo menos 2 opções." |
| Opção vazia | abaixo da linha (`basis-full pl-6`), no `aria-describedby` do campo | "Escreva a opção ou remova-a." |
| Opções repetidas (mesmo texto, sem diferenciar maiúsculas) | abaixo da segunda | "Esta opção já existe nesta pergunta." (recomendação de UX; o servidor só exige `id` únicos) |
| Consentimento vazio (4) | no campo | "Escreva o texto de consentimento." |
| O que enviar vazio (5) | no campo | "Diga o que o participante deve enviar." |
| Limite fora de 1–1000 (3) | no campo | "Use um número de 1 a 1000, ou deixe vazio." |
| Mínimo fora de 1–10 (47) | no campo | "Use um número de 1 a 10." |
| Segunda indicação (servidor `DUPLICATE_REFERRAL_ENTRY`) | `Alert danger` do passo | "A campanha já tem uma tarefa de indicação." (o seletor já evita, §10.7) |

A pergunta com erro ganha `border-2 border-danger`; o fieldset da tarefa ganha "Com erros" (§1.5).

### 10.5 Trocar o tipo

- Escolha → Texto livre: as opções **somem da tela, mas ficam guardadas no estado do formulário**
  até salvar (voltar para escolha as restaura). No salvamento, pergunta `text` vai com
  `options: []`. O passo anuncia "Opções ocultas: perguntas de texto livre não têm opções.".
- Texto livre → Escolha: aparecem as opções guardadas ou, sem elas, 2 vazias.
- Única ↔ Múltipla: só troca o marcador; opções mantidas.

### 10.6 Teclado, foco e anúncios (região `aria-live="polite"` do passo, §1.6)

| Ação | Foco depois | Anúncio |
|---|---|---|
| Adicionar pergunta | campo "Texto da pergunta" da nova | "Pergunta 3 adicionada." |
| Adicionar opção | campo da nova opção | "Opção 3 adicionada." |
| Subir / Descer | **o mesmo botão**, no item na nova posição; no topo/fim ele fica `aria-disabled` (sem perder o foco, como §1.4) | "Pergunta movida para a posição 1 de 3." / "Opção movida para a posição 2 de 3." |
| Remover pergunta | "Texto da pergunta" da próxima (ou da anterior; sem nenhuma, "Adicionar pergunta") | "Pergunta removida." |
| Remover opção | campo da próxima opção (ou da anterior) | "Opção removida." |

- Números e nomes acessíveis ("Pergunta 2", "Mover opção 1 para cima", "Opção 1 da pergunta 2") são
  **recalculados** a cada mudança. O `id` interno não muda.
- Remover pergunta **não** pede confirmação (nada é salvo antes de "Salvar"/"Publicar"). Se a
  tarefa já tem respostas, a nota abaixo do título "Perguntas" avisa: "Mudanças valem para novas
  respostas. As respostas antigas continuam com o texto da época." (edge case da spec; mostrar só
  quando a tarefa salva tem `entryId`).

### 10.7 Seletor "Escolher ação"

- As 6 ações ficam com o card disponível (§2.2 do entry-picker-redesign): tiles do components.md
  §31.1.
- **Indicar amigos já adicionada**: o item fica no estado "Em breve" do entry-picker-redesign §2.3,
  trocando o cadeado do canto do tile por `fa-check` e o selo por Badge `neutral` `fa-circle-check`
  **"Já adicionada"**; `aria-disabled="true"` + `aria-describedby` com o `sr-only` "A campanha já
  tem uma tarefa de indicação.". Ao remover a tarefa de indicação, o item volta a disponível.
- Descrição do modal: "Escolha o que o participante vai fazer para ganhar pontos. As ações marcadas
  com “Em breve” ainda não estão disponíveis." (não muda). Contagem: 47 disponíveis, 2 "Em breve".

### 10.8 Resumo da tarefa recolhida (components.md §28.3)

"{rótulo} · {pontos} · {extra}"; a indicação usa "{N} pontos por indicação" no lugar de "{N}
pontos".

| Tipo | Extra (pt) | Sem o dado obrigatório (erro, `fa-circle-exclamation text-danger`) |
|---|---|---|
| 3 | "Sem limite" / "Até {N} indicações" (1: "Até 1 indicação") | — |
| 4 | início do texto de consentimento (o `truncate` corta) | "Texto de consentimento não informado" |
| 5 | início do "O que enviar" | "O que enviar não informado" |
| 16 | "Comprovante" / "Comprovante com número do pedido" (quando há rótulo) | — |
| 46 | "1 pergunta" / "{N} perguntas" | "Nenhuma pergunta" (também quando há pergunta com erro: "{N} perguntas, com erros") |
| 47 | "Quem participou de 1 campanha" / "Quem participou de {N} campanhas" | — |

O passo **Revisar e publicar** usa o mesmo extra.

### 10.9 Textos (pt) do construtor (`campaignBuilder.entries.*`)

| Chave | Texto |
|---|---|
| `fields.pointsPerReferral` / `pointsPerReferralHint` | Pontos por indicação / Quantos pontos o participante ganha a cada amigo que se inscrever pelo link dele. |
| `fields.referralLimit` / `referralLimitHint` / `referralLimitPlaceholder` / `referralLimitAddon` | Limite de indicações (opcional) / Quantas indicações de cada participante valem pontos (1 a 1000). Vazio = sem limite. / Sem limite / indicações |
| `fields.referralNote` | Os pontos entram sozinhos quando um amigo se inscreve pelo link do participante. Cada campanha pode ter só uma tarefa de indicação. |
| `fields.consentText` / `consentTextHint` / `consentTextPlaceholder` | Texto de consentimento / O participante marca uma caixa com este texto. Guardamos o texto que cada um aceitou. / Ex.: Quero receber novidades da Loja X por e-mail. |
| `fields.newsletterNote` | Só participantes com e-mail podem assinar. A lista sai em “Exportar newsletter (CSV)”, na tela de participantes. |
| `fields.uploadWhat` / `uploadWhatHint` / `uploadWhatPlaceholder` | O que enviar / Aparece no cartão, acima do campo de arquivo. Aceitamos JPG, PNG, WEBP, GIF e PDF até 10 MB. / Ex.: Envie uma foto sua com o produto. |
| `fields.moderationNote` | Você aprova ou recusa cada envio em Participantes › Envios. Os pontos entram só na aprovação. |
| `fields.purchaseInstructions` / `purchaseInstructionsHint` / `purchaseInstructionsPlaceholder` | Instruções (opcional) / Aparece no cartão como “Como comprovar”. Sem instruções, o cartão mostra só o campo do comprovante. / Ex.: Envie a foto da nota fiscal ou o print do pedido. |
| `fields.orderLabel` / `orderLabelHint` / `orderLabelPlaceholder` | Rótulo do número do pedido (opcional) / Preencha para mostrar um campo de número do pedido (o participante pode deixar vazio). Vazio = sem esse campo. / Ex.: Número do pedido |
| `fields.surveyIntro` / `surveyIntroHint` | Introdução (opcional) / Aparece no cartão, acima das perguntas. |
| `fields.minPreviousCampaigns` / `minPreviousCampaignsHint` | Mínimo de campanhas anteriores / De 1 a 10. Contamos as suas outras campanhas em que o e-mail do participante aparece. Ele não vê quais nem quantas. |
| `fields.minPreviousCampaignsAddon_one` / `_other` | campanha / campanhas |
| `fields.dailyLocked.referral` / `newsletter` / `loyalty` | Indicações valem uma vez por amigo: esta tarefa não pode ser diária. / A assinatura vale uma vez só: esta tarefa não pode ser diária. / O bônus vale uma vez só: esta tarefa não pode ser diária. |
| `fields.dailyUnset` | Esta ação não pode ser diária. A opção foi desmarcada. |
| `survey.questionsTitle` / `questionsCount` | Perguntas / ({{count}} de 10) |
| `survey.max10Hint` / `maxQuestions` / `maxOptions` | Até 10 perguntas. / Máximo de 10 perguntas. / Máximo de 10 opções. |
| `survey.question` / `questionActions` | Pergunta {{n}} / Ações da pergunta {{n}} |
| `survey.questionText` / `questionTextPlaceholder` | Texto da pergunta / Ex.: Onde você nos conheceu? |
| `survey.kind` / `kindText` / `kindSingle` / `kindMultiple` | Tipo de resposta / Texto livre / Escolha única / Múltipla escolha |
| `survey.textNote` | O participante escreve a resposta, até 300 caracteres. |
| `survey.required` / `requiredHint` | Obrigatória / O participante precisa responder para enviar. |
| `survey.options` / `optionsHint` / `optionsMinNote` | Opções / De 2 a 10 opções, até 100 caracteres cada. / Com 2 opções, nenhuma pode ser removida. |
| `survey.optionLabel` | Opção {{n}} da pergunta {{q}} |
| `survey.addQuestion` / `addOption` | Adicionar pergunta / Adicionar opção |
| `survey.moveQuestionUp` / `moveQuestionDown` / `removeQuestion` | Mover pergunta {{n}} para cima / Mover pergunta {{n}} para baixo / Remover pergunta {{n}} |
| `survey.moveOptionUp` / `moveOptionDown` / `removeOption` | Mover opção {{n}} para cima / Mover opção {{n}} para baixo / Remover opção {{n}} |
| `survey.empty` | Nenhuma pergunta ainda. |
| `survey.editedNote` | Mudanças valem para novas respostas. As respostas antigas continuam com o texto da época. |
| `survey.announce.questionAdded` / `optionAdded` | Pergunta {{n}} adicionada. / Opção {{n}} adicionada. |
| `survey.announce.questionMoved` / `optionMoved` | Pergunta movida para a posição {{pos}} de {{total}}. / Opção movida para a posição {{pos}} de {{total}}. |
| `survey.announce.questionRemoved` / `optionRemoved` / `optionsHidden` | Pergunta removida. / Opção removida. / Opções ocultas: perguntas de texto livre não têm opções. |
| `errors.consentRequired` | Escreva o texto de consentimento. |
| `errors.uploadWhatRequired` | Diga o que o participante deve enviar. |
| `errors.referralLimitRange` | Use um número de 1 a 1000, ou deixe vazio. |
| `errors.minPreviousRange` | Use um número de 1 a 10. |
| `errors.surveyEmpty` | Inclua pelo menos 1 pergunta. |
| `errors.questionTextRequired` | Escreva a pergunta. |
| `errors.optionsMin` | Inclua pelo menos 2 opções. |
| `errors.optionRequired` | Escreva a opção ou remova-a. |
| `errors.optionDuplicate` | Esta opção já existe nesta pergunta. |
| `errors.duplicateReferral` | A campanha já tem uma tarefa de indicação. |
| `summaryReferralNoLimit` / `summaryReferralLimit_one` / `_other` | Sem limite / Até 1 indicação / Até {{count}} indicações |
| `summaryPointsPerReferral_one` / `_other` | 1 ponto por indicação / {{count}} pontos por indicação |
| `summaryConsentMissing` / `summaryUploadMissing` | Texto de consentimento não informado / O que enviar não informado |
| `summaryPurchase` / `summaryPurchaseOrder` | Comprovante / Comprovante com número do pedido |
| `summarySurvey_one` / `_other` / `summarySurveyEmpty` / `summarySurveyErrors` | 1 pergunta / {{count}} perguntas / Nenhuma pergunta / {{count}} perguntas, com erros |
| `summaryLoyalty_one` / `_other` | Quem participou de 1 campanha / Quem participou de {{count}} campanhas |
| `picker.alreadyAdded` / `alreadyAddedNote` | Já adicionada / A campanha já tem uma tarefa de indicação. |


## 11. Métodos de pontuar por e-mail: construtor (feature 010, D2)

> Feature `specs/010-transactional-emails` (T004). Fonte: `spec.md` US1–US3, FR-018,
> `contracts/frontend-ui.md` §"Catálogo e construtor" e `data-model.md` §"Tipos de ação". Cartões
> públicos: [`components.md` §34](./components.md#34-cartões-públicos-confirmar-e-mail-e-convidar-amigos-por-e-mail-feature-010-d2).
> Sem token novo. **Status: aguardando o gate T011.**

Os tipos 50 e 51 entram no catálogo (49 disponíveis, só Shopify e WooCommerce continuam "Em
breve"), na categoria `engagement` (tile `accent`, ícones `faEnvelopeCircleCheck` e `faPaperPlane` do
components.md §34.1). O item de tarefa segue o §10: linhas **Rótulo | Pontos** e **Diária |
Obrigatória | Liberar após**, com os campos do `kind` entre elas.

### 11.1 Campos por ação

| Tipo / `kind` | Campo (`prop`) | Componente | Rótulo (pt) | Hint (pt) | Regras / erro (pt) |
|---|---|---|---|---|---|
| 50 `confirmEmail` | Pontos (`entries`) | o de sempre | Pontos | — | ≥ 1 |
| 50 `confirmEmail` | (explicação) | nota `bg-surface-2` `fa-envelope-circle-check` | — | "O participante recebe um link no e-mail da inscrição. Ao abrir o link, o e-mail é confirmado e os pontos entram. Vale uma vez por participante." | — |
| 50 `confirmEmail` | (aviso condicional) | nota `bg-warning-subtle` `fa-triangle-exclamation text-warning`, só quando "E-mail obrigatório" está desligado no passo Login | — | "Participantes sem e-mail não conseguem fazer esta tarefa. Para todos poderem, ligue “E-mail obrigatório” no passo Login." (link para o passo) | — |
| 51 `emailInvite` | Pontos (`entries`) | o de sempre | **Pontos por convite** (troca o rótulo) | "Quantos pontos o participante ganha a cada amigo convidado por e-mail." | ≥ 1 |
| 51 `emailInvite` | Convites que pontuam (`referralLimit`) | `Input type="number" min=1 max=20 inputMode="numeric" tabular-nums` + `rightAddon` "convites" (1: "convite"), placeholder "20", `@md/step:max-w-72` | Convites que pontuam (opcional) | "Quantos amigos cada participante pode convidar, de 1 a 20. Cada convite enviado vale os pontos da tarefa. Vazio = 20." | Fora de 1–20 ou não inteiro: "Use um número de 1 a 20, ou deixe vazio." Vazio → `null` |
| 51 `emailInvite` | (explicação) | nota `bg-surface-2` `fa-paper-plane` | — | "O participante digita até 5 e-mails por vez. Cada amigo recebe um convite do Viralt com o nome de quem convidou e o link da campanha, sem texto livre. Cada e-mail recebe um convite por campanha. Os pontos entram no envio." | — |

### 11.2 Diária e Obrigatória

- **Diária** desabilitada nos dois (padrão do §10.2): 50 "A confirmação vale uma vez só: esta
  tarefa não pode ser diária."; 51 "Convites valem uma vez por amigo: esta tarefa não pode ser
  diária."
- **Obrigatória** desabilitada só no 51, mesmo visual: "Convidar amigos não pode ser obrigatório:
  nem todo participante tem amigos para convidar." O 50 pode ser obrigatória.
- Valor herdado inválido (seed, troca de ação): vira `false` e o passo anuncia "Esta ação não pode
  ser diária. A opção foi desmarcada." / "Esta ação não pode ser obrigatória. A opção foi
  desmarcada."

### 11.3 Relação com "Exigir confirmação de e-mail" (passo Configurações)

- Com "Exigir confirmação de e-mail" ligada, o passo **Login** liga e trava "E-mail obrigatório"
  (checkbox `disabled` com o motivo "Obrigatório porque a campanha exige confirmação de e-mail.",
  ligado por `aria-describedby`). Sem isso, um participante sem e-mail ficaria preso sem tarefas.
- A dica de "Exigir confirmação de e-mail" passa a ser: "Os pontos só contam depois que o
  participante confirmar o e-mail. Enviamos o link na inscrição." Os dois recursos convivem: a
  campanha pode exigir a confirmação **e** dar pontos por ela (tarefa 50).
- "E-mail de boas-vindas": abaixo do campo Mensagem, a dica "Texto puro, sem formatação. O e-mail
  inclui seu assunto e sua mensagem, o link de indicação do participante e, se a campanha exige
  confirmação, o botão de confirmar." Assunto vazio usa o padrão "Inscrição feita na campanha
  {título}".

### 11.4 Seletor "Escolher ação"

- Tipos 50 e 51 com card disponível; segunda tarefa do mesmo tipo → "Já adicionada" (padrão do
  §10.7), com `sr-only` "A campanha já tem uma tarefa de confirmação de e-mail." / "A campanha já tem
  uma tarefa de convite por e-mail.".
- Contagem do modal: **49 disponíveis**, 2 "Em breve".

### 11.5 Resumo recolhido e Revisar

| Tipo | Resumo "{rótulo} · {pontos} · {extra}" |
|---|---|
| 50 | "{N} pontos" · "Link por e-mail" |
| 51 | "{N} pontos por convite" · "Até 20 convites" / "Até {N} convites" (1: "Até 1 convite") |

### 11.6 Textos (pt) do construtor (`campaignBuilder.entries.*`)

| Chave | Texto |
|---|---|
| `fields.confirmEmailNote` | O participante recebe um link no e-mail da inscrição. Ao abrir o link, o e-mail é confirmado e os pontos entram. Vale uma vez por participante. |
| `fields.confirmEmailNeedsEmail` | Participantes sem e-mail não conseguem fazer esta tarefa. Para todos poderem, ligue “E-mail obrigatório” no passo Login. |
| `fields.pointsPerInvite` / `pointsPerInviteHint` | Pontos por convite / Quantos pontos o participante ganha a cada amigo convidado por e-mail. |
| `fields.inviteLimit` / `inviteLimitHint` / `inviteLimitPlaceholder` | Convites que pontuam (opcional) / Quantos amigos cada participante pode convidar, de 1 a 20. Cada convite enviado vale os pontos da tarefa. Vazio = 20. / 20 |
| `fields.inviteLimitAddon_one` / `_other` | convite / convites |
| `fields.emailInviteNote` | O participante digita até 5 e-mails por vez. Cada amigo recebe um convite do Viralt com o nome de quem convidou e o link da campanha, sem texto livre. Cada e-mail recebe um convite por campanha. Os pontos entram no envio. |
| `fields.dailyLocked.confirmEmail` / `emailInvite` | A confirmação vale uma vez só: esta tarefa não pode ser diária. / Convites valem uma vez por amigo: esta tarefa não pode ser diária. |
| `fields.mandatoryLocked.emailInvite` | Convidar amigos não pode ser obrigatório: nem todo participante tem amigos para convidar. |
| `fields.mandatoryUnset` | Esta ação não pode ser obrigatória. A opção foi desmarcada. |
| `errors.inviteLimitRange` | Use um número de 1 a 20, ou deixe vazio. |
| `errors.duplicateConfirmEmail` / `duplicateEmailInvite` (`DUPLICATE_INVITE_ENTRY`) | A campanha já tem uma tarefa de confirmação de e-mail. / A campanha já tem uma tarefa de convite por e-mail. |
| `summaryConfirmEmail` | Link por e-mail |
| `summaryPointsPerInvite_one` / `_other` | 1 ponto por convite / {{count}} pontos por convite |
| `summaryInviteLimit_one` / `_other` | Até 1 convite / Até {{count}} convites |
| `picker.alreadyAddedConfirmEmail` / `alreadyAddedEmailInvite` | A campanha já tem uma tarefa de confirmação de e-mail. / A campanha já tem uma tarefa de convite por e-mail. |
| `campaignBuilder.login.emailLockedByVerification` | Obrigatório porque a campanha exige confirmação de e-mail. |
| `campaignBuilder.settings.requireEmailVerificationHint` (troca) | Os pontos só contam depois que o participante confirmar o e-mail. Enviamos o link na inscrição. |
| `campaignBuilder.settings.welcomeBodyHint` | Texto puro, sem formatação. O e-mail inclui seu assunto e sua mensagem, o link de indicação do participante e, se a campanha exige confirmação, o botão de confirmar. |


## 12. Instagram: construtor (feature 011, D1)

> Feature `specs/011-instagram-entry-methods` (T002). Fonte: `spec.md` US1–US3, FR-001 a FR-013,
> `contracts/frontend-ui.md` §1, `data-model.md` §1–§2 e `research.md` R1–R4, R9, R11. Mockup:
> [`mockups/instagram-entry-builder.html`](./mockups/instagram-entry-builder.html) (tons claro e
> escuro, de 375 a 1280 px). Cartões públicos:
> [`components.md` §37–§39](./components.md#37-cartões-públicos-de-instagram-feature-011-d2). Sem
> token novo. **Status: aguardando o gate T008.**
>
> **Revisão (decisão de produto):** as 7 ações de Instagram não têm mais escolha de como conferir.
> Todas usam o mesmo fluxo no cartão: "Abrir no Instagram", passos, "Já fiz" e pontos na hora. O
> seletor de modo, a linha fixa do modo, a nota da moderação e o aviso de troca saíram do
> construtor (§12.3 e §12.4).

O tipo 2 deixa de ser uma ação de link (§9) e vira **Seguir perfil**. Com ele, entram mais seis
ações (52–57), num `kind: 'instagram'` com campos por tipo (R11). O item de tarefa segue o §1.3 e o
§10: as linhas **Rótulo | Pontos** e, no fim, **Diária | Obrigatória | Liberar após**. Entre elas
ficam os campos do tipo. A validação local espelha o `CampaignEntryValidator` e o helper
`InstagramUrl` (`Services/instagram.ts`), com o padrão do §1.5: erro no `blur` e ao avançar ou
publicar, `aria-invalid` mais `aria-describedby` e o fieldset marcado "Com erros".

### 12.1 Identidade visual: ícone sim, cor de marca não

- **Tile**: token `primary` (`bg-primary text-primary-foreground`: 5,74:1 no claro e 6,25:1 no escuro,
  tokens.md §5). Todas as 7 ações usam esse tile, com o aro
  `ring-1 ring-inset ring-foreground/10`. **Não** usar `--color-platform-instagram` nem
  `--gradient-platform-instagram`. Os tokens continuam no `theme.css` para as outras redes, mas
  `PLATFORM_TOKEN` deixa de mapear `instagramFollow`, e os 7 tipos caem no tile semântico da
  categoria `instagram` (`--color-primary` / `--color-primary-foreground`).
- **Glifo da ação** no tile (FontAwesome Solid) e **selo `faInstagram`** no canto inferior direito:
  `absolute -right-1.5 -bottom-1.5 grid size-5 place-items-center rounded-full border border-border
  bg-surface text-[0.6875rem] text-foreground shadow-sm`. É o mesmo lugar do cadeado "Em breve"
  (entry-picker-redesign §2.3). Os itens de Instagram nunca estão "Em breve", então não há
  conflito. O tile inteiro é decorativo (`aria-hidden`).
- Nenhuma imagem ou logo do Instagram. O `faInstagram` aparece só como glifo: no selo do tile, no
  `leftAddon` do campo de perfil, no título da categoria do seletor e no botão "Abrir no Instagram"
  do cartão público.

| Tipo | `key` (proposta para T007) | Nome (pt) | Glifo | Rótulo padrão (`defaultLabel`, pt) |
|---|---|---|---|---|
| 2 | `instagramFollow` | Seguir perfil | `faUserPlus` | Siga a gente no Instagram |
| 52 | `instagramVisitProfile` | Visitar perfil | `faEye` | Visite nosso perfil no Instagram |
| 53 | `instagramLike` | Curtir publicação | `faHeart` | Curta nossa publicação |
| 54 | `instagramComment` | Comentar em publicação | `faComment` | Comente na nossa publicação |
| 55 | `instagramTagFriends` | Marcar amigos | `faUserTag` | Marque amigos na nossa publicação |
| 56 | `instagramShare` | Compartilhar publicação | `faShare` | Compartilhe nossa publicação |
| 57 | `instagramPublishPost` | Publicar post | `faCamera` | Publique sobre a gente |

en/es (nome): Follow profile / Seguir perfil; Visit profile / Visitar perfil; Like post / Dar me
gusta a la publicación; Comment on post / Comentar en la publicación; Tag friends / Etiquetar
amigos; Share post / Compartir la publicación; Publish a post / Publicar un post.

### 12.2 Campos por ação

Ordem: Rótulo | Pontos, depois os campos da tabela e por fim Diária (ou a linha fixa do §12.5) |
Obrigatória | Liberar após.

| Campo (`prop`) | Tipos | Componente | Rótulo (pt) | Hint (pt) |
|---|---|---|---|---|
| Perfil (`targetUrl`) | 2, 52 (obrigatório); 57 (opcional, "Perfil a mencionar") | `Input` com `leftAddon` `faInstagram`, `autoComplete="off" autoCapitalize="none" spellCheck={false}`, placeholder "@suamarca ou instagram.com/suamarca" | Perfil do Instagram * | "Aceita @usuario, usuario ou o link do perfil." (57: "O post precisa marcar este perfil. Aceita @usuario, usuario ou o link.") |
| Publicação (`targetUrl`) | 53, 54, 55, 56 | `Input type="url" inputMode="url"` `font-mono text-sm`, `leftAddon` `fa-link`, placeholder "https://www.instagram.com/p/…" | Link da publicação * | "No Instagram, toque em ••• na publicação e em “Copiar link”. Vale post ou reel." |
| Palavra (`entryLabel`) | 54 | `Input maxLength={100}` + contador `{n}/100`, placeholder "Ex.: eu quero" | Palavra ou frase exigida (opcional) | "Aparece no cartão como “Use a palavra: …”. Vazio = qualquer comentário vale." |
| Mínimo de amigos (`minMentions`) | 55 | `fieldset` + `legend` com 5 rádios nativos em pílula (`1` a `5`, `min-h-11 min-w-11`; marcado: `border-2 border-primary bg-primary-subtle` + `fa-check`). Padrão **2** | Quantos amigos marcar, no mínimo | "O cartão diz: “Comentar marcando {n} amigos”." (atualiza ao trocar) |
| Hashtags (`entryLabel`) | 57 | `Input maxLength={100}`, `leftAddon` `fa-hashtag`, placeholder "#suamarca #promo" | Hashtags | "Separe por espaço. Só letras, números e _. Até 100 caracteres no total." |
| Instruções (`instructions`) | 57 (nos outros continua como hoje) | `Textarea rows={2} maxLength={500}` + contador | Instruções (opcional) | "Aparece no cartão, acima das hashtags." |

- **Pílulas no mínimo de amigos** em vez de um campo numérico: o intervalo é 1–5 e fixo. Assim não
  existe valor inválido nem mensagem de erro, e o toque é grande. As setas trocam (rádio nativo).
  O padrão é 2, o caso mais comum em sorteios do Instagram; com isso o validador nunca recebe nulo
  no tipo 55.
- **Publicar post** agrupa Hashtags e Perfil a mencionar num `fieldset` com a legenda "O que o post
  precisa ter" e o hint "Informe pelo menos uma hashtag ou um perfil a mencionar.". Sem nenhum dos
  dois, o erro fica no fim do grupo, que ganha `border-2 border-danger` (borda, ícone e texto).
- **Campos ocultos por tipo**: a linha de URL genérica do §9.4 não aparece. Nos tipos 2 e 52 não há
  Palavra, Mínimo nem Hashtags.

### 12.3 Sem seletor de modo

O construtor **não** tem o grupo "Como conferir" nem qualquer outro controle, nota ou aviso sobre
como a tarefa é conferida. As 7 ações seguem o mesmo fluxo no cartão público (components.md §37.3):
abrir o alvo no Instagram, seguir os passos e tocar em "Já fiz", com os pontos creditados na hora.

- O formulário envia `requireVerification: false` nas 7 ações e não expõe o campo.
- Tarefa salva antes desta revisão com `requireVerification: true` é carregada sem aviso e passa a
  ser gravada com `false` no próximo salvamento. O comportamento no servidor segue o contrato da
  API da feature.
- Removidos do construtor: o `fieldset` de modo com os rádios Confiança/Comprovante, a nota com o
  link para Participantes › Envios, o aviso de troca com pendentes, o anúncio da troca de modo e a
  frase extra na descrição de Obrigatória.

### 12.4 (removido) Linha fixa do modo

A linha fixa de 52 e 57 deixou de existir junto com o seletor (§12.3). A linha fixa "Uma vez por
participante" do §12.5 continua, com o mesmo visual.

### 12.5 "Diária" oculta em 2, 53, 54 e 55 (FR-002)

O checkbox **não é renderizado** (contrato §1: "oculta"). No lugar dele, na mesma grade
`@md/step:grid-cols-2` ao lado de Obrigatória, entra uma **linha fixa** para a pessoa entender por
que a opção não existe: `flex items-start gap-3 rounded-md border border-dashed border-border
bg-surface-2 p-3 text-sm` (o mesmo traço tracejado do "Diária" bloqueado do §10.2), ícone `fa-1`,
título `font-semibold` e explicação `text-muted-foreground`:

| Tipo | Título | Explicação |
|---|---|---|
| 2 | Uma vez por participante | Só dá para seguir um perfil uma vez, por isso esta tarefa não tem a opção “Diária”. |
| 53 | Uma vez por participante | Só dá para curtir uma publicação uma vez, por isso não há “Diária”. |
| 54 | Uma vez por participante | Cada pessoa comenta uma vez nesta publicação, por isso não há “Diária”. |
| 55 | Uma vez por participante | Marcar amigos vale uma vez por publicação, por isso não há “Diária”. |

- 52, 56 e 57 mostram o checkbox Diária normal, com a descrição padrão "Pode ser feita uma vez por
  dia.".
- Se a tarefa vier com `daily: true` (dado antigo do tipo 2 antes da migration, ou troca de ação),
  o valor vira `false` e o passo anuncia "Esta ação não pode ser diária. A opção foi desmarcada."
  (chave existente `fields.dailyUnset`).
- Obrigatória funciona em todas as 7 ações, com a descrição padrão.

### 12.6 Validação do perfil e da publicação

Ao **sair do campo** (`blur`), o `Services/instagram.ts` normaliza o valor. Se ele é válido, o
campo passa a mostrar a forma canônica e, logo abaixo, uma linha de confirmação. Se é inválido,
aparece a mensagem específica.

- **Perfil válido**: o valor do campo vira `@usuario`, e abaixo dele aparece
  `fa-circle-check text-success` + "Perfil: **@usuario**" + o link **Abrir perfil** (nova aba,
  `rel="noopener noreferrer"`, `sr-only` "(abre em nova aba)", `min-h-11`). O link deixa o
  organizador conferir se digitou o perfil certo. O que se grava é
  `https://www.instagram.com/usuario/` (R4), e o campo mostra `@usuario`.
- **Publicação válida**: o valor vira `https://www.instagram.com/p/{id}/` (ou `/reel/{id}/`), sem
  querystring. Abaixo aparece "Publicação: `instagram.com/p/{id}/`" (`font-mono break-all`), ou
  "Reel: …", e o link **Abrir publicação** (nova aba).
- Anúncio `polite` da normalização: "Perfil reconhecido: @usuario." / "Publicação reconhecida."
  A pessoa que usa leitor de tela fica sabendo que o valor mudou.

| Caso | Campo | Mensagem (pt) |
|---|---|---|
| Vazio (obrigatório) | Perfil | Informe o perfil do Instagram. |
| Formato inválido (caracteres, mais de 30, ponto no início ou no fim, `..`, caminho reservado) | Perfil | Perfil inválido. Use só letras, números, ponto e _, até 30 caracteres (ex.: @suamarca). |
| Link de publicação no campo de perfil | Perfil | Este é o link de uma publicação. Informe o perfil, como @suamarca ou instagram.com/suamarca. |
| Outro site | Perfil | Informe um perfil do Instagram. Links de outros sites não são aceitos. |
| Vazio | Publicação | Informe o link da publicação. |
| Link de perfil no campo de publicação | Publicação | Este é o link de um perfil. Informe o link de um post ou reel (instagram.com/p/… ou /reel/…). |
| Outro site | Publicação | Informe um link do Instagram (post ou reel). Links de outros sites não são aceitos. |
| Formato inválido (sem id, id curto) | Publicação | Link de publicação inválido. No Instagram, toque em ••• e em “Copiar link”. |
| Hashtag fora de `#[\p{L}\p{N}_]{1,100}` | Hashtags | Hashtag inválida: “{hashtag}”. Use só letras, números e _. |
| Nem hashtag nem perfil (57) | grupo | Informe pelo menos uma hashtag ou um perfil a mencionar. |
| Palavra com mais de 100 caracteres (54) | Palavra | Use até 100 caracteres. (o `maxLength` já impede; a mensagem cobre colar texto via script) |
| Servidor recusa "diária" (2, 53–55) | `Alert danger` do passo | Esta ação não pode ser diária. |

- **Hashtags**: no `blur`, o campo acrescenta o "#" que faltar e junta os espaços repetidos
  (`suamarca  promo` vira `#suamarca #promo`). Não há anúncio, porque a mudança é pequena e
  previsível.
- **Tarefa antiga com alvo que não é do Instagram** (R10): continua funcionando. Ao abrir a tarefa,
  o campo mostra o valor antigo sem erro. O erro só aparece no `blur` ou ao publicar, com as
  mensagens acima.

### 12.7 Lista de tarefas: alvo e contagens (FR-012)

- **Resumo recolhido** (§10.8, components.md §28.3): "{rótulo} · {pontos} · {alvo} · {extra}[ ·
  Diária]".

| Tipo | Alvo | Extra |
|---|---|---|
| 2, 52 | `@usuario` | — |
| 53, 56 | Publicação | — |
| 54 | Publicação | “{palavra}” (se houver) |
| 55 | Publicação | {n} amigos (1: "1 amigo") |
| 57 | — | {hashtags} · @{perfil} |

  Sem o dado obrigatório, o resumo mostra o erro com `fa-circle-exclamation text-danger`: "Perfil
  não informado", "Perfil inválido", "Publicação não informada", "Link inválido", "Hashtag ou
  menção não informada".
- **Contagens** (`stats` do `list/{campaignId}`, R9): uma segunda linha logo abaixo do resumo,
  **dentro** do `<legend>` (assim entram no nome do grupo), e o id dela também vai no
  `aria-describedby` do fieldset. Aparece quando a soma das contagens é maior que 0, aberta ou
  recolhida.
  - **Instagram (2, 52–57)**: só existe a contagem de concluídos (`approved`), porque toda
    conclusão credita na hora. Linha: `fa-circle-check text-success` + "{n} concluídos".
  - **Moderadas (5, 16)**: a mesma linha mostra também pendentes e recusados, como abaixo.

  ```html
  <span id="{k}-stats" class="mt-1 flex flex-wrap items-center gap-x-3 gap-y-1 font-sans text-sm font-normal text-foreground">
    <span>fa-circle-check text-success · <span class="tabular-nums">12 concluídos</span></span>
    <!-- só nas moderadas (5, 16): -->
    <span aria-hidden="true" class="text-muted-foreground">·</span>
    <a href="/campaigns/{id}/participants?tab=envios" class="min-h-11 text-link underline">fa-hourglass-half text-warning · 3 pendentes<span class="sr-only"> (abrir Participantes › Envios)</span></a>
    <span aria-hidden="true">·</span>
    <span>fa-circle-xmark text-danger · 1 recusado</span>
  </span>
  ```

  - Texto e ícone em cada contagem (nunca só a cor). **Cada contagem igual a 0 não aparece**,
    inclusive "concluídos"; com tudo em 0, a linha inteira some. O separador "·" fica só entre
    contagens visíveis (ex.: {0, 1, 1} → "1 pendente · 1 recusado").
  - "Pendentes" é link para a aba Envios só quando > 0 e a campanha já existe (só nas moderadas).
  - Plural i18n: "1 concluído / {n} concluídos", "1 pendente / {n} pendentes", "1 recusado / {n}
    recusados".
- **Revisar e publicar** usa o mesmo resumo, sem as contagens.

### 12.8 Seletor "Escolher ação"

- Categoria nova **Instagram**, a **primeira** da lista (R11). O título da seção leva
  `faInstagram` (`aria-hidden`) + "Instagram · 7". Os 7 itens ficam disponíveis, com o tile do
  §12.1 em `size-12`.
- O tipo 2 sai da categoria "Redes sociais", que passa a contar uma ação a menos.
- Sem limite de uma tarefa por tipo: a campanha pode ter, por exemplo, dois "Seguir perfil" com
  perfis diferentes.
- Contagem do modal: **55 disponíveis**, 2 "Em breve".

### 12.9 Acessibilidade (delta)

| Requisito | Como fica |
|---|---|
| Rótulos e grupos (1.3.1, 3.3.2) | o mínimo de amigos fica em `fieldset` + `legend`, e o grupo "O que o post precisa ter" também |
| Estado não só por cor (1.4.1) | pílula marcada com borda de 2 px e `fa-check`; contagens com ícone e texto; erro com ícone, texto e borda |
| Links externos (3.2.5 boa prática, 2.4.4) | "Abrir perfil" / "Abrir publicação" com `target="_blank" rel="noopener noreferrer"`, ícone `fa-arrow-up-right-from-square` e `sr-only` "(abre em nova aba)" |
| Mudança de valor (4.1.3) | a normalização no `blur` é anunciada em `polite` |
| Alvos | pílulas `min-h-11`; links "Abrir…" e "pendentes" `min-h-11` |
| Reflow (1.4.10) | URLs `font-mono break-all`; nada rola de 375 a 1280 px (conferido no mockup) |
| Contraste | só pares do tema: `primary-foreground`/`primary` no tile, `foreground` sobre `primary-subtle` e `surface-2`, `muted-foreground` sobre `surface-2`; quadro B prova o tom escuro |

### 12.10 Textos (pt) do construtor (`campaignBuilder.entries.*` e `instagram.*`)

| Chave | Texto |
|---|---|
| `fields.igProfile` / `igProfileHint` / `igProfilePlaceholder` | Perfil do Instagram / Aceita @usuario, usuario ou o link do perfil. / @suamarca ou instagram.com/suamarca |
| `fields.igMention` / `igMentionHint` | Perfil a mencionar / O post precisa marcar este perfil. Aceita @usuario, usuario ou o link. |
| `fields.igPost` / `igPostHint` / `igPostPlaceholder` | Link da publicação / No Instagram, toque em ••• na publicação e em “Copiar link”. Vale post ou reel. / https://www.instagram.com/p/… |
| `fields.igKeyword` / `igKeywordHint` / `igKeywordPlaceholder` | Palavra ou frase exigida (opcional) / Aparece no cartão como “Use a palavra: …”. Vazio = qualquer comentário vale. / Ex.: eu quero |
| `fields.igMinMentions` / `igMinMentionsHint` | Quantos amigos marcar, no mínimo / O cartão diz: “Comentar marcando {{count}} amigos”. |
| `fields.igPostRequirements` / `igPostRequirementsHint` | O que o post precisa ter / Informe pelo menos uma hashtag ou um perfil a mencionar. |
| `fields.igHashtags` / `igHashtagsHint` / `igHashtagsPlaceholder` | Hashtags / Separe por espaço. Só letras, números e _. Até 100 caracteres no total. / #suamarca #promo |
| `fields.igInstructionsHint` | Aparece no cartão, acima das hashtags. |
| `fields.igProfileOk` / `igPostOk` / `igReelOk` | Perfil: {{handle}} / Publicação: {{url}} / Reel: {{url}} |
| `fields.igOpenProfile` / `igOpenPost` / `opensNewTab` | Abrir perfil / Abrir publicação / (abre em nova aba) |
| `fields.onceOnly` / `fields.onceOnlyReason.<key>` | Uma vez por participante / §12.5 |
| `errors.igProfileRequired` / `igProfileInvalid` / `igProfileIsPost` / `igProfileOtherSite` | Informe o perfil do Instagram. / Perfil inválido. Use só letras, números, ponto e _, até 30 caracteres (ex.: @suamarca). / Este é o link de uma publicação. Informe o perfil, como @suamarca ou instagram.com/suamarca. / Informe um perfil do Instagram. Links de outros sites não são aceitos. |
| `errors.igPostRequired` / `igPostIsProfile` / `igPostOtherSite` / `igPostInvalid` | Informe o link da publicação. / Este é o link de um perfil. Informe o link de um post ou reel (instagram.com/p/… ou /reel/…). / Informe um link do Instagram (post ou reel). Links de outros sites não são aceitos. / Link de publicação inválido. No Instagram, toque em ••• e em “Copiar link”. |
| `errors.igHashtagInvalid` / `igPublishRequirement` / `igKeywordTooLong` / `igDailyNotAllowed` | Hashtag inválida: “{{tag}}”. Use só letras, números e _. / Informe pelo menos uma hashtag ou um perfil a mencionar. / Use até 100 caracteres. / Esta ação não pode ser diária. |
| `announce.igProfileOk` / `igPostOk` | Perfil reconhecido: {{handle}}. / Publicação reconhecida. |
| `summaryIgPost` / `summaryIgFriends_one` / `_other` | Publicação / 1 amigo / {{count}} amigos |
| `summaryIgProfileMissing` / `summaryIgPostMissing` / `summaryIgInvalidLink` / `summaryIgPublishMissing` | Perfil não informado / Publicação não informada / Link inválido / Hashtag ou menção não informada |
| `stats.approved_one` / `_other` · `pending_one` / `_other` · `rejected_one` / `_other` · `openSubmissions` | 1 concluído / {{count}} concluídos · 1 pendente / {{count}} pendentes · 1 recusado / {{count}} recusados · (abrir Participantes › Envios) |
| `picker.categories.instagram` | Instagram |

**Chaves a remover** (não devem existir em nenhum idioma): `instagram.verification.*` (legenda,
hint, Confiança/Comprovante, "Escolhido", `trustBase`, `trustGap.*`, `proofText.*`, `fixedTrust`,
`fixedProof`, `moderationNote`, `switchPending_*`, `announceTrust`, `announceProof`),
`fields.dailyPublish`, `fields.mandatoryProofNote`, `summaryIgTrust` e `summaryIgProof`.

en/es dos termos-chave (para T007): Uma vez por participante = Once per participant / Una vez por
participante.
