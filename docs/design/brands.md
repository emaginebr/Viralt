# Marcas: cadastro, construtor, tarefas e página pública (feature 014, T001)

Especificação de design da feature `specs/014-brands` (US1–US3, FR-001..FR-019), seguindo
`contracts/api-brands.md`, `contracts/graphql-public.md` e `research.md` R2–R5/R8. Destino:
`react-developer` (Tailwind 4 + `frontend/src/Components/ui/`). **Não é código React.**

- **Sem token novo.** Só o `theme.css` atual: neutros (`background`, `surface`, `surface-2`,
  `muted`, `border`, `input`), papéis (`primary`, `secondary`, `accent`, `link`, estados) e as cores
  de plataforma já existentes `--color-platform-<k>` / `-ink` (tokens.md §2.5). Nenhum hex no `.tsx`,
  nenhuma paleta padrão do Tailwind.
- **Tema.** O `theme.css` vigente é **claro por padrão** com chrome escuro (`data-tone="dark"` na
  sidebar/top bar e no hero da campanha). Todas as classes abaixo leem só tokens, então valem iguais
  em qualquer conjunto (claro, `data-tone="dark"`, `data-tone` da campanha). Nada aqui depende de o
  fundo ser claro ou escuro.
- **Componentes usados** (todos existentes): `PageContainer`/`PageHeader`, `Breadcrumb`, `Card*`,
  `Button`, `Badge`, `Alert`, `Input`, `Checkbox`, `Radio`/`RadioGroup` (variante `card`),
  `DropdownMenu`, `ImageUpload` (`aspect="logo"`), `Skeleton`, `Spinner`, `useConfirm`
  (`ConfirmProvider`), `Modal`, toasts `sonner`, `EmailNoticeBanner`. Ícones FontAwesome
  (free-solid + free-brands).
- Padrões de base: `components.md` §0 (foco `outline-ring`, alvo ≥ 44 px, `motion-safe:`), §18
  (sidebar), §21 (público), §23 (`ImageUpload`), §25 (passo Aparência), §35.3 (aviso de e-mail) e
  `campaign-page-layout.md` (grid da página pública).
- **Status: aguardando revisão** (bloqueia o frontend de US1 e T027/T028).

---

## 1. Direção visual

**"Ficha da marca"**: a marca é um cadastro de identidade, não uma campanha. As telas seguem o
painel (cartões `surface`, títulos Fredoka, texto Figtree) com um único sotaque próprio: **o logo da
marca sempre num "porta-retrato" neutro** (`rounded-lg border border-border bg-surface p-1`,
`object-contain`), para que logos transparentes, claros ou escuros fiquem legíveis em qualquer
fundo, e **as redes sempre com o ícone oficial** (tile na cor da plataforma no painel; ícone neutro na
página pública, para não brigar com as cores do organizador).

Prioridades (`ui-ux-pro-max`): acessibilidade (rede nunca identificada só por ícone/cor: sempre nome
visível ou `aria-label`) → toque (todos os alvos ≥ 44 × 44 px) → clareza de regra (limite, troca de
marca bloqueada e "link precisa ser da marca" sempre explicados em texto, nunca só um botão
desabilitado) → layout.

---

## 2. Navegação: item "Marcas"

`frontend/src/Components/Header.tsx`, `PANEL_NAV`, grupo `campaigns`:

| Ordem | Item | Rota | Ícone | `match` |
|---|---|---|---|---|
| 1 | Painel | `/admin/dashboard` | `faGaugeHigh` | igual |
| **2** | **Marcas** (`layout.nav.brands`) | **`/brands`** | **`faBuilding`** | **`startsWith('/brands')`** |
| 3 | Campanhas | `/campaigns` | `faBullhorn` | igual |
| 4 | Nova campanha | `/campaigns/new` | `faPlus` | igual |

- "Marcas" vem antes de "Campanhas" porque a marca é a unidade acima da campanha.
- Mesmo item no drawer do celular e na sidebar recolhida (o `title` já sai de `labelKey`). Nenhuma
  classe nova: item ativo segue `components.md` §18.1 (barra âmbar + fundo + peso).
- Rotas novas dentro de `RequireAuth`: `/brands`, `/brands/new`, `/brands/:brandId`.
- Título do documento: `Marcas | {site}`, `Nova marca | {site}`, `{nome da marca} | {site}`.

---

## 3. Catálogo de redes (fonte única do frontend)

A ordem, o nome, os domínios e `contentUrlHasProfile` vêm de `GET api/Brand/networks` (R2). O
frontend só acrescenta ícone, token de cor e placeholder (mapa estático por `network`, em
`Services/brandNetworkCatalog.ts` ou dentro de `entryActionCatalog.ts`; reaproveitar os mesmos
ícones do catálogo de tarefas).

| `network` | Rede | Ícone | Token (`--color-platform-*`) | Placeholder |
|---|---|---|---|---|
| 1 | Instagram | `faInstagram` | `instagram` | `https://www.instagram.com/suamarca/` ou `@suamarca` |
| 2 | Facebook | `faFacebook` | `facebook` | `https://www.facebook.com/suamarca` |
| 3 | X | `faXTwitter` | `x` | `https://x.com/suamarca` |
| 4 | TikTok | `faTiktok` | `tiktok` | `https://www.tiktok.com/@suamarca` |
| 5 | YouTube | `faYoutube` | `youtube` | `https://www.youtube.com/@suamarca` |
| 6 | LinkedIn | `faLinkedin` | `linkedin` | `https://www.linkedin.com/company/suamarca` |
| 7 | Threads | `faThreads` | `threads` | `https://www.threads.net/@suamarca` |
| 8 | Pinterest | `faPinterest` | `pinterest` | `https://www.pinterest.com/suamarca` |
| 9 | Twitch | `faTwitch` | `twitch` | `https://www.twitch.tv/suamarca` |
| 10 | Telegram | `faTelegram` | `telegram` | `https://t.me/suamarca` |
| 11 | Discord | `faDiscord` | `discord` | `https://discord.gg/convite` |
| 12 | Spotify | `faSpotify` | `spotify` | `https://open.spotify.com/artist/…` |
| 13 | SoundCloud | `faSoundcloud` | `soundcloud` | `https://soundcloud.com/suamarca` |
| 14 | Bluesky | `faBluesky` | `bluesky` | `https://bsky.app/profile/suamarca.bsky.social` |
| 15 | Kick | `faVideo` (solid; não há glifo oficial) | `kick` | `https://kick.com/suamarca` |
| 16 | Reddit | `faReddit` | `reddit` | `https://www.reddit.com/r/suamarca` |
| 17 | Snapchat | `faSnapchat` | `snapchat` | `https://www.snapchat.com/add/suamarca` |
| 18 | Tumblr | `faTumblr` | `tumblr` | `https://suamarca.tumblr.com` |
| 19 | Medium | `faMedium` | `medium` | `https://medium.com/@suamarca` |
| 20 | Substack | `faNewspaper` (solid) | `substack` | `https://suamarca.substack.com` |
| 21 | Patreon | `faPatreon` | `patreon` | `https://www.patreon.com/suamarca` |
| 22 | Vimeo | `faVimeoV` | `vimeo` | `https://vimeo.com/suamarca` |
| 23 | Bandcamp | `faBandcamp` | `bandcamp` | `https://suamarca.bandcamp.com` |
| 24 | Steam | `faSteam` | `steam` | `https://store.steampowered.com/app/…` |
| 25 | Etsy | `faEtsy` | `etsy` | `https://www.etsy.com/shop/suamarca` |
| 26 | eBay | `faEbay` | `ebay` | `https://www.ebay.com/str/suamarca` |
| 27 | Goodreads | `faGoodreads` | `goodreads` | `https://www.goodreads.com/author/show/…` |
| 99 | Link extra | `faLink` (solid) | — (tile `bg-muted text-muted-foreground`) | `https://apps.apple.com/app/id…` |

**Tile de rede** (painel, `BrandNetworkTile`): `grid size-9 shrink-0 place-items-center rounded-md`
com `style={{ background: var(--color-platform-<k>), color: var(--color-platform-<k>-ink) }}` (mesma
função `entryActionTileStyle`; a tinta já tem ≥ 3:1, SC 1.4.11). Sempre `aria-hidden`: o nome da rede
está no texto ao lado. Instagram usa aqui a cor de plataforma (no catálogo de tarefas ele usa
`primary`; na marca ele é uma rede como as outras).

---

## 4. Lista de marcas `/brands`

### 4.1 Estrutura

`PageContainer` (`default`) + `py-6 lg:py-8`, coluna única `flex flex-col gap-6`.

```
┌ PageHeader ───────────────────────────────────────────────────────────────────────┐
│ Marcas                                        [▮▮▮▯▯ 3 de 10 marcas] [+ Nova marca]│
│ Cada marca reúne o logo, o site, o e-mail e as redes usados nas suas campanhas.    │
└────────────────────────────────────────────────────────────────────────────────────┘
(Alert warning de limite, só com count ≥ max)
┌ Card ──────────────┐ ┌ Card ──────────────┐ ┌ Card ──────────────┐
│ [logo] Pontua      │ │ [P]  Padaria Sol   │ │ [logo] Loja X      │
│        pontua.app  │ │      sem site      │ │        lojax.com   │
│ 📣 3 campanhas     │ │ 📣 Nenhuma campanha│ │ 📣 1 campanha      │
│ ◎ ◎ ◎ ◎ +2        │ │ Nenhuma rede       │ │ ◎ ◎               │
│ [Editar]      [⋮]  │ │ [Editar]      [⋮]  │ │ [Editar]      [⋮]  │
└────────────────────┘ └────────────────────┘ └────────────────────┘
```

