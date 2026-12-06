# Redesenho do seletor de ações de pontuar (`EntryActionPicker`) — versão colorida

> Especificação de design, **não** código React. Substitui a §2 de
> [`entry-methods.md`](./entry-methods.md) (que passa a apontar para cá). Mantém o comportamento,
> os estados e a acessibilidade da §2 original; muda a **estética**: cada ação agora carrega a **cor
> de marca** da plataforma no bloco do ícone, inspirado no seletor colorido de um concorrente, mas
> adaptado ao nosso **catálogo plano** (uma ação por item, sem segundo nível de sub-métodos).
>
> Tokens de cor: [`theme.css`](./theme.css) (bloco `--color-platform-*`) e a cópia literal em
> `frontend/src/styles/theme.css`. Registro da exceção de hex: [`tokens.md`](./tokens.md) §2.5.
> Catálogo: `frontend/src/Services/entryActionCatalog.ts`. Componente alvo:
> `frontend/src/Components/EntryActionPicker/index.tsx`. **Implementação: `react-developer`.**

---

## 1. Decisão de design: **só o bloco do ícone é colorido** (card permanece claro)

Avaliamos as duas opções que a referência sugere:

| Opção | O que é | Veredito |
|---|---|---|
| **A — card inteiro colorido** | o `<button>` todo recebe a cor de marca; o nome fica sobre a cor | **Rejeitada** |
| **B — só o bloco do ícone colorido** | tile da cor de marca (`size-12`) com o ícone; o card continua `bg-surface` e o nome em `foreground` | **✅ Recomendada** |

**Por que B.** No priority ladder do design (Acessibilidade primeiro), a opção A tem três problemas
que a B elimina:

1. **Contraste do nome.** Em A, o nome textual teria de passar AA (≥ 4,5:1) sobre **33 cores de
   marca diferentes** — e várias não fecham: branco sobre Facebook `#1877F2` dá 4,23:1, e tinta
   sobre TikTok/X/Threads (quase preto) exigiria texto claro, invertendo o tema do modal a cada
   card. Em B o nome fica sempre sobre `surface` branco (**16–18:1**, já validado em tokens.md §5.7).
   A cor de marca só precisa segurar o **ícone decorativo** (≥ 3:1, SC 1.4.11), que é o que os
   tokens `-ink` garantem (§4).
2. **"Não dependa só da cor" + "só 1 ação disponível".** Hoje **só `visitPage` está disponível**;
   as outras 48 são "Em breve". Um modal com 48 cards saturados e clicáveis sinalizaria "pode clicar
   em tudo" quando quase nada é clicável — engana e fere SC 1.4.1. Com B, a cor vira **identidade da
   plataforma** (decorativa), e os sinais de "clicável vs. em breve" ficam na **elevação do card, no
   cadeado e no peso do texto** — não na cor.
3. **Peso visual.** TikTok, X, Threads, Steam, Medium são praticamente pretos; 5–6 cards pretos
   cheios dominariam o modal claro. Como tile pequeno, viram só o selo da marca.

**O efeito colorido da referência é preservado:** a grade vira um mosaico de tiles de marca vivos
sobre o branco — reconhece-se Instagram, YouTube, Discord etc. de relance — sem transformar o modal
num tabuleiro de botões saturados.

---

## 2. Anatomia do item (card) — duas variações

Grade por categoria, catálogo plano, agrupamento e contagem **mantidos** da §2 original. O que muda
é o item.

### 2.1 Estrutura comum

```
<li>
  <button type="button" …>
    <span class="tile">            ← bloco do ícone na COR DE MARCA (ou token de categoria)
      <FontAwesomeIcon …/>         ← ícone decorativo, aria-hidden
      [cadeado]                    ← só no estado "Em breve" (canto do tile)
    </span>
    <span class="name">Instagram</span>   ← nome textual, SEMPRE presente
    [<Badge> Em breve </Badge>]            ← só no estado "Em breve"
  </button>
</li>
```

