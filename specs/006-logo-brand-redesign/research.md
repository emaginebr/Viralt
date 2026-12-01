# Research: feature 006 (identidade a partir da logo, tema escuro, layout com preview)

## R1. Tema escuro trocando os valores dos tokens, sem renomear

- **Decisão**: manter os nomes semânticos atuais em `theme.css` e trocar só os valores. São eles:
  - `background`, `foreground`, `surface`, `muted`, `border` e `input`;
  - `primary`, `secondary` e `accent`;
  - `success`, `warning`, `danger` e `info`;
  - `ring` e `ring-inverse`.

  Também entram `color-scheme: dark` no `:root` e o tema `dark` do sonner.
- **Motivo**: os componentes de `Components/ui/` e as páginas já usam só os tokens (`--color-*:
  initial` desliga a paleta padrão). Trocar valores pinta o site inteiro sem reescrever as classes.
  O `color-scheme` deixa os controles nativos escuros: calendário, `datetime-local`, barras de
  rolagem e autofill.
- **Alternativas**:
  - variante `dark:` do Tailwind com classe `.dark`: rejeitada, porque não há alternância (FR-011)
    e dobraria as classes;
  - novos nomes de tokens: rejeitada, porque quebraria todo o código sem ganho.

## R2. Paleta derivada da logo

- **Decisão**: o `ux-designer` amostra a logo e fecha os valores, validados pela tabela de
  contraste. Os pontos de partida são:
  - amarelo-âmbar `#FFB51F`;
  - laranja `#FF6A1A`;
  - magenta `#F0157C`;
  - violeta `#7B1FF2`;
  - fundo "noite violeta" próximo de `#120B1F`, com superfícies em degraus (`#1C1330`, `#271B40`).

  Os papéis são:
  - `primary` = magenta, para CTA e seleção;
  - `secondary` = violeta;
  - `accent` = âmbar, para pontos, destaques e item ativo;
  - gradiente de marca âmbar → laranja → magenta → violeta como token (`--gradient-brand`), só
    decorativo ou atrás de texto que passe AA no pior ponto.
- **Motivo**: FR-001 e FR-004. No tema escuro, o texto claro sobre magenta pode não passar 4,5:1.
  O designer define `primary-foreground` (branco ou tinta) e a cor de link (versão clara do
  magenta) com base na tabela.
- **Alternativas**: manter framboesa, uva e amarelo e só trocar o fundo. Rejeitada, porque não
  deriva da logo.

## R3. Tipografia

- **Decisão**: o designer reavalia a fonte de display. A escrita da logo é geométrica, arredondada e
  bem pesada. A troca é aceita se a nova fonte existir em `@fontsource-variable/*`, ou seja, se
  puder ser hospedada localmente, e cobrir pt, es e en. A Figtree continua como fonte de texto, a
  menos que o designer justifique outra.
- **Motivo**: o "Bricolage Grotesque" é editorial e não combina com a logo, que é arredondada. A
  fonte continua sendo hospedada localmente (constitution / feature 003).

## R4. Variantes da logo sem redesenho

- **Decisão**: gerar as variantes do PNG original com um script Node + puppeteer-core e `<canvas>`.
  É o mesmo harness da auditoria axe; não há ImageMagick nem sharp na máquina.

  | Variante | Como é gerada |
  |---|---|
  | `logo-dark-bg` (original) | recortada e otimizada em 1x e 2x, com largura útil de cerca de 160 e 320 px |
  | `logo-light-bg` | pixels quase brancos da escrita trocados pela tinta escura do tema, mantendo o alfa |
  | `logo-mark` | recorte do símbolo "V" com os traços de brilho |
  | favicons | `favicon.png` 32/48, `apple-touch-icon.png` 180, `logo192.png` e `logo512.png` do `manifest.json` |

  Além disso, o PNG tem um halo branco serrilhado em volta das letras. O script limpa pixels
  isolados de baixa opacidade.
- **Motivo**: FR-002 e FR-003, sem redesenhar a marca. O canvas do Chrome está disponível.
- **Alternativas**: vetorizar em SVG (potrace). Não está instalado e seria um redesenho; fica como
  pedido futuro a um designer humano.

## R5. Onde a logo entra

- **Decisão**: um componente `Components/BrandLogo` (variant `full | mark`, `tone dark | light`)
  com `alt="Viralt"`. Ele substitui:
  - o texto "Viralt." do `Header.tsx` (público e painel);
  - o texto do `Footer.tsx`;
  - o "feito com Viralt" da página pública e do widget;
  - o espaço da marca nas telas de login, cadastro e recuperação.

  O `VITE_PROJECT_NAME` continua sendo o texto alternativo e o `<title>`.