Grade: `grid gap-4 sm:grid-cols-2 xl:grid-cols-3` (lista `<ul role="list">`, cada cartão um `<li>`).
Celular (< 640 px): uma coluna; as ações do `PageHeader` quebram linha e o botão vira `fullWidth`
abaixo de `sm`.

### 4.2 Indicador de uso "X de 10 marcas"

Nas `actions` do `PageHeader`, antes do botão:

- `<p class="flex items-center gap-2 text-sm text-muted-foreground" id="brand-usage">` com o texto
  "**3** de 10 marcas" (`tabular-nums`, número em `font-semibold text-foreground`).
- Barra decorativa `aria-hidden` `h-1.5 w-20 overflow-hidden rounded-full bg-muted` com o
  preenchimento `bg-secondary` na largura `count/max` (no limite: `bg-warning`). A informação está
  no texto; a barra só reforça.
- `max` vem de `GET api/Brand/list` (`count`, `max`); nunca fixar 10 no código.

### 4.3 Botão "Nova marca"

- `Button variant="primary"` + `faPlus`, link para `/brands/new`.
- **No limite** (`count >= max`): o botão continua **focável** com `aria-disabled="true"` (sem
  `disabled` nativo, para não sumir da tabulação), classes de desabilitado (`opacity-50`
  `cursor-not-allowed`), `onClick` sem efeito e `aria-describedby="brand-limit-note"`. Abaixo do
  `PageHeader`, `Alert variant="warning"` com `id="brand-limit-note"`:
  **"Você chegou ao limite de 10 marcas."** "Exclua uma marca sem campanhas para cadastrar outra.
  Você continua podendo criar quantas campanhas quiser nas marcas que já tem."
- Também no limite, um `title` não basta (não é lido no toque): a explicação é sempre o Alert.

### 4.4 Cartão da marca (`BrandCard`)

`Card` (`default`) `as="article"` `aria-labelledby="brand-{id}-name"`, `flex h-full flex-col gap-4 p-5`.

| Parte | Especificação |
|---|---|
| Logo | porta-retrato `size-14 shrink-0 rounded-lg border border-border bg-surface p-1` com `<img alt="" class="size-full object-contain">`. Sem logo: inicial `grid size-14 place-items-center rounded-lg bg-accent font-display text-2xl font-bold text-accent-foreground` (`aria-hidden`) |
| Nome | `h2 id="brand-{id}-name"` `font-display text-lg font-semibold break-words line-clamp-2`, dentro de um `<Link to="/brands/{id}">` com `text-foreground hover:underline` + foco `outline-ring` |
| Site | host sem `www.` (`pontua.app`) em `text-sm text-muted-foreground truncate`; sem site: "Sem site" no mesmo estilo. Não é link aqui (o link útil é o da página pública) |
| Campanhas | `flex items-center gap-2 text-sm` com `faBullhorn text-muted-foreground` + "3 campanhas" / "1 campanha" / "Nenhuma campanha" (plural i18next) |
| Redes | `<ul aria-label="Redes de {nome}" class="flex flex-wrap gap-1.5">`: até 6 mini-tiles `size-7 rounded-md` (cor de plataforma, ícone `text-sm`), cada `<li>` com o nome em `sr-only`; acima de 6, um `li` `grid size-7 place-items-center rounded-md bg-muted text-xs font-semibold text-muted-foreground` "+N" com `sr-only` "e mais N". Links extras contam como "Links extras (N)" no fim do `sr-only`. Sem redes: `text-sm text-muted-foreground` "Nenhuma rede cadastrada" |
| Ações (rodapé) | `mt-auto flex items-center justify-between gap-2 border-t border-border pt-4`: `Button asChild variant="outline" size="sm"` + `faPen` "Editar" (`aria-label` "Editar {nome}") e `DropdownMenu` com gatilho `Button variant="ghost" size="icon"` `faEllipsisVertical`, `aria-label` "Mais ações para {nome}" |

Itens do menu "Mais ações":

1. "Nova campanha com esta marca" (`faPlus`) → `/campaigns/new?brandId={id}` (pré-seleciona no
   construtor, §6.2).
2. separador
3. "Excluir marca" (`faTrashCan`, `destructive`) → §4.6.

### 4.5 Estados da lista

| Estado | Apresentação |
|---|---|
| Carregando | `PageHeader` real (sem o indicador de uso) + 3 cartões `Skeleton` (`h-56 rounded-lg`) na mesma grade; `aria-busy="true"` na lista e `Spinner` `sr-only` "Carregando marcas…" |
| Falha | `Alert variant="danger"` "Não foi possível carregar suas marcas." + `Button variant="outline" size="sm"` "Tentar de novo" (`faRotateRight`). O botão "Nova marca" fica oculto (sem `count` não se sabe o limite) |
| Vazio (0 marcas) | §4.7 |
| Com marcas | grade §4.4 |
| Limite atingido | grade + Alert §4.3 |

### 4.6 Excluir

- **Marca com campanhas** (`campaignCount > 0`): o item do menu continua habilitado (um item
  desabilitado do Radix é pulado pelo teclado e o usuário nunca descobre o motivo). Ele abre um
  `Modal` **informativo** (sem ação destrutiva): título "Não é possível excluir {nome}", texto
  "Esta marca tem 3 campanhas. Marcas com campanhas não podem ser excluídas, inclusive com campanhas
  encerradas ou em rascunho.", botão único `outline` "Entendi". Ícone `faCircleInfo text-info`.
- **Marca sem campanhas**: `useConfirm` destrutivo — título "Excluir a marca {nome}?", texto "O logo,
  o site, o e-mail e os perfis cadastrados serão apagados e você libera uma vaga no limite de
  marcas. Esta ação não pode ser desfeita.", botões "Cancelar" e `danger` "Excluir marca". Durante a
  chamada o botão fica `loading` ("Excluindo…").
- Sucesso: `toast.success("Marca excluída.")`, cartão sai da lista, `count` atualiza; foco vai para o
  nome do cartão seguinte (ou do anterior; sem cartões, para o `h1` da página, que tem
  `tabIndex={-1}`).
- Erro `BRAND_HAS_CAMPAIGNS` (409, corrida com outra aba): `toast.error` com o texto de
  `brands.errors.BRAND_HAS_CAMPAIGNS` e a lista é recarregada. `BRAND_NOT_FOUND`: toast "Esta marca
  não existe mais." + recarregar.

### 4.7 Estado vazio

`Card variant="highlight"` centralizado `mx-auto flex max-w-xl flex-col items-center gap-4 p-8
text-center`:

- ícone `faBuilding` em `grid size-14 place-items-center rounded-full bg-accent text-accent-foreground
  shadow-pop-sm` (`aria-hidden`);
- `h2` `font-display text-xl font-semibold` "Cadastre sua primeira marca";
- texto `text-muted-foreground max-w-prose`: "A marca guarda o logo, o site, o e-mail de contato e os
  perfis nas redes sociais. Toda campanha pertence a uma marca e usa esses dados.";
- `Button variant="primary" size="lg"` `faPlus` "Nova marca";
- nota `text-sm text-muted-foreground`: "Você pode ter até {max} marcas e criar quantas campanhas
  quiser em cada uma."

---

## 5. Formulário `/brands/new` e `/brands/:brandId`

### 5.1 Estrutura

`PageContainer variant="narrow"` (o formulário é uma coluna de leitura) + `py-6 lg:py-8`.
`PageHeader` com `Breadcrumb` "Marcas › Nova marca" (ou "Marcas › {nome}"), título "Nova marca" /
"Editar marca", descrição "Os dados da marca aparecem em todas as campanhas dela. Mudanças valem na
hora para todas."

Um `<form noValidate>` com 4 `Card`s em `flex flex-col gap-6`, cada um `as="section"` com
`CardHeader` (`CardTitle as="h2"` + `CardDescription`):

```
┌ Identidade ───────────────────────────────────────────────┐
│ Nome da marca *                          [Pontua        ] │
│ Logo                                     [ ImageUpload  ] │
└───────────────────────────────────────────────────────────┘
┌ Site e contato ───────────────────────────────────────────┐
│ Site (opcional)          [🌐 https://pontua.app        ] │
│ E-mail de contato (opc.) [✉ contato@pontua.app         ] │
│ [✓] Mostrar o e-mail na página pública das campanhas      │
└───────────────────────────────────────────────────────────┘
┌ Perfis nas redes sociais ─────────────────────────────────┐
│ [■ Instagram] [https://www.instagram.com/pontua/ ] [🗑]   │
│ [■ TikTok   ] [https://www.tiktok.com/@pontua    ] [🗑]   │
│ [+ Adicionar perfil ▾]                     2 de 27 redes  │
└───────────────────────────────────────────────────────────┘
┌ Links extras ─────────────────────────────────────────────┐
│ Rótulo [App Store    ]  Endereço [https://apps.apple…] [🗑]│
│ [+ Adicionar link]                             1 de 10    │
└───────────────────────────────────────────────────────────┘
                                   [Cancelar] [Salvar marca]
(edição) Zona de exclusão: [Excluir marca]
```

