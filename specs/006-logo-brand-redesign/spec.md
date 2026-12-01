# Feature Specification: Identidade visual a partir da logomarca e correção do layout com preview

**Feature Branch**: `006-logo-brand-redesign`
**Created**: 2026-12-01
**Status**: Draft
**Input**: User description: "Tem uma logomarca em @docs/viralt-logo.png, faça todos os estilos do site com base nela. Use-a no novo layout. Faça usando o agente ex-designer. Alguma página ficaram com layout estourando ao colocar o preview, ajuste isso"

## Contexto

O site hoje usa a direção visual "Bilhete Premiado" (feature 003): framboesa `#C2185B`, uva escura
`#2B2250` e amarelo bilhete `#FFC738`. A marca aparece só como texto ("Viralt.").

A logomarca nova (`docs/viralt-logo.png`) tem duas partes:

- **Símbolo:** um "V" que vira seta para cima, com um botão de play e três traços de "brilho".
- **Escrita:** "Viral" em branco e "t" em gradiente.

O gradiente vai de amarelo-laranja a laranja, depois a magenta e termina em violeta. A escrita
branca foi desenhada para fundo escuro. O arquivo é um PNG de 2170×725 com fundo transparente.

A feature 005 colocou o preview da campanha ao lado do formulário no construtor. Em larguras de
desktop comuns, o espaço ficou apertado:

- A navegação dos passos quebra rótulos em várias linhas, como "Métodos / de / pontuar".
- Os cartões de tipo de campanha quebram o texto em linhas curtas.
- A moldura do celular disputa largura com o formulário.

Isso foi visto a 1366 px no passo Informações básicas. O usuário relata que "algumas páginas"
estouram, então todos os passos e telas com preview entram no escopo.

## Clarifications

### Session 2026-12-01

- Q: Tema do site (claro com superfícies escuras, escuro inteiro ou os dois com alternância)? → A: B, tema escuro em todo o site.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - O site inteiro com a cara da marca Viralt (Priority: P1)

Um visitante ou organizador abre qualquer tela: home, login, cadastro, painel, lista de campanhas,
construtor ou página pública. A logomarca aparece no lugar do texto "Viralt.". Cores, gradientes,
botões, foco, destaques e estados seguem a paleta da logo, e a experiência é coerente em todas as
telas.

**Why this priority**: é o pedido principal. A marca é o que o usuário reconhece, e hoje o site usa
uma paleta que não tem relação com a logo.

**Independent Test**: abrir cada tela do inventário e conferir três coisas: a logo aparece onde a
marca aparecia; nenhuma cor fora da nova paleta é usada; o contraste passa em WCAG AA.

**Acceptance Scenarios**:

1. **Given** a home, o login ou o painel, **When** a tela carrega, **Then** a logomarca aparece no
   cabeçalho ou na sidebar com nome acessível "Viralt", legível e sem distorção.
2. **Given** o tema escuro do site, **When** a logo é exibida, **Then** usa a versão original com
   a escrita branca. Num fundo claro de exceção, como a cor de fundo de uma campanha, usa a variante
   com a escrita escura.
3. **Given** qualquer botão principal, link de ação, seleção, foco ou destaque, **When** ele é
   exibido, **Then** usa as cores derivadas da logo (laranja, magenta e violeta), com contraste
   mínimo AA.
4. **Given** a aba do navegador, **When** qualquer página abre, **Then** o favicon é o símbolo "V"
   da logo.
5. **Given** uma campanha com cor própria do organizador, **When** a página pública ou o widget
   abrem, **Then** a cor do organizador continua valendo dentro da campanha, como hoje.

---

### User Story 2 - Construtor com preview sem layout estourado (Priority: P1)

O organizador cria ou edita uma campanha com o preview visível. Em qualquer largura comum de tela,
os três elementos (passos, formulário e preview) cabem sem cortar, sobrepor ou espremer conteúdo.

**Why this priority**: é um defeito visível na tela mais usada pelo organizador, apontado pelo
usuário.

