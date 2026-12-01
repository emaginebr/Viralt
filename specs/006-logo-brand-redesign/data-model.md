# Data model: feature 006

Esta feature não muda banco, API nem DTO. As "entidades" são artefatos de design e de frontend.

## 1. Logomarca (assets)

| Variante | Arquivo (frontend/public/assets/brand/) | Uso | Tamanho mínimo |
|---|---|---|---|
| `full-dark-bg` | `viralt-logo.png` e `viralt-logo@2x.png` | sidebar, topo, home, autenticação, rodapé (site escuro) | 112 px de largura |
| `full-light-bg` | `viralt-logo-light.png` e `@2x` | "feito com" numa campanha de fundo claro; impressão | 112 px |
| `mark` | `viralt-mark.png` e `@2x` | sidebar recolhida, celular estreito, avatar | 24 px |
| favicon | `/assets/img/favicon.png` (48), `/assets/img/apple-touch-icon.png` (180), `/logo192.png`, `/logo512.png` | aba, atalho, PWA | — |

A origem fica em `docs/viralt-logo.png` e não é alterada. As variantes são geradas pelo script do
designer (research R4), e os originais otimizados ficam em `docs/design/brand/`.

**Regras de uso:**

- Área de respiro de 0,5× a altura do "V" em volta da logo.
- Não esticar, não rotacionar, não trocar as cores do gradiente e não aplicar sombra.
- Nome acessível "Viralt" (`alt`). Quando a logo está dentro de um link para a home, o link usa
  `aria-label` com o nome do projeto.

## 2. Tokens de marca (`docs/design/theme.css` → `frontend/src/styles/theme.css`)

Os nomes atuais são mantidos (research R1). Entram os tokens novos:

| Token | Papel |
|---|---|
| `--gradient-brand` | gradiente âmbar → laranja → magenta → violeta: faixas, bordas, ícones e hero |
| `--color-link` | cor de link legível no fundo escuro (magenta claro) |
| `--color-surface-2` | segundo degrau de superfície (cards dentro de cards, hover) |
| `--color-on-gradient` | texto sobre o gradiente, só onde passar AA |

Os valores ficam em `docs/design/tokens.md` (tabela de contraste). Todo par texto/fundo é validado
(FR-004).

## 3. Conjuntos neutros da campanha

`campaignTheme` aplica dois conjuntos de tokens neutros dentro da área da campanha:

- **brand-dark** (padrão): igual ao `:root`.
- **organizer**: usado quando há `themeBgColor` escolhido pelo organizador. Os tokens `background`,
  `foreground`, `surface`, `muted`, `border` e `input` vêm do conjunto claro ou escuro do designer,
  pelo tom (tinta ou branco) que tiver maior contraste com a cor. Se o melhor tom não chegar a 4,5:1, o fundo é ignorado e vale o padrão da marca (gate T011: o limite `L > 0,4` falhava entre 0,18 e 0,4). O conjunto ativo é marcado com `data-tone="light|dark"` no contêiner da campanha. Dentro da campanha, a cor principal do organizador é usada só como preenchimento, nunca como `text-primary`.

Normalização do `themeBgColor`: `null`, vazio ou `#ffffff`/`#FFFFFF` (padrão legado) contam como
"padrão da marca".

## 4. Faixas de layout do construtor

Os valores foram revistos no gate T011; a fonte é `docs/design/builder-layout.md`. O construtor passa a ter `max-w-[96rem]`.

| Estado | Largura do contêiner `@container builder` | Passos | Preview |
|---|---|---|---|
| `wide` | ≥ 1280 px | verticais, 13rem | lateral, 375 px, zoom 1 |
| `medium` | 896 a 1279 px | stepper horizontal | lateral, zoom 0,75 (281 px) |
| `narrow` | < 896 px | stepper horizontal | botão "Ver preview" (modal) |

**Invariante**: a largura do formulário é sempre ≥ 560 px quando o preview está ao lado. Se não
couber, o layout cai para `narrow`.