Barra de ações no fim do formulário: `flex flex-col-reverse gap-2 sm:flex-row sm:justify-end`,
`Button variant="outline"` "Cancelar" (volta para `/brands`, ou fecha o fluxo `from=builder`, §5.9)
e `Button variant="primary" type="submit"` "Salvar marca" (`loading` "Salvando…"). Em edição, abaixo,
separado por `border-t border-border pt-6`: `Button variant="ghost"` com `text-danger` `faTrashCan`
"Excluir marca" (mesmo fluxo do §4.6).

### 5.2 Identidade

- **Nome**: `Input` obrigatório, `maxLength={120}`, `autoComplete="organization"`, contador
  `text-xs text-muted-foreground tabular-nums` "{n}/120" (`aria-live="off"`; o leitor ouve o limite
  pela dica). Dica: "O nome aparece na página pública e nos e-mails aos participantes." Erro vazio:
  "Informe o nome da marca."
- **Logo**: `ImageUpload aspect="logo"` (`components.md` §23, mesmos estados, mesmo `POST
  api/image/campaign`, JPG/PNG/GIF/WEBP ≤ 5 MB, sem campo de URL). Rótulo "Logo", opcional, dica "PNG
  com fundo transparente fica melhor. Aparece no topo da página da campanha, no widget e na lista de
  marcas." O `Salvar marca` fica bloqueado (`aria-disabled` + nota "Aguarde o envio da imagem")
  enquanto o upload está em andamento, como no construtor.

### 5.3 Site e contato

- **Site**: `Input type="url" inputMode="url" autoComplete="url"` com `leftAddon` `faGlobe`,
  `font-mono`, opcional, `maxLength={500}`. Dica: "Endereço completo, com https://. Tarefas como
  Visitar o site e Deixar comentário no blog só aceitam links deste domínio." Ao sair do campo, se
  faltar o esquema, prefixar `https://` (só quando o texto parece um domínio).
  Erro: "Informe um endereço completo, começando com https://."
- **E-mail de contato**: `Input type="email" autoComplete="email"` com `faEnvelope`, opcional,
  `maxLength={260}`. Dica: "Usado como resposta dos e-mails enviados aos participantes."
  Erro: "Informe um e-mail válido."
- **Mostrar na página pública**: `Checkbox` (não há `Switch` em `Components/ui/` e o significado é um
  opt-in simples; não criar primitivo novo) com rótulo "Mostrar o e-mail na página pública das
  campanhas" e descrição "Os participantes poderão ver e copiar este e-mail." Fica `disabled` com o
  e-mail vazio, e a descrição troca para "Preencha o e-mail de contato para poder mostrá-lo." (o
  valor salvo vira `false`).

### 5.4 Perfis nas redes sociais

`CardDescription`: "Um perfil por rede. As tarefas de seguir, curtir, inscrever-se e visitar usam
estes perfis, e a página pública mostra os ícones."

**Linha de perfil** (`<li>` numa `<ul class="flex flex-col gap-3">`, ordem de adição; o servidor
devolve na mesma ordem):

```
<li class="flex items-start gap-3">
  [tile size-9 mt-7 (aria-hidden)]
  <Input class="min-w-0 flex-1 font-mono" label="{Rede}" type="url" … />   ← rótulo visível = nome da rede
  <Button variant="ghost" size="icon" class="mt-6" aria-label="Remover perfil de {Rede}">faTrashCan</Button>
</li>
```

- Celular: igual (o tile é pequeno; o `Input` ocupa o resto). Sem rolagem horizontal a 320 px.
- Placeholder por rede (§3). Instagram aceita `@usuario` e normaliza ao sair do campo para
  `https://www.instagram.com/usuario/` (mesma regra do `InstagramFields`), com anúncio `aria-live`
  "Perfil ajustado para {url}".
- **Validação local por domínio** (com `domains` de `api/Brand/networks`, ao sair do campo e ao
  salvar): URL http(s) cujo host (sem `www.`/`m.`, minúsculas) é um dos domínios ou subdomínio
  deles. Erro: "Este endereço não é do {Rede}. Use um link de {domínios}." Vazio: "Informe o
  endereço do perfil ou remova a linha." O servidor continua sendo a fonte da verdade
  (`INVALID_BRAND_PROFILE`).

**Adicionar perfil**: `DropdownMenu` com gatilho `Button variant="outline" size="sm"` `faPlus`
"Adicionar perfil" + `faChevronDown`. Itens: **só as redes ainda não adicionadas**, na ordem do §3,
cada uma com o tile `size-7` como `icon` e o nome como `label`; o Radix dá navegação por setas e
busca por letra digitada (typeahead), o que resolve 27 itens sem campo de busca. O conteúdo do menu
tem `max-h-80 overflow-y-auto`. Com as 27 redes adicionadas, o botão some e fica o texto "Todas as
redes foram adicionadas." Ao lado, `text-xs text-muted-foreground tabular-nums` "{n} de 27 redes".

**Foco e anúncios**:

- Ao escolher uma rede, a linha nova entra no fim e o foco vai para o `Input` dela; `aria-live`
  "Perfil de {Rede} adicionado."
- Ao remover, o foco vai para o `Input` da linha seguinte (ou da anterior; sem linhas, para o botão
  "Adicionar perfil"); `aria-live` "Perfil de {Rede} removido."
- Estado sem perfis: `text-sm text-muted-foreground` "Nenhuma rede cadastrada ainda." acima do botão.

**Parâmetro `?add={network}`** (atalho vindo do construtor, §9.3): ao abrir o formulário, se a rede
ainda não existe, a linha já entra vazia, a página rola até ela e o foco fica no `Input`.

### 5.5 Links extras

`CardDescription`: "Páginas que não são do seu site nem de uma rede social: App Store, Google Play,
página de avaliação, Eventbrite. Tarefas como Baixar o app e Deixar avaliação só aceitam links do
site da marca ou desta lista."

Linha: `grid gap-3 @md:grid-cols-[minmax(0,14rem)_minmax(0,1fr)_auto]` (container query no card;
abaixo de `@md` empilha rótulo e endereço e o botão de remover vai para a direita do rótulo):

- `Input` "Rótulo" obrigatório, `maxLength={80}`, placeholder "App Store". Erro: "Informe um rótulo
  (até 80 caracteres)."
- `Input` "Endereço" `type="url"`, `font-mono`, placeholder `https://apps.apple.com/app/id…`. Erro:
  "Informe um endereço completo, começando com https://."
- Remover: `Button variant="ghost" size="icon"` `aria-label` "Remover o link {rótulo}" (sem rótulo:
  "Remover o link {n}").

"Adicionar link": `Button variant="outline" size="sm"` `faPlus`. Com 10 links: `aria-disabled` +
texto ao lado "Limite de 10 links extras." (o texto explica; o botão continua focável). Contador
"{n} de 10". Foco e anúncios iguais aos do §5.4 ("Link adicionado." / "Link {rótulo} removido.").

### 5.6 Erros por campo e no envio

- Validação local no `submit`: todos os campos marcados; foco no **primeiro inválido**; `Alert
  variant="danger"` no topo do formulário com `role="alert"`: "Corrija os campos destacados para
  salvar." + lista de links-âncora para cada campo com erro (cada link foca o campo).
- Cada campo com erro: `aria-invalid="true"` + mensagem com `id` ligada por `aria-describedby` (já é
  o comportamento de `Input`/`Field`).
- Erros do servidor por `code` (§11). Erros de validação genéricos (`erros[]` sem `code`) vão para o
  mesmo `Alert` do topo, um item por mensagem.
- Sucesso: `toast.success("Marca salva.")`; em criação, navega para `/brands` (ou, com
  `from=builder`, fica na página: §5.9); em edição, permanece no formulário com os dados devolvidos.

### 5.7 `BRAND_PROFILE_IN_USE` (409)