**Bloco do ícone (tile).** `grid size-12 shrink-0 place-items-center rounded-md text-xl`, com
`background: var(--color-platform-<k>)` e `color: var(--color-platform-<k>-ink)` **via `style`**
(data-driven; ver §5). Para tiles claros (Snapchat, Kick, Shopify, Spotify…) a borda contra o branco
some, então **todo** tile leva um aro interno hairline: `ring-1 ring-inset ring-foreground/10` (tinta
translúcida, token existente, sem hex novo). Em tiles escuros ele é imperceptível — não atrapalha.

**Nome.** `min-w-0 break-words text-sm font-semibold`. Disponível: `text-foreground`. Em breve:
`text-muted-foreground` (6,85:1 sobre `surface`, AA).

### 2.2 Disponível (`visitPage`)

```html
<button type="button"
        class="flex min-h-16 w-full cursor-pointer items-center gap-3 rounded-md
               border-2 border-foreground bg-surface p-3 text-left shadow-pop-sm
               transition-colors duration-150 hover:bg-primary-subtle
               focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-ring">
  <span aria-hidden="true" class="grid size-12 shrink-0 place-items-center rounded-md text-xl
        ring-1 ring-inset ring-foreground/10"
        style="background: var(--color-accent); color: var(--color-accent-foreground)">
    <i class="fa-solid fa-arrow-up-right-from-square"></i>
  </span>
  <span class="min-w-0 break-words text-sm font-semibold text-foreground">Visitar página</span>
</button>
```

- Card **em destaque e clicável**: `border-2 border-foreground` + `shadow-pop-sm` (assinatura de
  "ação", já usada no estado vazio do passo). Hover `bg-primary-subtle`. Cursor pointer.
- `visitPage` é engajamento (sem marca) → tile no token **`accent`** (âmbar) com `accent-foreground`
  (10,44:1). Mantém a continuidade com a versão atual, em que o disponível já é âmbar.
- **Sem** cadeado e **sem** selo "Em breve".

### 2.3 Em breve (as outras 48)

```html
<button type="button" aria-disabled="true" aria-describedby="picker-soon-note"
        class="flex min-h-16 w-full cursor-default items-center gap-3 rounded-md
               border border-border bg-surface p-3 text-left
               focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-ring">
  <span aria-hidden="true" class="relative grid size-12 shrink-0 place-items-center rounded-md text-xl
        ring-1 ring-inset ring-foreground/10"
        style="background: var(--color-platform-instagram); color: var(--color-platform-instagram-ink)">
    <i class="fa-brands fa-instagram"></i>
    <!-- cadeado: selo discreto no canto inferior direito do tile -->
    <span class="absolute -bottom-1 -right-1 grid size-5 place-items-center rounded-full
                 border border-border bg-surface text-[0.625rem] text-muted-foreground shadow-sm">
      <i class="fa-solid fa-lock"></i>
    </span>
  </span>
  <span class="flex min-w-0 flex-col gap-1">
    <span class="break-words text-sm font-semibold text-muted-foreground">Instagram</span>
    <Badge variant="neutral" icon="fa-clock" class="self-start">Em breve</Badge>
  </span>
</button>
```

