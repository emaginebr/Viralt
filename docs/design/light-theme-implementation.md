# Tema claro padrão — spec de implementação (React)

> Passo React da inversão do design system: o padrão passou a ser **claro** em todo o site;
> **escuros** continuam só o menu do topo (Header público) e a sidebar/top bar do admin.
> Os tokens já foram invertidos em [`theme.css`](./theme.css) (cópia em
> `frontend/src/styles/theme.css`). Este documento lista **só** as mudanças de `.tsx`/`.ts`
> necessárias — a implementação é do `react-developer`. Nada de hex novo no `.tsx`.

## Como funciona agora

- `@theme` + `:root` = tema **claro** (vale para `body`, home, painel, construtor e a base
  padrão das páginas de campanha).
- `[data-tone="dark"]` = conjunto **escuro completo** (redefine inclusive `--color-background`
  e as sombras). Basta pôr `data-tone="dark"` num container para toda a subárvore ficar escura.
- `[data-tone="light"]` = conjunto claro explícito (para ilhas claras aninhadas em escuro e para
  campanhas de fundo claro).
- Componentes leem só tokens, então o site já clareia sozinho. O trabalho React é **marcar o
  chrome como escuro** e **corrigir o tom padrão do logo da campanha**.

## 1. `Components/Header.tsx` — marcar o chrome como escuro

Adicionar `data-tone="dark"` nos quatro containers de chrome. É o único atributo novo; as classes
de token (`bg-surface`, `bg-background/95`, `border-border`, `text-foreground`,
`text-muted-foreground`, `bg-surface-2`, `text-accent`, `bg-primary`, `bg-overlay/70`, `shadow-lg`)
continuam iguais e passam a resolver para os valores escuros dentro do container.

| Elemento | Local (linha aprox.) | Ação |
|---|---|---|
| `<aside id={PANEL_SIDEBAR_ID} …>` | ~366 | add `data-tone="dark"` |
| `<header … bg-background/95 …>` (top bar do painel) | ~410 | add `data-tone="dark"` |
| `<header … bg-background/90 …>` (menu do topo público) | ~457 | add `data-tone="dark"` |
| `DialogPrimitive.Content` do `Drawer` | ~218 (componente `Drawer`) | add `data-tone="dark"` **no `Content`** (o Portal renderiza fora do header, então o `data-tone` do header não alcança o drawer) |

Observações:
- Os **dois** drawers (painel à esquerda e público à direita) usam o mesmo componente `Drawer`,
  então marcar o `Content` uma vez cobre os dois. Eles são navegação (chrome) → devem ser escuros,
  para casar com o header/sidebar de origem.
- O `DialogPrimitive.Overlay` do drawer (`bg-overlay/70`) pode ficar **fora** do `data-tone` (é só o
  scrim por cima da página clara; com o overlay escuro padrão já escurece bem). Não precisa de tom.
- `BrandLogo` dentro do chrome: manter a variante padrão `tone="dark-bg"` (escrita branca), que é a
  correta sobre o chrome escuro. **Não** passar `light-bg` aqui.
- O `skipLink` (`focus:bg-surface`) fica fora dos containers escuros → aparece claro sobre a página
  clara. Correto, não mexer.

### Portais para o body: NÃO escurecer (recomendação)

Manter **claros** (tom padrão, sem `data-tone`):

- `DropdownMenu` do usuário (menu da conta) e qualquer outro `DropdownMenu`;
- `Modal` e `ConfirmModal` (`Components/ui/Modal.tsx`, `ConfirmModal.tsx`) e seus overlays
  `bg-overlay/70` (scrim escuro sobre página clara — já correto);
- `ImageModal`;
- toasts do `sonner`.

Motivo: são superfícies de **conteúdo/tarefa** sobrepostas ao app claro; deixá-las escuras
recriaria ilhas escuras que a inversão quer eliminar e brigaria com o conteúdo claro atrás. O
escuro fica reservado ao chrome de navegação persistente (sidebar, top bar, header) e aos drawers
(que são a versão mobile desse mesmo chrome). O menu da conta é aberto a partir do header escuro,
mas lista ações da página → mantê-lo claro é a escolha coerente. (Caso o time prefira o dropdown
da conta escuro para "colar" no header, é aceitável pôr `data-tone="dark"` no `Content` dele; não é
o padrão recomendado.)

## 2. `Components/campaignTheme.ts` — tom padrão do logo/campanha

Com o padrão agora **claro**, uma campanha sem cor do organizador (brand default) é clara e precisa
do logo de **escrita escura** (`light-bg`). Hoje `brandLogoToneFor` devolve `'dark-bg'` para o
default (assumia fundo escuro). Inverter a regra: só o conjunto **escuro** usa o logo de escrita
clara.