Acontece quando o organizador removeu um perfil (ou link extra) que alguma tarefa usa. O formulário
**mantém** a edição do usuário e mostra, no topo do card "Perfis nas redes sociais" (ou "Links
extras", conforme a rede removida, quando o servidor informar), um `Alert variant="danger"`
`role="alert"`, recebendo o foco (`tabIndex={-1}`):

> **Este perfil está em uso.** Tarefas destas campanhas usam o perfil que você removeu. Troque ou
> remova essas tarefas antes de tirar o perfil da marca.
> - [Campanha de Natal](/campaigns/12/edit) ↗
> - [Sorteio de aniversário](/campaigns/18/edit) ↗
>
> [Desfazer remoção]

- Os links abrem o construtor da campanha em nova aba (`target="_blank" rel="noopener"`, `faArrowUpRightFromSquare`
  + `sr-only` "(abre em nova aba)"), para não perder a edição da marca.
- "Desfazer remoção" (`Button variant="outline" size="sm"`, `faRotateLeft`) devolve à lista os
  perfis/links removidos desde o último salvamento, na posição original, e foca o primeiro deles.

### 5.8 Estados da página do formulário

| Estado | Apresentação |
|---|---|
| Carregando (edição) | `PageHeader` com título `Skeleton` + 4 cards `Skeleton` (`h-40`) |
| Marca inexistente / de outra conta (404) | `Alert variant="warning"` "Esta marca não existe ou foi excluída." + `Button outline` "Voltar para Marcas" |
| Falha ao carregar | `Alert danger` "Não foi possível carregar a marca." + "Tentar de novo" |
| `/brands/new` no limite (`count >= max` na carga) | sem formulário: `Alert variant="warning"` com o texto de §4.3 + `Button outline` `faArrowLeft` "Voltar para Marcas" |
| `/brands/new` com e-mail não confirmado | §5.10 |
| Salvando | botão `loading`; campos continuam editáveis, mas o `submit` repetido é ignorado; `aria-busy` no `form` |

### 5.9 Fluxo vindo do construtor (`?from=builder`)

O construtor guarda o estado em memória, então todos os atalhos dele para marcas **abrem em nova
aba** (§6, §7, §9). Com `from=builder` na URL:

- após salvar, a página **não** navega: mostra `Alert variant="success"` no topo, com foco: "Marca
  salva. Volte para a aba do construtor: a lista de marcas é atualizada sozinha." e o botão
  "Cancelar" vira "Fechar" (chama `window.close()`; se a aba não puder ser fechada, navega para
  `/brands`).
- o construtor **recarrega a lista de marcas** ao voltar a ter foco (`visibilitychange` →
  `visible`, com no máximo uma recarga a cada 5 s) e oferece também um botão "Atualizar marcas"
  (`faRotateRight`) para quem usa leitor de tela; após recarregar, `aria-live` "Lista de marcas
  atualizada.".

### 5.10 Conta sem e-mail confirmado

Criar marca exige e-mail confirmado (403 `EMAIL_NOT_CONFIRMED`). Reaproveitar o aviso de
`Pages/CampaignBuilderPage/EmailRequiredNotice.tsx`: **extrair** para um componente compartilhado
(ex.: `Components/EmailRequiredNotice.tsx`) com props `pageTitle`, `breadcrumbItems`, `description`,
`title`, `text`, `backTo`, `backLabel`, mantendo idênticos o `EmailNoticeBanner` (reenviar, limite de
reenvio), "Já confirmei" e o desbloqueio por outra aba. Em `/brands/new`, quando
`user.emailConfirmedAt` é nulo, a página mostra só esse aviso, com os textos `brands.emailRequired.*`
(§14). A lista `/brands` não muda (o banner global do painel já avisa); se o 403 vier no envio
(confirmação revogada em outra sessão), trocar o formulário pelo aviso sem perder o que foi digitado
(o estado do formulário continua montado em `hidden`).

---

## 6. Construtor: passo Básico — seletor de marca

### 6.1 Posição e forma

Primeiro campo do passo Básico, **antes do Título** (a marca define de quem é a campanha).
`RadioGroup` (`fieldset` + `legend` "Marca", sem asterisco: no projeto só o opcional é marcado),
variante `card` do `Radio`, em `grid gap-2 @xl/form:grid-cols-2`. Até 10 marcas cabem sem busca, por
isso **não** usar `Select` nativo (não mostra logo).

Cada opção (`Radio variant="card"`):

```
( ) [logo 40] Pontua                     ✓
              pontua.app · 3 campanhas
```

- porta-retrato `size-10 rounded-md border border-border bg-surface p-0.5` (ou inicial `bg-accent`);
- título `text-sm font-semibold break-words`, descrição `text-xs text-muted-foreground` "{host} ·
  {n} campanhas" (sem site: só as campanhas);
- marcado: `has-[:checked]:border-primary has-[:checked]:bg-primary-subtle` + `faCircleCheck
  text-primary` (forma + borda + fundo, não só cor), como os cartões de tipo de campanha.

Abaixo do grupo, `flex flex-wrap gap-x-4 gap-y-1 text-sm`: links "Nova marca" (só se `count < max`)
→ `/brands/new?from=builder` e "Gerenciar marcas" → `/brands`, ambos `text-link underline` com
`target="_blank"`, `faArrowUpRightFromSquare` e `sr-only` "(abre em nova aba)"; e o botão `ghost sm`
"Atualizar marcas" (§5.9).

Dica do grupo (`id` ligado por `aria-describedby` no `fieldset`): "O logo, o site, o e-mail e as
redes da campanha vêm da marca."

### 6.2 Regras de seleção

| Caso | Comportamento |
|---|---|
| Campanha nova, 1 marca | já vem marcada |
| Campanha nova, `?brandId=` (vindo da lista) | essa marca vem marcada (se for do dono; senão, ignora) |
| Campanha nova, várias marcas | nenhuma marcada; "Próximo" valida: erro do grupo "Escolha a marca da campanha." (foco no primeiro rádio) |
| Rascunho sem participantes | troca livre; ao trocar, ver §6.4 |
| Publicada ou com participantes | bloqueada (§6.3) |
| Duplicada | mantém a marca da original (troca livre se a cópia for rascunho) |

### 6.3 Troca bloqueada

Quando a campanha já foi publicada alguma vez ou tem participantes, o grupo de rádios é substituído
por um resumo **somente leitura** (não é um rádio desabilitado, que é ruim de ler):

```
Marca
┌──────────────────────────────────────────────────────────┐
│ [logo] Pontua                        [🔒 Fixa]           │
│        pontua.app                                        │
│ A marca não pode mais ser trocada porque a campanha já   │
│ foi publicada ou tem participantes.   Editar marca ↗     │
└──────────────────────────────────────────────────────────┘
```

`div` `rounded-md border border-border bg-surface-2 p-3` com `Badge variant="neutral"
icon={faLock}` "Fixa", texto `text-sm text-muted-foreground` e o link "Editar marca" (nova aba,
`/brands/{id}?from=builder`). Se o servidor devolver `BRAND_CHANGE_NOT_ALLOWED` (409) num salvamento,
a seleção volta para a marca anterior, o passo muda para este resumo e aparece `toast.error` com o
mesmo texto.

### 6.4 Trocar de marca num rascunho com tarefas

Depois da troca, conferir as tarefas "Perfil da marca" (§9) contra a nova marca. Se faltar algum
perfil, mostrar abaixo do grupo `Alert variant="warning"` (`aria-live="polite"`):
"**A marca {nome} não tem perfil de Instagram e TikTok.** 2 tarefas usam esses perfis. Adicione os
perfis na marca ou ajuste as tarefas no passo Como pontuar." com o link "Editar marca ↗". O passo de
tarefas marca essas tarefas como inválidas (§9.3); o salvamento é recusado pelo servidor com
`BRAND_PROFILE_MISSING` até resolver.

### 6.5 Estados do seletor

| Estado | Apresentação |
|---|---|
| Carregando | 2 `Skeleton` `h-16 rounded-md` na grade, `aria-busy` no `fieldset` |
| Falha | `Alert danger` "Não foi possível carregar suas marcas." + "Tentar de novo"; "Próximo" bloqueado com o erro do grupo |
| **Sem marcas** | no lugar dos rádios, bloco `flex flex-col items-start gap-3 rounded-md border border-dashed border-input bg-surface-2 p-4`: `faBuilding` em `size-10 rounded-full bg-accent text-accent-foreground`, título `text-sm font-semibold` "Você ainda não tem marcas", texto "Toda campanha pertence a uma marca. Cadastre a primeira para continuar: esta página continua aberta.", `Button variant="primary" size="sm"` `faPlus` "Cadastrar marca" (`asChild`, link `/brands/new?from=builder` em nova aba) e "Atualizar marcas". Se `/brands/new` estiver bloqueado por e-mail, o aviso aparece lá (§5.10) |

### 6.6 Faixa de origem nos outros passos

No topo do passo "Como pontuar" (e só nele), uma linha `flex items-center gap-2 rounded-md
bg-surface-2 px-3 py-2 text-sm`: porta-retrato `size-6`, "Perfis e links vêm da marca **{nome}**." e
o link "Editar marca ↗" (nova aba). Sem marca escolhida: `Alert warning` "Escolha a marca no passo
Básico para configurar as tarefas." + `Button ghost sm` "Ir para Básico".

---

## 7. Construtor: passo Aparência — logo da marca

O `ImageUpload aspect="logo"` da campanha **sai** (`components.md` §25, grade de Imagens). No lugar,
na mesma célula da grade (`@xl/form:grid-cols-2`, ao lado da Imagem de capa), um bloco somente
leitura com o mesmo tamanho visual do `ImageUpload` de logo:

```
Logo
┌──────────────────────────────────────────┐
│ [   logo da marca 96×96 object-contain ] │
│ O logo vem da marca Pontua.              │
│ [✎ Editar marca ↗]                       │
└──────────────────────────────────────────┘
```

- Rótulo `span` `text-sm font-semibold` "Logo" + contêiner `flex flex-col gap-3 rounded-md border
  border-border bg-surface-2 p-4 @sm:flex-row @sm:items-center` (mesmo `@container` do
  `ImageUpload`).
- Moldura `size-24 rounded-lg border border-border bg-surface p-1` com `<img alt="Logo da marca {nome}">`
  (aqui o logo é o conteúdo do bloco, então tem `alt`).
- Texto `text-sm text-muted-foreground`; `Button variant="outline" size="sm"` `faPen` "Editar marca"
  (nova aba, `/brands/{id}?from=builder`, `sr-only` "(abre em nova aba)").

| Caso | Texto e ação |
|---|---|
| Marca com logo | "O logo vem da marca {nome}." + "Editar marca" |
| Marca sem logo, campanha sem logo legado | moldura com a inicial (`bg-accent`), "A marca {nome} não tem logo. A página mostra a inicial." + "Adicionar logo na marca" |
| Marca sem logo, campanha com logo legado | moldura com o logo antigo, "Este é o logo antigo da campanha. Quando a marca {nome} tiver logo, ele passa a valer." + "Adicionar logo na marca" |
| Sem marca | "Escolha a marca no passo Básico." + `Button ghost sm` "Ir para Básico" |

O preview usa o logo resolvido (`brand.logo ?? campaign.logo` legado), igual à página pública. O
`logoImage` deixa de ser enviado no `update` (o servidor ignora, R5).

---

## 8. Construtor: passo Revisão

Primeira linha do resumo, antes do título: "Marca" → porta-retrato `size-8` + nome + host do site
(`text-muted-foreground`) e o botão `ghost sm` "Editar" que leva ao passo Básico (mesmo padrão das
outras linhas da revisão). Sem marca: linha com `Badge variant="danger"` "Obrigatória" e "Escolha a
marca" (bloqueia publicar, como os outros obrigatórios). Na lista de tarefas da revisão, a tarefa de
perfil mostra "Perfil da marca · instagram.com/pontua" (§9.5).

---

## 9. Tarefas: "Perfil da marca" × "Link de conteúdo"

### 9.1 Quais tipos têm o quê

| Grupo | Tipos | Campo |
|---|---|---|
| A. Rede com escolha | os tipos com rede de R2, exceto Instagram (9, 10, 11, 12, 13, 17, 18, 19, 20, 23, 26–33, 36–39, 41, 42, 45, 48) | escolha "Perfil da marca" (padrão) × "Link de conteúdo" |
| B. Site com escolha | 1 Visitar página | escolha "Site da marca" (padrão) × "Link de conteúdo" |
| C. Instagram perfil | 2 Seguir, 52 Visitar perfil | sempre perfil da marca, sem escolha |
| D. Instagram post | 53–56 | link do post (campo atual do `InstagramFields`) + regra da marca |
| E. Sem rede, com URL | 6 (com URL), 21, 24, 25, 34, 35, 40, 43, 44 | só "Link de conteúdo" (site da marca ou link extra) |
| F. Sem URL | 57 e os demais | sem mudança |

### 9.2 Escolha do destino (grupos A e B)

No lugar do `Input` de link (`EntryKindFields` → `urlInput`), um `RadioGroup` `legend` "Destino da
tarefa" com dois `Radio variant="card"` compactos (`p-3`, ícone `size-9`) em `grid gap-2
@md/form:grid-cols-2`:

| Valor | Ícone | Título | Descrição |
|---|---|---|---|
| `useBrandProfile = true` | tile da rede (§3) / `faGlobe` (tipo 1) | Perfil da marca / Site da marca | "Usa o perfil de {Rede} cadastrado na marca. Se ele mudar, a tarefa acompanha." / "Usa o site cadastrado na marca." |
| `useBrandProfile = false` | `faLink` | Link de conteúdo | "Um post, vídeo ou página específica da marca." |

Abaixo do grupo, conforme a escolha:

**Perfil da marca, com perfil cadastrado** — linha somente leitura que mostra a URL que será usada:

```
<div class="flex min-w-0 items-center gap-2 rounded-md border border-border bg-surface-2 px-3 py-2.5">
  [tile size-7]  <span class="truncate font-mono text-sm">https://www.instagram.com/pontua/</span>
  <a class="ml-auto … min-h-11" target="_blank">Abrir ↗<span class="sr-only"> (abre em nova aba)</span></a>
</div>
<p class="text-sm text-muted-foreground">Link usado na tarefa. Para mudar, edite a marca. ↗</p>
```

A URL completa também vai num `title` (truncada visualmente, inteira no DOM).

**Perfil da marca, sem perfil** — `Alert variant="warning"` no lugar da linha, com `id` ligado ao
`fieldset` por `aria-describedby`:

> **A marca {marca} não tem perfil de {Rede}.** Adicione o perfil na marca para salvar esta tarefa.
> [＋ Adicionar perfil de {Rede} na marca ↗]  [↻ Atualizar]

- O botão abre `/brands/{id}?from=builder&add={network}` em nova aba (§5.4); "Atualizar" recarrega a
  marca (também automático ao voltar à aba, §5.9).
- Até a primeira tentativa de salvar, é aviso (`warning`); ao salvar/avançar com a tarefa assim, a
  tarefa fica com erro (`aria-invalid` no `fieldset`, texto "Falta o perfil de {Rede} na marca.") e
  o resumo da tarefa recolhida mostra o selo de erro, como os outros campos obrigatórios. O
  servidor devolve `BRAND_PROFILE_MISSING` (com `network`) e o erro cai no mesmo lugar.
- Para o tipo 1 sem site: "A marca {marca} não tem site cadastrado." + "Adicionar site na marca ↗"
  (abre `/brands/{id}?from=builder`, foco no campo Site).

**Link de conteúdo** — o `Input` de URL atual (`type="url"`, `font-mono`, `faLink`, mesmo
placeholder por ação), com a **dica** dizendo de onde o link precisa ser:

| Situação (de `api/Brand/networks`) | Dica |
|---|---|
| Rede com `contentUrlHasProfile = true` e perfil cadastrado | "O link precisa ser de um conteúdo do perfil da marca: começar com {perfil}." |
| Rede com `contentUrlHasProfile = false` e perfil cadastrado | "O link precisa ser de {domínios}. A marca já tem o perfil de {Rede} cadastrado." |
| Rede sem perfil cadastrado | dica acima + o mesmo `Alert warning` de perfil ausente (o servidor exige o perfil também aqui) |
| Tipo 1 (site) | "O link precisa ser do site da marca ({host}) ou de um dos links extras dela." |

Erro do servidor `URL_NOT_FROM_BRAND` → no próprio campo: "Este link não é da marca {marca}. Use
{regra da dica}." A validação local repete a regra para responder ao sair do campo (com os dados da
marca já carregados), sem bloquear se os dados da marca não estiverem disponíveis.

Novas tarefas começam em "Perfil da marca". Tarefas antigas (`useBrandProfile = false`, migradas)
abrem em "Link de conteúdo" com a URL salva; só são revalidadas ao serem editadas (R10).

### 9.3 Instagram (grupos C e D)

- **2 Seguir e 52 Visitar perfil**: o campo "Perfil do Instagram" do `InstagramFields` sai. No lugar,
  a mesma linha somente leitura do §9.2 (ou o `Alert` de perfil ausente), com o título `text-sm
  font-semibold` "Perfil do Instagram" e a nota "Esta tarefa sempre usa o perfil da marca." Sem
  `RadioGroup`.
- **53–56 (curtir, comentar, marcar amigos, compartilhar)**: o campo "Link do post" continua; a dica
  ganha a frase "O post precisa ser do Instagram da marca ({perfil})." e, se a marca não tem
  Instagram, aparece o `Alert` de perfil ausente.
- **57 Publicar post**: sem mudança (a menção ao perfil continua opcional e livre).

### 9.4 Grupo E (sem rede)

Sem escolha: o `Input` de URL com a dica "O link precisa ser do site da marca ({host}) ou de um dos
links extras dela (App Store, Google Play…)." Se a marca não tem site nem links extras: `Alert
warning` "A marca {marca} não tem site nem links extras. Cadastre o link desta página na marca para
usar esta tarefa." + "Adicionar link na marca ↗" (abre o formulário rolado até Links extras).

### 9.5 Resumo da tarefa recolhida (`entrySummary.ts`)

- Perfil da marca: "Perfil da marca · {host+caminho sem esquema}" (ex.: `instagram.com/pontua`); sem
  perfil: selo `Badge variant="danger"` "Falta perfil na marca".
- Link de conteúdo: o link como hoje.

### 9.6 Preview

A tarefa de perfil aparece no preview com o `targetUrl` resolvido do perfil da marca selecionada
(`campaignPreviewModel.ts` resolve com os dados da marca em memória). Perfil ausente: a tarefa
aparece normalmente, sem link (o preview é `inert`).

---

## 10. Página pública e widget: bloco da marca

Dados: `campaign.brand` (`BrandPublic`: `name`, `logoImageUrl`, `websiteUrl`, `contactEmail` só se
autorizado, `profiles[] { network, url, label }`). `brand` nulo (legado) → nada muda na página.

### 10.1 Header da página pública

O header atual (logo + título da campanha) passa a usar o logo resolvido (já vem em
`campaign.logoImageUrl`) e ganha a marca como segunda linha:

```
[logo]  Sorteio de aniversário        [Idioma]
        por Pontua
```

`flex min-w-0 flex-col`: título `truncate font-display text-lg font-bold leading-tight` + `truncate
text-xs text-muted-foreground` "por {marca}". O `img` do logo continua com `alt=""` (o nome está ao
lado). Cabe nos `h-16` atuais.

### 10.2 `BrandCard` público (página)

Seção nova **na coluna lateral (`aside`)**, depois de Ranking/Ganhadores e **antes do Regulamento**
(`campaign-page-layout.md` §4). Ordem do DOM igual em todas as faixas: no `compact` ela aparece
depois das tarefas, prêmios e ranking; no `split` fica na lateral. Nada de `order`, `fixed` ou
breakpoints de viewport (só `@…/page`).

```html
<section aria-labelledby="brand-title"
         class="rounded-xl border border-border bg-surface p-4 @sm/page:p-5">
  <div class="flex items-center gap-3">
    <!-- logo: porta-retrato size-12 rounded-lg border border-border bg-surface p-1, img alt="" -->
    <div class="min-w-0">
      <p class="text-xs font-semibold uppercase tracking-wide text-muted-foreground">Quem promove</p>
      <h2 id="brand-title" class="font-display text-lg font-semibold break-words">Pontua</h2>
    </div>
  </div>

  <ul class="mt-3 flex flex-col gap-1 text-sm">                  <!-- site e e-mail, se houver -->
    <li><a href="https://pontua.app" target="_blank" rel="noopener noreferrer"
           class="inline-flex min-h-11 items-center gap-2 text-link underline underline-offset-2 hover:text-link-hover focus-ring">
        <i fa-globe aria-hidden/> pontua.app<span class="sr-only"> (abre em nova aba)</span></a></li>
    <li><a href="mailto:contato@pontua.app" class="… mesmo estilo …"><i fa-envelope aria-hidden/> contato@pontua.app</a></li>
  </ul>

  <ul aria-label="Redes sociais de Pontua" class="mt-3 flex flex-wrap gap-2">   <!-- redes 1–27 -->
    <li><a href="…" target="_blank" rel="noopener noreferrer"
           aria-label="Instagram de Pontua (abre em nova aba)"
           class="grid size-11 place-items-center rounded-md border border-border bg-surface-2 text-foreground
                  hover:bg-muted focus-ring motion-safe:transition-colors">
        <i fa-instagram aria-hidden/></a></li>
  </ul>

  <ul aria-label="Outros links de Pontua" class="mt-3 flex flex-wrap gap-2">     <!-- links 99 -->
    <li><a href="…" target="_blank" rel="noopener noreferrer"
           class="inline-flex min-h-11 items-center gap-2 rounded-md border border-border bg-surface-2 px-3
                  text-sm font-medium text-foreground hover:bg-muted focus-ring">
        <i fa-link aria-hidden/> App Store<span class="sr-only"> (abre em nova aba)</span></a></li>
  </ul>
</section>
```

Regras:

- **Ícones neutros** (`bg-surface-2 text-foreground`), não as cores das plataformas: a página já tem
  a cor do organizador, e o ícone oficial basta para reconhecer a rede. Contraste: tokens neutros
  validados em tokens.md (≥ 4,5:1 para o glifo em claro e `data-tone="dark"`).
- Todo ícone de rede tem `aria-label` "{Rede} de {marca} (abre em nova aba)" e `title` "{Rede}"; o
  glifo é `aria-hidden`.
- Ordem: site, e-mail, redes (ordem do cadastro), links extras.
- O site mostra só o host sem `www.`; o `href` é a URL completa.
- O e-mail só aparece se `contactEmail` vier preenchido (o servidor já omite quando
  `show_contact_email = false`).
- **Quando não renderizar**: `brand` nulo, ou marca sem site, sem e-mail público e sem perfis (só
  nome e logo, que já estão no header). Evita cartão vazio.
- **Imagem de fundo da campanha**: o bloco é superfície sólida (`bg-surface`), como os outros cartões
  da lateral (`components.md` §24.3).
- **Estados da campanha**: aparece igual em aberta, agendada, pausada e encerrada.
- **Preview do construtor**: aparece com os dados da marca selecionada (em memória), faixa `compact`,
  `inert`.

### 10.3 Widget

Dentro do cartão do widget (`WidgetPage`), **antes** do rodapé "feito com", uma faixa compacta:

```
<section aria-label="Sobre Pontua" class="border-t border-border px-4 py-3">
  <p class="text-sm">por <span class="font-semibold">Pontua</span>
     · <a … text-link underline>pontua.app</a></p>
  <ul aria-label="Redes sociais de Pontua" class="mt-2 flex flex-wrap gap-2"> … mesmos ícones size-11 … </ul>
</section>
```

- E-mail público: linha `mailto:` igual à da página, depois do site.
- Links extras: não entram no widget (espaço); ficam na página pública.
- Mesmas regras de `aria-label`, nova aba e "quando não renderizar" do §10.2.
- O header do widget já mostra o logo resolvido; nada muda nele.

---

## 11. Erros por código (mensagens e onde aparecem)

Chaves `brands.errors.<CODE>` (fallback: `mensagem` do servidor; último recurso: "Algo deu errado.
Tente de novo.").

| Código | HTTP | Onde | Mensagem (pt) |
|---|---|---|---|
| `BRAND_LIMIT_REACHED` | 400 | formulário (Alert topo, foco) | "Você chegou ao limite de {max} marcas. Exclua uma marca sem campanhas para cadastrar outra." |
| `EMAIL_NOT_CONFIRMED` | 403 | formulário → aviso §5.10 | (textos `brands.emailRequired.*`) |
| `INVALID_BRAND_PROFILE` | 400 | campo do perfil (se identificável) ou Alert topo | "Um dos perfis não é válido. Confira se cada endereço é da rede escolhida." |
| `BRAND_PROFILE_IN_USE` | 409 | Alert do card de perfis/links §5.7 | "Este perfil está em uso. Tarefas destas campanhas usam o perfil que você removeu:" |
| `BRAND_HAS_CAMPAIGNS` | 409 | lista (toast) | "Esta marca tem campanhas e não pode ser excluída." |
| `BRAND_NOT_FOUND` | 404 | lista/formulário/construtor | "Esta marca não existe ou foi excluída." |
| `BRAND_REQUIRED` | 400 | construtor, grupo Marca | "Escolha a marca da campanha." |
| `BRAND_CHANGE_NOT_ALLOWED` | 409 | construtor §6.3 (toast + resumo) | "A marca não pode mais ser trocada porque a campanha já foi publicada ou tem participantes." |
| `BRAND_PROFILE_MISSING` | 400 | tarefa §9.2 | "A marca não tem perfil de {network}. Adicione o perfil na marca para salvar esta tarefa." |
| `URL_NOT_FROM_BRAND` | 400 | campo de link da tarefa §9.2 | "Este link não é da marca. Use um endereço do site, de um link extra ou do perfil da marca." |

---

## 12. Acessibilidade (WCAG 2.1 AA) — checklist

- [ ] Todo interativo com foco visível `outline-ring`; alvos ≥ 44 × 44 px (`Button sm` já é
  `min-h-11`; ícones de rede `size-11`; mini-tiles da lista são decorativos, não clicáveis).
- [ ] Rede nunca só por ícone/cor: nome visível (formulário, menu) ou `aria-label` (página pública);
  tiles e glifos `aria-hidden`.
- [ ] Botões desabilitados por regra (Nova marca no limite, Adicionar link no limite) usam
  `aria-disabled` + texto explicativo ligado por `aria-describedby`, continuam focáveis.
- [ ] Seletor de marca e "Destino da tarefa" são `fieldset`/`legend` com rádios nativos; erro do
  grupo ligado ao `fieldset`.
- [ ] Erros de campo com `aria-invalid` + `aria-describedby`; Alert de resumo com `role="alert"` e
  foco no primeiro campo inválido.
- [ ] Adicionar/remover perfil e link: foco gerido (§5.4) e anúncio `aria-live="polite"`.
- [ ] Links que abrem nova aba: ícone `faArrowUpRightFromSquare` (`aria-hidden`) + `sr-only` "(abre em
  nova aba)" (ou incluído no `aria-label`); `rel="noopener noreferrer"` nos links públicos.
- [ ] Logo: `alt=""` quando o nome está ao lado (header, cartões, `BrandCard`); `alt="Logo da marca
  {nome}"` no passo Aparência (o logo é o conteúdo).
- [ ] Mesma ordem de DOM em todas as larguras na página pública; nada de `order`.
- [ ] `motion-safe:` em transições; nada de animação de layout.
- [ ] Sem rolagem horizontal a 320 px (lista, formulário, construtor narrow, página pública, widget).
- [ ] Textos longos (nome da marca, URL) com `break-words`/`truncate` + valor completo no DOM ou no
  `title`.

---

## 13. Componentes, props e arquivos (para o `react-developer`)

| Peça | Arquivo sugerido | Compõe | Props principais |
|---|---|---|---|
| Item de menu | `Components/Header.tsx` | `PANEL_NAV` | — |
| `BrandListPage` | `Pages/BrandListPage/index.tsx` | `PageContainer`, `PageHeader`, `Card`, `DropdownMenu`, `useConfirm`, `Modal`, `Alert`, `Skeleton` | — |
| `BrandCard` (painel) | `Pages/BrandListPage/BrandCard.tsx` | `Card`, `Button`, `DropdownMenu` | `brand: BrandInfo`, `onDelete(brand)` |
| `BrandFormPage` | `Pages/BrandFormPage/index.tsx` | `Card`, `Input`, `ImageUpload`, `Checkbox`, `Button`, `Alert` | rota `:brandId?`, `?from=builder`, `?add=` |
| `BrandProfilesField` | `Pages/BrandFormPage/BrandProfilesField.tsx` | `DropdownMenu`, `Input`, `Button` | `value`, `onChange`, `networks`, `errors`, `focusNetwork?` |
| `BrandLinksField` | `Pages/BrandFormPage/BrandLinksField.tsx` | `Input`, `Button` | `value`, `onChange`, `max=10`, `errors` |
| `BrandNetworkTile` | `Components/BrandNetworkTile.tsx` | — | `network`, `size: 'sm' \| 'md'` |
| `BrandLogoFrame` | `Components/BrandLogoFrame.tsx` | — | `src?`, `name`, `size`, `alt?` (inicial quando sem `src`) |
| `EmailRequiredNotice` | `Components/EmailRequiredNotice.tsx` (extraído) | `EmailNoticeBanner` | textos e destino por props (§5.10) |
| Seletor de marca | `Pages/CampaignBuilderPage/steps/BrandPicker.tsx` (usado no `BasicStep`) | `RadioGroup`, `Radio variant="card"` | `brands`, `value`, `locked`, `onChange`, `onRefresh` |
| Logo da marca (Aparência) | `steps/AppearanceStep.tsx` | `BrandLogoFrame`, `Button` | — |
| Destino da tarefa | `steps/BrandTargetField.tsx` (usado por `EntryKindFields` e `InstagramFields`) | `RadioGroup`, `Input`, `Alert` | `item`, `brand`, `network`, `update`, `errorText` |
| `BrandPublicCard` | `Components/CampaignPageView/BrandPublicCard.tsx` | — | `brand: BrandPublic`, `variant: 'page' \| 'widget'` |

**Nenhum token, utilitário ou fonte nova.** `frontend/src/styles/theme.css` não muda.

---

## 14. Textos (pt) e sugestões en/es

### 14.1 Chaves principais (pt / en / es)

| Chave | pt | en | es |
|---|---|---|---|
| `layout.nav.brands` | Marcas | Brands | Marcas |
| `brands.title` | Marcas | Brands | Marcas |
| `brands.description` | Cada marca reúne o logo, o site, o e-mail e as redes usados nas suas campanhas. | Each brand holds the logo, website, e-mail and social profiles used in your campaigns. | Cada marca reúne el logo, el sitio, el correo y las redes que usan tus campañas. |
| `brands.usage` | {{count}} de {{max}} marcas | {{count}} of {{max}} brands | {{count}} de {{max}} marcas |
| `brands.new` | Nova marca | New brand | Nueva marca |
| `brands.limit.title` | Você chegou ao limite de {{max}} marcas. | You have reached the limit of {{max}} brands. | Llegaste al límite de {{max}} marcas. |
| `brands.limit.text` | Exclua uma marca sem campanhas para cadastrar outra. Você continua podendo criar quantas campanhas quiser nas marcas que já tem. | Delete a brand with no campaigns to add another one. You can still create as many campaigns as you want in your current brands. | Elimina una marca sin campañas para crear otra. Puedes seguir creando todas las campañas que quieras en tus marcas actuales. |
| `brands.empty.title` | Cadastre sua primeira marca | Add your first brand | Crea tu primera marca |
| `brands.empty.text` | A marca guarda o logo, o site, o e-mail de contato e os perfis nas redes sociais. Toda campanha pertence a uma marca e usa esses dados. | A brand stores the logo, website, contact e-mail and social profiles. Every campaign belongs to a brand and uses this data. | La marca guarda el logo, el sitio, el correo de contacto y los perfiles en redes sociales. Toda campaña pertenece a una marca y usa estos datos. |
| `brands.campaignCount` (plural) | {{count}} campanha / {{count}} campanhas / Nenhuma campanha | {{count}} campaign / {{count}} campaigns / No campaigns | {{count}} campaña / {{count}} campañas / Ninguna campaña |
| `brands.form.newTitle` / `editTitle` | Nova marca / Editar marca | New brand / Edit brand | Nueva marca / Editar marca |
| `brands.form.save` | Salvar marca | Save brand | Guardar marca |
| `brands.form.saved` | Marca salva. | Brand saved. | Marca guardada. |
| `brands.form.name` | Nome da marca | Brand name | Nombre de la marca |
| `brands.form.website` | Site | Website | Sitio web |
| `brands.form.contactEmail` | E-mail de contato | Contact e-mail | Correo de contacto |
| `brands.form.showContactEmail` | Mostrar o e-mail na página pública das campanhas | Show the e-mail on the campaigns' public page | Mostrar el correo en la página pública de las campañas |
| `brands.form.profiles.title` | Perfis nas redes sociais | Social profiles | Perfiles en redes sociales |
| `brands.form.profiles.add` | Adicionar perfil | Add profile | Agregar perfil |
| `brands.form.links.title` | Links extras | Extra links | Enlaces extra |
| `brands.form.links.add` | Adicionar link | Add link | Agregar enlace |
| `brands.delete.confirmTitle` | Excluir a marca {{name}}? | Delete the brand {{name}}? | ¿Eliminar la marca {{name}}? |
| `brands.delete.deleted` | Marca excluída. | Brand deleted. | Marca eliminada. |
| `campaignBuilder.basic.brand` | Marca | Brand | Marca |
| `campaignBuilder.basic.brandRequired` | Escolha a marca da campanha. | Choose the campaign's brand. | Elige la marca de la campaña. |
| `campaignBuilder.basic.brandLocked` | A marca não pode mais ser trocada porque a campanha já foi publicada ou tem participantes. | The brand can no longer be changed because the campaign has been published or has participants. | La marca ya no se puede cambiar porque la campaña fue publicada o tiene participantes. |
| `campaignBuilder.basic.noBrands.title` | Você ainda não tem marcas | You don't have any brands yet | Aún no tienes marcas |
| `campaignBuilder.basic.noBrands.cta` | Cadastrar marca | Create brand | Crear marca |
| `campaignBuilder.entries.target.brandProfile` | Perfil da marca | Brand profile | Perfil de la marca |
| `campaignBuilder.entries.target.brandSite` | Site da marca | Brand website | Sitio de la marca |
| `campaignBuilder.entries.target.contentLink` | Link de conteúdo | Content link | Enlace de contenido |
| `campaignBuilder.entries.target.missingProfile` | A marca {{brand}} não tem perfil de {{network}}. | The brand {{brand}} has no {{network}} profile. | La marca {{brand}} no tiene perfil de {{network}}. |
| `public.brand.promotedBy` | Quem promove | Brought to you by | Quién promueve |
| `public.brand.by` | por {{brand}} | by {{brand}} | por {{brand}} |
| `public.brand.networkLink` | {{network}} de {{brand}} (abre em nova aba) | {{brand}} on {{network}} (opens in a new tab) | {{network}} de {{brand}} (se abre en una pestaña nueva) |

### 14.2 Demais textos (pt)

**Lista (`brands.*`)**
- `usageAria`: "{{count}} de {{max}} marcas usadas"
- `loading`: "Carregando marcas…" · `loadFailed`: "Não foi possível carregar suas marcas." · `retry`: "Tentar de novo"
- `empty.note`: "Você pode ter até {{max}} marcas e criar quantas campanhas quiser em cada uma."
- `card.noWebsite`: "Sem site" · `card.noNetworks`: "Nenhuma rede cadastrada" · `card.networksLabel`: "Redes de {{name}}" · `card.more`: "e mais {{count}}" · `card.extraLinks`: "Links extras ({{count}})"
- `card.edit`: "Editar" · `card.editAria`: "Editar {{name}}" · `card.moreActions`: "Mais ações para {{name}}" · `card.newCampaign`: "Nova campanha com esta marca" · `card.delete`: "Excluir marca"
- `delete.confirmText`: "O logo, o site, o e-mail e os perfis cadastrados serão apagados e você libera uma vaga no limite de marcas. Esta ação não pode ser desfeita."
- `delete.confirm`: "Excluir marca" · `delete.deleting`: "Excluindo…"
- `delete.blockedTitle`: "Não é possível excluir {{name}}" · `delete.blockedText`: "Esta marca tem {{count}} campanhas. Marcas com campanhas não podem ser excluídas, inclusive com campanhas encerradas ou em rascunho." · `delete.blockedOk`: "Entendi"

**Formulário (`brands.form.*`)**
- `description`: "Os dados da marca aparecem em todas as campanhas dela. Mudanças valem na hora para todas."
- `identity.title`: "Identidade" · `contact.title`: "Site e contato"
- `nameHint`: "O nome aparece na página pública e nos e-mails aos participantes." · `nameRequired`: "Informe o nome da marca." · `nameCounter`: "{{count}}/120"
- `logo`: "Logo" · `logoHint`: "PNG com fundo transparente fica melhor. Aparece no topo da página da campanha, no widget e na lista de marcas." · `waitUpload`: "Aguarde o envio da imagem."
- `websiteHint`: "Endereço completo, com https://. Tarefas como Visitar o site e Deixar comentário no blog só aceitam links deste domínio." · `websiteInvalid`: "Informe um endereço completo, começando com https://."
- `contactEmailHint`: "Usado como resposta dos e-mails enviados aos participantes." · `contactEmailInvalid`: "Informe um e-mail válido."
- `showContactEmailHint`: "Os participantes poderão ver e copiar este e-mail." · `showContactEmailDisabled`: "Preencha o e-mail de contato para poder mostrá-lo."
- `profiles.description`: "Um perfil por rede. As tarefas de seguir, curtir, inscrever-se e visitar usam estes perfis, e a página pública mostra os ícones."
- `profiles.none`: "Nenhuma rede cadastrada ainda." · `profiles.allAdded`: "Todas as redes foram adicionadas." · `profiles.count`: "{{count}} de {{total}} redes"
- `profiles.remove`: "Remover perfil de {{network}}" · `profiles.added`: "Perfil de {{network}} adicionado." · `profiles.removed`: "Perfil de {{network}} removido." · `profiles.normalized`: "Perfil ajustado para {{url}}"
- `profiles.required`: "Informe o endereço do perfil ou remova a linha." · `profiles.wrongDomain`: "Este endereço não é do {{network}}. Use um link de {{domains}}."
- `profiles.inUse.title`: "Este perfil está em uso." · `profiles.inUse.text`: "Tarefas destas campanhas usam o perfil que você removeu. Troque ou remova essas tarefas antes de tirar o perfil da marca." · `profiles.inUse.undo`: "Desfazer remoção"
- `links.description`: "Páginas que não são do seu site nem de uma rede social: App Store, Google Play, página de avaliação, Eventbrite. Tarefas como Baixar o app e Deixar avaliação só aceitam links do site da marca ou desta lista."
- `links.label`: "Rótulo" · `links.labelPlaceholder`: "App Store" · `links.labelRequired`: "Informe um rótulo (até 80 caracteres)." · `links.url`: "Endereço" · `links.urlInvalid`: "Informe um endereço completo, começando com https://."
- `links.remove`: "Remover o link {{label}}" · `links.limit`: "Limite de 10 links extras." · `links.count`: "{{count}} de {{max}}" · `links.added`: "Link adicionado." · `links.removed`: "Link {{label}} removido."
- `fixErrors`: "Corrija os campos destacados para salvar." · `saving`: "Salvando…" · `cancel`: "Cancelar" · `close`: "Fechar"
- `savedFromBuilder`: "Marca salva. Volte para a aba do construtor: a lista de marcas é atualizada sozinha."
- `notFound`: "Esta marca não existe ou foi excluída." · `loadFailed`: "Não foi possível carregar a marca." · `back`: "Voltar para Marcas"
- `brands.emailRequired.title`: "Confirme seu e-mail para cadastrar marcas" · `brands.emailRequired.text`: "Enviamos um link para **{{email}}**. Depois de confirmar, você pode cadastrar marcas e criar campanhas." · `brands.emailRequired.description`: "Cadastrar marcas exige e-mail confirmado."

**Construtor**
- `campaignBuilder.basic.brandHint`: "O logo, o site, o e-mail e as redes da campanha vêm da marca."
- `campaignBuilder.basic.brandNew`: "Nova marca" · `brandManage`: "Gerenciar marcas" · `brandRefresh`: "Atualizar marcas" · `brandRefreshed`: "Lista de marcas atualizada." · `brandFixed`: "Fixa" · `brandEdit`: "Editar marca"
- `campaignBuilder.basic.noBrands.text`: "Toda campanha pertence a uma marca. Cadastre a primeira para continuar: esta página continua aberta."
- `campaignBuilder.basic.brandSwitchMissing`: "A marca {{brand}} não tem perfil de {{networks}}. {{count}} tarefas usam esses perfis. Adicione os perfis na marca ou ajuste as tarefas no passo Como pontuar."
- `campaignBuilder.basic.brandLoadFailed`: "Não foi possível carregar suas marcas."
- `campaignBuilder.entries.brandOrigin`: "Perfis e links vêm da marca <b>{{brand}}</b>." · `entries.noBrand`: "Escolha a marca no passo Básico para configurar as tarefas." · `goToBasic`: "Ir para Básico"
- `campaignBuilder.appearance.brandLogo`: "O logo vem da marca {{brand}}." · `brandLogoMissing`: "A marca {{brand}} não tem logo. A página mostra a inicial." · `brandLogoLegacy`: "Este é o logo antigo da campanha. Quando a marca {{brand}} tiver logo, ele passa a valer." · `brandLogoAdd`: "Adicionar logo na marca" · `brandLogoAlt`: "Logo da marca {{brand}}"
- `campaignBuilder.review.brand`: "Marca"
- `campaignBuilder.entries.target.legend`: "Destino da tarefa"
- `target.brandProfileDesc`: "Usa o perfil de {{network}} cadastrado na marca. Se ele mudar, a tarefa acompanha." · `target.brandSiteDesc`: "Usa o site cadastrado na marca." · `target.contentLinkDesc`: "Um post, vídeo ou página específica da marca."
- `target.resolvedNote`: "Link usado na tarefa. Para mudar, edite a marca." · `target.open`: "Abrir"
- `target.missingProfileText`: "Adicione o perfil na marca para salvar esta tarefa." · `target.addProfile`: "Adicionar perfil de {{network}} na marca" · `target.missingProfileError`: "Falta o perfil de {{network}} na marca."
- `target.missingSite`: "A marca {{brand}} não tem site cadastrado." · `target.addSite`: "Adicionar site na marca"
- `target.hintProfilePrefix`: "O link precisa ser de um conteúdo do perfil da marca: começar com {{profile}}."
- `target.hintNetworkDomain`: "O link precisa ser de {{domains}}. A marca já tem o perfil de {{network}} cadastrado."
- `target.hintSite`: "O link precisa ser do site da marca ({{host}}) ou de um dos links extras dela."
- `target.hintNoNetwork`: "O link precisa ser do site da marca ({{host}}) ou de um dos links extras dela (App Store, Google Play…)."
- `target.noSiteNoLinks`: "A marca {{brand}} não tem site nem links extras. Cadastre o link desta página na marca para usar esta tarefa." · `target.addLink`: "Adicionar link na marca"
- `target.instagramAlways`: "Esta tarefa sempre usa o perfil da marca." · `target.instagramPostHint`: "O post precisa ser do Instagram da marca ({{profile}})."
- `target.summaryProfile`: "Perfil da marca · {{url}}" · `target.summaryMissing`: "Falta perfil na marca"

**Público (`public.brand.*`)**
- `sectionLabel`: "Sobre {{brand}}" · `networksLabel`: "Redes sociais de {{brand}}" · `linksLabel`: "Outros links de {{brand}}" · `newTab`: "(abre em nova aba)"

**Nomes das redes** (`brands.networks.<key>`, iguais nos três idiomas exceto `link`): instagram,
facebook, x, tiktok, youtube, linkedin, threads, pinterest, twitch, telegram, discord, spotify,
soundcloud, bluesky, kick, reddit, snapchat, tumblr, medium, substack, patreon, vimeo, bandcamp,
steam, etsy, ebay, goodreads; `link`: "Link extra" / "Extra link" / "Enlace extra".

**Erros**: §11 (`brands.errors.<CODE>`), com en/es traduzidos pelo `react-developer` no mesmo tom.

---

## 15. Critérios de aceite do design

1. "Marcas" aparece no grupo Campanhas (sidebar, drawer e sidebar recolhida), ativo em `/brands*`.
2. A lista mostra logo/inicial, nome, site, nº de campanhas, redes e "X de {max} marcas"; vazio,
   carregando, falha e limite têm texto próprio; "Nova marca" no limite explica o motivo e continua
   focável.
3. Excluir marca com campanhas nunca abre confirmação destrutiva; sem campanhas, pede confirmação e
   devolve o foco.
4. O formulário cadastra nome, logo (upload), site, e-mail + "mostrar", perfis escolhidos por um menu
   com ícone e nome (uma vez por rede, validados por domínio) e até 10 links extras com rótulo; erros
   por campo e `BRAND_PROFILE_IN_USE` com links para as campanhas e "Desfazer remoção".
5. Conta sem e-mail confirmado vê o mesmo aviso do construtor em `/brands/new`.
6. O construtor exige a marca no passo Básico (cartões com logo), oferece atalho quando não há marcas
   e mostra a marca fixa com explicação quando publicada/com participantes; atalhos abrem nova aba e
   a lista atualiza ao voltar.
7. Aparência mostra o logo da marca (somente leitura) com "Editar marca"; Revisão mostra a marca.
8. Tarefas de rede/site oferecem "Perfil da marca" (padrão, com a URL resolvida ou o aviso de perfil
   ausente com atalho) × "Link de conteúdo" (com a regra na dica); Instagram seguir/visitar perfil
   sempre usam o perfil da marca.
9. Página pública e widget mostram a marca (header "por {marca}", `BrandCard` na lateral antes do
   Regulamento, ícones de rede com `aria-label`, e-mail só quando autorizado), sem mudar a ordem do
   DOM e sem rolagem horizontal a 320 px.
10. Nenhum token novo, nenhum hex no `.tsx`, axe-core (`wcag2a/aa`, `wcag21a/aa`) sem violações nas
    telas novas a 375 e 1280 px.