**Independent Test**: abrir o construtor em criação e em edição, percorrer os 7 passos em 1024,
1280, 1366, 1440, 1536 e 1920 px e em 375 px, e verificar que nada estoura, é cortado ou fica com
rótulos quebrados palavra por palavra.

**Acceptance Scenarios**:

1. **Given** o construtor a 1366 px, **When** qualquer passo está aberto, **Then** os rótulos dos
   passos ocupam no máximo 2 linhas e os cartões de opção não quebram o título.
2. **Given** qualquer passo com tabelas, listas, seletores de cor, upload de imagem ou editor de
   texto, **When** o preview está visível, **Then** nenhum elemento sai do seu contêiner e não há
   rolagem horizontal na página.
3. **Given** uma largura em que os três elementos não cabem confortavelmente, **When** a tela é
   exibida, **Then** o layout se reorganiza: a navegação dos passos fica compacta ou horizontal, ou
   o preview passa para o botão "Ver preview". O formulário nunca fica abaixo da largura mínima
   legível.
4. **Given** o preview aberto em tela cheia em celular, **When** o organizador fecha o preview,
   **Then** volta ao mesmo ponto do formulário, como hoje.

---

### User Story 3 - Especificação de design aprovada antes do código (Priority: P2)

O `ux-designer` define a nova identidade antes de qualquer mudança no código. O pacote inclui
direção visual, tokens, variantes da logo, componentes revistos e mockups das telas principais, e
substitui o "Bilhete Premiado".

**Why this priority**: o usuário pediu explicitamente o designer, e o pacote garante consistência na
implementação.

**Independent Test**: os mockups abrem no navegador com a logo, a nova paleta e o construtor com
preview a 1366 px sem estouro.

**Acceptance Scenarios**:

1. **Given** o pacote de design, **When** ele é revisado, **Then** traz a direção visual, a tabela
   de contraste, as variantes da logo (fundo escuro, fundo claro, símbolo isolado e favicon) e as
   regras de uso (área de respiro, tamanho mínimo e o que não fazer).
2. **Given** os mockups, **When** são abertos, **Then** cobrem home, login, painel/lista, construtor
   com preview (1366 e 375 px) e página pública.

### Edge Cases

- **Logo em tamanho pequeno** (sidebar recolhida, celular, favicon): usa só o símbolo "V", com
  tamanho mínimo definido pelo designer.
- **Gradiente atrás de texto:** texto sobre gradiente precisa passar AA no ponto de pior contraste.
  Onde não passar, o gradiente fica só decorativo (bordas, faixas, ícones).
- **Cor do organizador parecida com a da marca, ou de baixo contraste:** a regra de contraste
  automático da feature 003 continua valendo.
- **Telas ainda não vistas com a paleta nova** (e-mails de vencedor, páginas de erro, 404, widget
  dentro de site de terceiros): a cor da marca só não pode quebrar a legibilidade. O widget continua
  isolado do CSS do site hospedeiro.
- **Usuário com movimento reduzido:** gradientes animados ou efeitos de brilho respeitam
  "reduzir movimento".
- **Campanha com fundo claro do organizador dentro do site escuro:** a área da campanha (página
  pública, widget e preview) segue as cores do organizador, e o contraste automático define a cor do
  texto. A moldura ao redor continua escura.
- **Conteúdo rico do organizador** (descrição e regulamento com cores inline): continua legível no
  fundo escuro.
- **Zoom do navegador em 200% no construtor:** o layout se reorganiza em vez de estourar.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: Toda a interface (home, autenticação, painel, construtor, página pública, widget e
  modais) MUST usar uma única paleta derivada da logomarca, que substitui framboesa, uva e amarelo
  bilhete. Fica proibido usar cor fora dos tokens.
- **FR-002**: A logomarca MUST substituir o texto "Viralt." em todos os lugares onde a marca
  aparece: sidebar, topo público, home, telas de autenticação e rodapé. MUST ter nome acessível
  "Viralt".
- **FR-003**: MUST existir variante da logo para fundo escuro (original) e para fundo claro (escrita
  escura), além do símbolo isolado para espaços pequenos e para o favicon.