- **`brandLogoToneFor`** (linha ~106-107): trocar
  `campaignTone(bg) === 'light' ? 'light-bg' : 'dark-bg'`
  por
  `campaignTone(bg) === 'dark' ? 'dark-bg' : 'light-bg'`
  (default e conjunto claro → `light-bg`; só `dark` → `dark-bg`).
- **Comentário do cabeçalho do arquivo** (linhas ~10-12): onde diz
  "below 4.5:1 it is ignored and the brand default (dark) stays" → trocar `(dark)` por `(light)`.
- **Comentário de `brandLogoToneFor`** (linha ~105): hoje "dark text logo only on the light set".
  Reescrever para: "escrita clara (`dark-bg`) só no conjunto escuro; o default e o conjunto claro
  usam a escrita escura (`light-bg`)".

Sobre os defaults de `Components/BrandLogo/index.tsx`: **não** precisam mudar. `BrandLogo` mantém
`tone='dark-bg'` (usado pelo chrome escuro). `MadeWithBrand` recebe sempre `tone` de
`brandLogoToneFor(...)` nas chamadas (PublicCampaignPage ~311, WidgetPage ~257, CampaignPreview ~64),
então seu default não é exercido; com o fix da regra acima, as três passam a mandar `light-bg` no
brand default. (Opcional, por robustez: trocar o default de `MadeWithBrand` para `'light-bg'`.)

Nada mais muda em `campaignTheme.ts`: o algoritmo de contraste, `checkBackgroundColor`,
`checkPrimaryColor`, `campaignTone` e `campaignThemeStyle` continuam válidos (a cor do organizador
ainda escolhe `light`/`dark` pela tinta de maior contraste; `#ffffff`/vazio = brand default = claro).

### Testes a ajustar (`src/test/`)

- `brandLogo.test.tsx` e/ou `brandTheme.test.ts`: as asserções que esperavam `'dark-bg'` para o
  brand default (bg vazio/`#ffffff`/`null`) passam a esperar `'light-bg'`. Campanha com fundo escuro
  aceito continua `'dark-bg'`; com fundo claro aceito continua `'light-bg'`.

## 3. Componentes com tom já tratado (não mexer)

- `Components/CampaignPageView/index.tsx` (~111): a seção **hero** já usa `data-tone="dark"`
  (texto claro sobre foto/scrim ou sobre o fallback `bg-surface-2`), válido em qualquer campanha.
  Continua correto no padrão claro. Não alterar.
- `Hero.tsx` (home), `DashboardPage`, `CampaignDetailPage` e demais telas: 100% em tokens
  (`bg-surface`, `bg-*-subtle`, `text-*`, `bg-brand-gradient`, `shadow-pop`…). Clareiam sozinhas.
  Nenhum hex escuro fora de token foi encontrado (varredura de `text-white`/`bg-black`/`#000`/
  paletas `slate-/gray-/…` em `src/**/*.tsx|ts`, 0 ocorrências de cor literal assumindo escuro).

## 4. Checklist de verificação visual

Rodar `npm run dev` e conferir:

- [ ] **Home** (`/`): corpo claro (fundo lavanda, cards brancos); **menu do topo escuro** com logo
      de escrita branca; hero legível; CTA `pop` com brilho magenta; badge âmbar legível.
- [ ] **Painel** (`/admin/dashboard`, `/campaigns`): conteúdo claro; **sidebar escura** (lg+) com
      item ativo = barra âmbar + `surface-2` escuro; **top bar escura**; cards/stats claros com
      `*-subtle` legíveis.
- [ ] **Drawer mobile** (< lg, painel e público): abre **escuro**, casando com o chrome; scrim
      escuro sobre a página clara; foco visível.
- [ ] **Menu da conta / modais / confirmações / toasts**: **claros** sobre scrim escuro; texto AA;
      foco com `ring` violeta `#5b12c8` visível.
- [ ] **Página de campanha padrão** (`/c/:slug` sem cor do organizador): **clara**; hero escuro no
      topo (foto/scrim); "Feito com Viralt" com logo de **escrita escura** (`light-bg`).
- [ ] **Página de campanha com cor do organizador**: fundo do organizador aplicado; `data-tone`
      claro/escuro coerente; logo "feito com" com o tom certo; primária do organizador só em
      preenchimento.
- [ ] **Construtor** (`/campaigns/new`): formulário claro; preview reflete a campanha; stepper com
      número de etapa (violeta) legível.
- [ ] **Formulários/login**: inputs recuados (`bg-background` lavanda) sobre card branco; autofill
      sem fundo branco/amarelo; erro de campo em `danger` com ícone (não só cor).
- [ ] **Acessibilidade**: foco visível em tudo; `prefers-reduced-motion` respeitado;
      `forced-colors` (alto contraste do Windows) mantém bordas/foco; contraste AA (ver tokens.md §5).