- **A cor de marca permanece cheia no tile** (não desbota — atende ao pedido de "não desbotar
  tudo"). O que sinaliza "indisponível" são **três pistas não-cromáticas**:
  1. **cadeado** (`fa-lock`) num selo circular `surface` no canto do tile — igual aos cadeados da
     referência, mas discreto;
  2. card **sem elevação** (`border border-border`, sem `shadow-pop-sm`, sem `border-foreground`),
     contra o card disponível que é elevado;
  3. nome em `text-muted-foreground` + **selo "Em breve"** (`Badge neutral` com `fa-clock`).
- `aria-disabled="true"` (continua focável; o clique não faz nada e não fecha o modal). Nome
  acessível: "Instagram, Em breve". `cursor-default`. **Sem** `opacity` no conteúdo (o contraste já
  é real).
- O cadeado é decorativo (`aria-hidden` herdado do tile): o motivo textual vem do `Badge "Em breve"`
  + do `#picker-soon-note` (`sr-only`, "Esta ação ainda não está disponível.").

### 2.4 Cor do tile por tipo de ação

| Tipo de ação | Fonte da cor do tile | Ink |
|---|---|---|
| Plataforma de marca (Instagram, YouTube, Shopify, eBay…) | `--color-platform-<k>` | `--color-platform-<k>-ink` |
| Engajamento sem marca (inclui o disponível `visitPage`) | `--color-accent` | `--color-accent-foreground` |
| "Outros" sem marca (`createYourOwn`, `cryptoWallet`, `crowdfunding`, `loyaltyBonus`) | `--color-secondary` | `--color-secondary-foreground` |
| Compra sem marca (`manualPurchase`) | `--color-success` | `--color-success-foreground` |

As ações sem marca **não** usam hex novo: reaproveitam tokens semânticos existentes por categoria.
Assim o mosaico fica colorido de ponta a ponta (âmbar/violeta/verde da Viralt onde não há marca), e
nenhuma cor nova escapa do controle do design system.

---

## 3. Campo de busca, grade e comportamento no celular

### 3.1 Busca (novo, topo do corpo do modal)

Um campo de busca fixo no topo do corpo, logo abaixo do cabeçalho do modal:

```html
<div class="sticky top-0 z-10 -mx-1 mb-2 bg-surface pb-3 pt-1">
  <label for="picker-search" class="sr-only">Buscar ação</label>
  <Input id="picker-search" type="search" inputmode="search" autocomplete="off"
         leftAddon="fa-magnifying-glass" placeholder="Buscar ação (ex.: Instagram, newsletter…)"
         role="searchbox" aria-controls="picker-results" />
</div>
<div id="picker-results" aria-live="polite" aria-atomic="false"> … seções por categoria … </div>
```

**Comportamento.**

- Filtra por **nome traduzido** da ação (`entryActions.<key>.name` no idioma ativo). Match
  **case- e acento-insensível** (normalizar com `.normalize('NFD')` + remover diacríticos nos dois
  lados), por `includes` do termo. Também casar `key`/aliases óbvios é opcional — o requisito é o
  nome visível.
- **Sem debounce obrigatório** (lista de 49 itens em memória; filtro síncrono). Se houver debounce,
  ≤ 150 ms.
- Categorias **sem resultado** são ocultadas; a **contagem** de cada categoria passa a refletir os
  itens visíveis ("Redes sociais · 4"). A ordenação dentro da categoria é preservada (disponível
  primeiro, depois alfabética — igual à §2 original).
- **Estado vazio** (nenhum match): dentro de `#picker-results`, bloco centralizado
  `flex flex-col items-center gap-2 py-8 text-center text-muted-foreground` com `fa-magnifying-glass`,
  "Nenhuma ação encontrada para "{termo}"." e um `Button variant="ghost"` "Limpar busca".
- **Foco inicial do modal** continua em `visitPage` (§2 original, `scrollIntoView block:'center'`),
  **não** no campo de busca — o usuário de celular não deve cair no teclado antes de ver o único
  item disponível. A busca é um atalho opcional.

**Acessibilidade da busca.**

- `type="search"` + `<label sr-only>` (nome acessível "Buscar ação"); `placeholder` nunca substitui
  o label.
- `aria-controls="picker-results"`; a região de resultados é `aria-live="polite"` e anuncia a
  contagem após o filtro: um `<span class="sr-only" aria-live="polite">` com "12 ações encontradas"
  / "Nenhuma ação encontrada" (atualizado no fim do filtro, não a cada tecla — usar o mesmo debounce,
  ou anunciar no `onChange` final).
- Botão nativo "limpar" do `type="search"` é aceitável; se houver botão próprio, `aria-label="Limpar
  busca"`, `size-11`.

### 3.2 Grade responsiva

- Grade por container do modal: `grid grid-cols-2 gap-2 sm:grid-cols-3`. Em `lg` (modal largo,
  `max-w-2xl` ≈ 672 px) pode ir a `lg:grid-cols-4` — tiles de marca ficam bem em 4 colunas.
- Itens `min-h-16` (≥ 44 px, catálogo), `gap-2` entre alvos.
- Nomes longos (espanhol ~30% maior; "Financiamento coletivo", "Assinar newsletter") **quebram
  linha** (`break-words`), sem `truncate`.

### 3.3 Celular (< `sm`, 640 px) — modal tela cheia

Mantém a §2.3 original:

- `Modal size="full"`: `inset-0 h-dvh max-h-dvh max-w-none rounded-none p-0`.
- Cabeçalho fixo (`sticky top-0 z-20 border-b border-border bg-surface px-4 py-3`) com título e X
  (`size-11`, `aria-label="Fechar"`). O **campo de busca** fica logo abaixo do cabeçalho, também
  `sticky` (empilhado), para continuar acessível ao rolar.
- Corpo `overflow-y-auto px-4 py-4`; grade de 2 colunas (≈ 165 px por tile a 375 px).
- Sem footer: o X, o `Esc` e o gesto de voltar fecham.

---

## 4. Mapa `key` → token (cor e ink)

Para o `react-developer` montar o mapeamento **sem hex**: cada `key` do catálogo aponta para o par de
CSS vars (plataforma) **ou** para um par de tokens semânticos (sem marca). O React aplica via
`style={{ background: 'var(--…)', color: 'var(--…)' }}`.

### 4.1 Plataformas de marca — `--color-platform-<k>` / `--color-platform-<k>-ink`

Razão = contraste do **ícone** (ink) sobre a cor do tile. Mínimo aplicável: **3:1** (SC 1.4.11,
glifo decorativo; o nome carrega a informação em texto, ≥ 16:1 sobre `surface`).

| `key` do catálogo | `--color-platform-<k>` | Cor (hex) | ink var | Ink | Glifo |
|---|---|---|---|---|---|
| `instagramFollow` | `--color-platform-instagram` | `#E1306C` | `--color-platform-instagram-ink` | branco | 4,34:1 |
| `facebook` | `--color-platform-facebook` | `#1877F2` | `--color-platform-facebook-ink` | branco | 4,23:1 |
| `youtube` | `--color-platform-youtube` | `#FF0000` | `--color-platform-youtube-ink` | branco | 4,00:1 |
| `tiktok` | `--color-platform-tiktok` | `#161823` | `--color-platform-tiktok-ink` | branco | 17,66:1 |
| `x` | `--color-platform-x` | `#0F1419` | `--color-platform-x-ink` | branco | 18,51:1 |
| `pinterest` | `--color-platform-pinterest` | `#E60023` | `--color-platform-pinterest-ink` | branco | 4,78:1 |
| `threads` | `--color-platform-threads` | `#101010` | `--color-platform-threads-ink` | branco | 19,03:1 |
| `twitch` | `--color-platform-twitch` | `#9146FF` | `--color-platform-twitch-ink` | branco | 4,64:1 |
| `linkedin` | `--color-platform-linkedin` | `#0A66C2` | `--color-platform-linkedin-ink` | branco | 5,69:1 |
| `telegram` | `--color-platform-telegram` | `#26A5E4` | `--color-platform-telegram-ink` | tinta `#120B1F` | 6,94:1 |
| `discord` | `--color-platform-discord` | `#5865F2` | `--color-platform-discord-ink` | branco | 4,61:1 |
| `bluesky` | `--color-platform-bluesky` | `#0285FF` | `--color-platform-bluesky-ink` | branco | 3,62:1 |
| `kick` | `--color-platform-kick` | `#53FC18` | `--color-platform-kick-ink` | tinta `#120B1F` | 14,00:1 |
| `reddit` | `--color-platform-reddit` | `#FF4500` | `--color-platform-reddit-ink` | branco | 3,44:1 |
| `spotify` | `--color-platform-spotify` | `#1DB954` | `--color-platform-spotify-ink` | tinta `#120B1F` | 7,43:1 |
| `soundcloud` | `--color-platform-soundcloud` | `#FF5500` | `--color-platform-soundcloud-ink` | branco | 3,21:1 |
| `tumblr` | `--color-platform-tumblr` | `#36465D` | `--color-platform-tumblr-ink` | branco | 9,58:1 |
| `medium` | `--color-platform-medium` | `#121212` | `--color-platform-medium-ink` | branco | 18,73:1 |
| `patreon` | `--color-platform-patreon` | `#F96854` | `--color-platform-patreon-ink` | tinta `#120B1F` | 6,53:1 |
| `steam` | `--color-platform-steam` | `#171A21` | `--color-platform-steam-ink` | branco | 17,41:1 |
| `snapchat` | `--color-platform-snapchat` | `#FFFC00` | `--color-platform-snapchat-ink` | tinta `#120B1F` | 17,54:1 |
| `podcast` | `--color-platform-podcast` | `#9933CC` | `--color-platform-podcast-ink` | branco | 5,68:1 |
| `bandcamp` | `--color-platform-bandcamp` | `#629AA9` | `--color-platform-bandcamp-ink` | branco | 3,13:1 |
| `substack` | `--color-platform-substack` | `#FF6719` | `--color-platform-substack-ink` | tinta `#120B1F` | 6,59:1 |
| `vimeo` | `--color-platform-vimeo` | `#1AB7EA` | `--color-platform-vimeo-ink` | tinta `#120B1F` | 8,24:1 |
| `goodreads` | `--color-platform-goodreads` | `#553B08` | `--color-platform-goodreads-ink` | branco | 10,42:1 |
| `shopifyPurchase` | `--color-platform-shopify` | `#95BF47` | `--color-platform-shopify-ink` | tinta `#120B1F` | 8,98:1 |
| `wooCommercePurchase` | `--color-platform-woocommerce` | `#7F54B3` | `--color-platform-woocommerce-ink` | branco | 5,50:1 |
| `etsy` | `--color-platform-etsy` | `#F56400` | `--color-platform-etsy-ink` | branco | 3,13:1 |
| `ebay` | `--color-platform-ebay` | `#E53238` | `--color-platform-ebay-ink` | branco | 4,33:1 |
| `eventbrite` | `--color-platform-eventbrite` | `#F05537` | `--color-platform-eventbrite-ink` | branco | 3,47:1 |
| `productHunt` | `--color-platform-producthunt` | `#DA552F` | `--color-platform-producthunt-ink` | branco | 3,95:1 |
| `rss` | `--color-platform-rss` | `#F26522` | `--color-platform-rss-ink` | branco | 3,15:1 |

> **Observações de marca.** `instagramFollow` usa a chave `instagram` no token (a marca é
> "Instagram"; "Follow" é só o verbo da ação). `wooCommercePurchase` usa o roxo do WooCommerce
> (`#7F54B3`), não o azul do WordPress, embora o ícone FA seja `faWordpress`. `ebay` é multicor na
> marca; o tile usa o vermelho eBay `#E53238` (sólido, legível); há `--gradient-platform-instagram`
> **só decorativo** para faixas — nunca atrás do glifo (ver `theme.css`).

### 4.2 Ações sem marca — tokens semânticos existentes (sem hex novo)

| `key` do catálogo | categoria | token do tile | ink |
|---|---|---|---|
| `visitPage` **(disponível)** | engagement | `--color-accent` | `--color-accent-foreground` |
| `referAFriend` | engagement | `--color-accent` | `--color-accent-foreground` |
| `newsletterSubscription` | engagement | `--color-accent` | `--color-accent-foreground` |
| `uploadFile` | engagement | `--color-accent` | `--color-accent-foreground` |
| `bonusFormField` | engagement | `--color-accent` | `--color-accent-foreground` |
| `secretCode` | engagement | `--color-accent` | `--color-accent-foreground` |
| `blogComment` | engagement | `--color-accent` | `--color-accent-foreground` |
| `downloadApp` | engagement | `--color-accent` | `--color-accent-foreground` |
| `leaveReview` | engagement | `--color-accent` | `--color-accent-foreground` |
| `survey` | engagement | `--color-accent` | `--color-accent-foreground` |
| `addToCalendar` | engagement | `--color-accent` | `--color-accent-foreground` |
| `createYourOwn` | other | `--color-secondary` | `--color-secondary-foreground` |
| `cryptoWallet` | other | `--color-secondary` | `--color-secondary-foreground` |
| `crowdfunding` | other | `--color-secondary` | `--color-secondary-foreground` |
| `loyaltyBonus` | other | `--color-secondary` | `--color-secondary-foreground` |
| `manualPurchase` | purchase | `--color-success` | `--color-success-foreground` |

Contraste do ink destes já está validado em tokens.md §5.4/§5.7: `accent-foreground`/`accent`
10,44:1; branco/`secondary` 6,07:1; branco/`success` 6,16:1.

> **Fallback.** Para qualquer `key` sem mapeamento (ação futura antes do token existir), usar
> `--color-muted` / `--color-muted-foreground` (tile neutro) — nunca um hex solto.

---

## 5. Notas de implementação para o `react-developer`

- **Mapa em `.ts`, não hex.** Criar um lookup `key → { bg: '--color-platform-instagram', ink:
  '--color-platform-instagram-ink' }` (ou `{ bg: '--color-accent', ink: '--color-accent-foreground' }`
  para as sem marca). Aplicar no tile com
  `style={{ background: 'var(' + bg + ')', color: 'var(' + ink + ')' }}`. Nenhum `#hex` entra no
  `.tsx`/`.ts` — as cores vivem em `theme.css` (exceção registrada em tokens.md §2.5).
- **Tile sempre colorido** nos dois estados; o que muda entre disponível e "Em breve" é a **moldura
  do card**, o **cadeado** e o **peso/cor do nome** (§2.2/§2.3) — não a cor do tile.
- **Aro hairline** `ring-1 ring-inset ring-foreground/10` em todos os tiles (dá borda aos tiles
  claros — Snapchat, Kick, Shopify, Spotify — sobre o branco; some nos escuros).
- `prefers-reduced-motion`: só `motion-safe:` em hover/entrada; a rede de segurança global já está em
  `theme.css`.
- `forced-colors` (alto contraste do Windows): o `background`/`color` inline das cores de marca é
  substituído pelo sistema; garantir que o **cadeado**, o **selo "Em breve"** e a **moldura** do card
  continuem visíveis (eles usam tokens/bordas, que o modo de alto contraste preserva). O ícone volta a
  `CanvasText`; a distinção disponível/em breve não depende da cor de marca (depende de borda + texto
  + cadeado), então sobrevive ao `forced-colors`.
- i18n: nomes e textos (`Buscar ação`, placeholder, "Nenhuma ação encontrada", "Em breve") entram em
  `pt`/`en`/`es` conforme `contracts/builder-ui.md`; prever ~30% a mais de largura no espanhol.

---

## 6. Checklist de acessibilidade (delta sobre entry-methods.md §7)

| Requisito | Como fica no redesenho |
|---|---|
| Contraste do **nome** (1.4.3) | Nome sempre sobre `surface` branco (≥ 16:1); nunca sobre a cor de marca |
| Contraste do **ícone** (1.4.11, 3:1) | `-ink` de cada plataforma ≥ 3,13:1 (tabela §4.1); sem marca ≥ 6:1 |
| Não depender só de cor (1.4.1) | Disponível vs. Em breve = moldura + cadeado + peso do texto + selo; **não** a cor |
| Alvos ≥ 44 px (2.5.8) | Cards `min-h-16`; X e limpar-busca `size-11` |
| Foco visível (2.4.7) | `outline-ring` em cada card e no campo de busca |
| `aria-disabled` (vs `disabled`) | Itens "Em breve" seguem focáveis; clique inerte |
| Busca acessível (1.3.1, 4.1.3) | `type="search"` + label `sr-only`; resultados em região `aria-live="polite"` com contagem |
| Foco inicial | `visitPage` (não o campo de busca) — igual à §2 original |
| Movimento (2.3.3) | Só `motion-safe:` |

---

## 7. Resumo das mudanças

- **Tokens** (`theme.css` + cópia no frontend): 33 pares `--color-platform-<k>` / `-ink` +
  `--gradient-platform-instagram` (decorativo). Exceção de hex registrada em tokens.md §2.5.
- **Estética**: tile do ícone na cor de marca (ou token de categoria para itens sem marca); card
  permanece claro.
- **"Em breve"**: cor de marca mantida + **cadeado** discreto + card sem elevação + selo "Em breve"
  (não desbota).
- **Busca** no topo, filtrando por nome, com região de resultados `aria-live`.
- **Decisão**: **só o bloco do ícone colorido** (card claro) — mais legível e honesto que o card
  inteiro colorido (§1).