- **Motivo**: FR-002 e SC-001, com um único ponto de troca.

## R6. Layout do construtor com preview (correção do estouro)

**Medição a 1366 px:** a sidebar do app tem 256 px, e sobram cerca de 1046 px de conteúdo. O grid
atual reparte assim:

- passos verticais (11rem);
- formulário com cerca de 470 px;
- preview (19rem).

O resultado é "Métodos / de / pontuar" em 3 linhas e cartões de tipo de campanha espremidos. Os
breakpoints usam a largura da **viewport**, mas o espaço real é a largura do **conteúdo**, sem a
sidebar.

- **Decisão**:
  - **Container queries no contêiner do construtor** (`@container`), em vez de `xl:`/`2xl:` da
    viewport.
  - **Três faixas pela largura do contêiner**:

    | Largura do contêiner | Passos | Formulário | Preview |
    |---|---|---|---|
    | ≥ 1400 px | verticais (13rem) | — | lateral a 100% (375 px) |
    | 880 a 1399 px | stepper horizontal compacto no topo (rolável, rótulo de 1 linha, alvo ≥ 44 px, número e selo "Opcional") | ganha a largura toda | lateral com zoom 0,75 (281 px) |
    | < 880 px | stepper horizontal | largura total | botão "Ver preview" (modal tela cheia, já existe) |

  - **Largura mínima do formulário**: 560 px nas faixas com preview lateral. O designer confirma.
  - **Grids internos do formulário**: os cartões de tipo de campanha, os pares de campos (Início e
    Término), a tabela de prêmios e as cores da aparência passam a 1 coluna por container query
    quando o formulário estiver estreito. Nada de grid fixo pela viewport.
- **Motivo**: FR-006, FR-007, SC-004 e SC-005. Funciona com a sidebar do app aberta e também com
  zoom de 200%, que reduz a largura efetiva.
- **Alternativas**:
  - recolher a sidebar do app no construtor: mais invasivo, porque muda a navegação global;
  - esconder o preview abaixo de 1536 px: contraria o pedido de preview durante todo o formulário.

## R7. Fundo da campanha no site escuro

**Hoje:**

- a página pública ignora o `themeBgColor` e usa o fundo do site;
- só o widget aplica `--theme-bg`;
- o construtor grava `#ffffff` por padrão.

Com o site escuro, isso faria toda campanha antiga ficar clara se o fundo passasse a ser aplicado.

- **Decisão**:
  - A área da campanha (página pública, widget e preview) usa o tema escuro da marca por padrão.
  - `themeBgColor` só é aplicado quando o organizador escolhe uma cor de fato. O valor legado
    `#ffffff` (o padrão antigo) e `null` são tratados como "padrão da marca". A normalização fica
    só no frontend, e o padrão do construtor passa a ser vazio, com o rótulo "Padrão da marca".
  - Quando há fundo do organizador, a área da campanha recalcula os tokens neutros pela luminância:
    `background`, `foreground`, `surface`, `muted`, `border` e `input` passam para o conjunto claro
    ou escuro, e a logo do rodapé "feito com" usa o `tone` correspondente.
  - A regra da cor principal passa a escolher `primary-foreground`: o que tiver mais contraste entre
    branco e tinta. A cor só é aplicada se esse contraste chegar a 4,5:1, como a tokens.md §1.1 já
    prevê.
- **Motivo**: FR-005 e SC-006. A cor principal do organizador continua valendo. O fundo branco que
  ninguém escolheu de propósito não quebra o tema novo.
- **Alternativas**: migration no banco (`UPDATE ... SET theme_bg_color = NULL WHERE = '#ffffff'`).
  Rejeitada, porque a feature não mexe no backend e a normalização no frontend resolve.

## R8. Conteúdo rico e terceiros

- **Decisão**:
  - A descrição e o regulamento (HTML do editor) são renderizados com `prose` nos tokens.
  - Cores inline do organizador são mantidas. Para não ficarem ilegíveis no fundo escuro, o bloco
    rico usa `surface` com contraste garantido para o texto padrão.
  - O editor rico do construtor (toolbar e área) é reestilizado para o tema escuro.
  - O embed do YouTube e as bandeiras de idioma não mudam.
- **Motivo**: o edge case "conteúdo rico" do spec.

## R9. Escopo fora

- Os e-mails de vencedor (backend, MailerSend) ficam como estão. O spec diz "sem backend", e o
  e-mail é lido no cliente de e-mail do usuário, onde o fundo é claro.
- Os mockups antigos do "Bilhete Premiado" são substituídos. Os arquivos ficam em
  `docs/design/archive/bilhete-premiado/` como histórico.