- **FR-004**: Todas as combinações de texto e fundo da nova paleta MUST passar WCAG 2.1 AA (4,5:1
  para texto normal, 3:1 para texto grande, ícones e bordas de controles). O foco do teclado MUST
  ser visível em todos os fundos.
- **FR-005**: A personalização de cor por campanha (cor principal, cor de fundo e fonte do
  organizador) MUST continuar funcionando na página pública, no widget e no preview, com a mesma
  regra de contraste automático.
- **FR-006**: O construtor de campanha MUST ficar sem rolagem horizontal e sem elemento cortado ou
  sobreposto em todos os 7 passos, em criação e edição, em larguras de 320 a 1920 px e com zoom de
  200%.
- **FR-007**: No construtor com preview lateral, os rótulos da navegação de passos MUST ter no
  máximo 2 linhas. O formulário MUST manter uma largura mínima legível, definida pelo designer.
  Quando a largura não comportar os três elementos, o layout MUST se reorganizar (navegação
  compacta ou preview pelo botão) em vez de espremer o conteúdo.
- **FR-008**: As demais telas com preview ou com layout de várias colunas MUST obedecer à mesma
  regra de não estourar. Isso inclui qualquer página que reutilize a moldura de preview.
- **FR-009**: O design MUST ser especificado pelo agente `ux-designer` antes da implementação, em
  `docs/design/`. O pacote inclui direção visual, tokens, variantes e regras da logo, componentes
  revistos e mockups. A documentação do "Bilhete Premiado" MUST ser atualizada ou marcada como
  substituída.
- **FR-011**: O site inteiro MUST usar tema escuro (fundo escuro, texto claro), coerente com a logomarca original de escrita branca, em home, autenticação, painel, construtor, modais e página pública. Não há alternância de tema. A variante de logo com escrita escura só é usada em fundos claros de exceção, como uma cor de fundo clara escolhida pelo organizador na campanha.
- **FR-010**: Os textos de interface continuam em pt, en e es. A mudança é visual e não altera
  fluxos, rotas nem dados.

### Key Entities

- **Logomarca**: arquivo de origem e variantes derivadas: fundo escuro, fundo claro, símbolo e
  favicon. Cada variante tem regras de uso.
- **Tokens de marca**: cores, gradiente, tipografia, raios e sombras derivados da logo. São a fonte
  única dos estilos do site.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: 100% das telas do inventário exibem a logomarca ou o símbolo onde antes havia o texto
  da marca.
- **SC-002**: 0 cores fora dos tokens da nova paleta no código de interface, conferido por busca.
- **SC-003**: 0 violações de contraste e acessibilidade A/AA na auditoria automática das telas
  principais, a 375 e a 1280 px.
- **SC-004**: 0 casos de rolagem horizontal ou elemento cortado nos 7 passos do construtor, em
  criação e edição, a 320, 375, 1024, 1280, 1366, 1440, 1536 e 1920 px.
- **SC-005**: A 1366 px, nenhum rótulo de passo ocupa mais de 2 linhas, e o formulário mantém a
  largura mínima definida pelo designer.
- **SC-007**: O tema escuro é aplicado em 100% das telas do inventário, sem trecho de fundo claro herdado do tema antigo (exceto a área de campanha com fundo do organizador).
- **SC-006**: Uma campanha com cor própria do organizador fica com a mesma aparência de antes da
  mudança na área da campanha.

## Assumptions

- "Agente ex-designer" é o agente `ux-designer`.
- A logo é usada como está. O designer pode gerar variantes (escrita escura, símbolo isolado e
  favicon) e versões otimizadas, mas não redesenha o símbolo.
- A nova direção visual substitui o "Bilhete Premiado". O designer decide o que manter da metáfora
  do bilhete na página pública, como o recorte do cartão de prêmio, desde que combine com a marca.
- A tipografia pode mudar se o designer achar que a atual não combina com a logo. Ela continua
  hospedada localmente.
- Não há mudança de backend, banco ou API. É uma feature só de design e frontend, mais
  documentação.
- A feature parte do estado da branch 005. As mudanças da 005 ainda não estão commitadas e vieram
  junto para esta branch.
