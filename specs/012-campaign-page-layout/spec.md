# Feature Specification: Layout compacto da página da campanha (desktop e celular)

**Feature Branch**: `012-campaign-page-layout`
**Created**: 2026-12-09
**Status**: Draft
**Input**: User description: "A página da campanha deve ter uma aparência para desktop e mobile. Esse novo layout deve visar dar menos barra de rolagem vertical do que está dando hoje." Design aprovado em `docs/design/campaign-page-layout.md` (mockup `docs/design/mockups/campaign-page-layout.html`); o usuário aprovou todas as propostas da seção 13 do design.

## Contexto

A página pública da campanha é uma coluna estreita (576 px) igual no celular e no computador. Com 9
tarefas e 5 prêmios ela tem 5215 px no celular (6,4 telas) e 5031 px no computador (5,6 telas). A
altura vem principalmente dos cartões de tarefa (≈ 215 px cada, 37 % da página) e dos cartões de
prêmio (≈ 310 px cada, 30 %). No computador, 864 px da largura ficam vazios.

Esta feature dá à página um layout de **celular** (uma coluna compacta) e um de **computador** (duas
colunas), com tarefas e prêmios em linhas compactas e conteúdo longo recolhido, para reduzir a
rolagem pela metade ou mais. O comportamento das tarefas (regras, pontos, formulários) não muda.

## Clarifications

### Session 2026-12-09

- Q: Quais das propostas do design (seção 13) valem? → A: **Todas as propostas aprovadas**:
  D1 largura máxima de 1152 px no computador; D2 tarefas concluídas descem para um grupo recolhido
  "Concluídas (N)" quando houver 3 ou mais; D3 a coluna lateral rola com a página (não fica fixa);
  D4 vídeo do YouTube vira o botão "Assistir ao vídeo" que abre uma janela; D5 descrição do prêmio em
  uma linha, com o texto completo disponível ao passar o mouse e no regulamento; D6 visão "computador"
  no preview do construtor fica fora do escopo; D7 o visitante vê 4 tarefas e "Ver todas as N
  tarefas".

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Visitante entende a campanha e se inscreve sem rolar muito (Priority: P1)

Um visitante abre a página da campanha no celular ou no computador. Logo na primeira tela vê o
título, o resumo, quanto tempo falta, o que pode ganhar e o botão "Participar agora". As tarefas
aparecem como uma lista curta que mostra quanto vale cada uma.

**Why this priority**: é a primeira impressão e o ponto de conversão da campanha; hoje o botão de
inscrição fica a ≈ 1130 px do topo no celular.

**Independent Test**: abrir a página de uma campanha com 9 tarefas e 5 prêmios sem estar inscrito,
a 375 × 812 e a 1440 × 900, medir a altura total e conferir o que aparece sem rolar.

**Acceptance Scenarios**:

1. **Given** um visitante no computador (1440 × 900), **When** a página abre, **Then** o topo da
   campanha ocupa a largura toda e, abaixo, a inscrição e as tarefas ficam à esquerda e os prêmios,
   o ranking e o regulamento à direita; o botão "Participar agora" e o 1º prêmio aparecem sem rolar.
2. **Given** um visitante no celular (375 × 812), **When** a página abre, **Then** tudo fica em uma
   coluna e o botão "Participar agora" aparece sem rolar.
3. **Given** uma campanha com descrição longa, **When** a página abre, **Then** a descrição mostra 3
   linhas e um botão "Ver mais" que mostra o resto e vira "Ver menos".
4. **Given** uma campanha com 9 tarefas, **When** um visitante a abre, **Then** vê 4 tarefas (título,
   pontos, selos) e o botão "Ver todas as 9 tarefas"; as tarefas não têm ação até a inscrição.
5. **Given** um visitante no celular que rolou além do formulário de inscrição, **When** continua
   rolando, **Then** uma barra no rodapé oferece "Participar agora", que leva ao primeiro campo do
   formulário.
6. **Given** uma campanha com vídeo do YouTube, **When** o visitante toca em "Assistir ao vídeo",
   **Then** o vídeo abre numa janela; ele não ocupa espaço na página.

---

### User Story 2 - Participante inscrito cumpre as tarefas numa lista compacta (Priority: P1)

Um participante inscrito vê um resumo do seu progresso (pontos e tarefas concluídas) e a lista de
tarefas em linhas. Tarefas de link ("Visitar", "Curtir", "Seguir") têm o botão na própria linha;
tarefas com formulário abrem uma de cada vez.

**Why this priority**: é onde o participante passa a maior parte do tempo e onde está a maior parte
da altura da página hoje.

**Independent Test**: inscrever-se na campanha de 9 tarefas, conferir a altura com todas as linhas
fechadas, cumprir uma tarefa de link pela linha e uma de formulário pelo painel aberto.

**Acceptance Scenarios**:

1. **Given** um participante inscrito, **When** a página abre, **Then** o cartão de progresso mostra
   os pontos, "N de M tarefas concluídas" e os botões para indicar amigos (quando não há tarefa de
   indicação), e nenhuma tarefa abre sozinha.
2. **Given** uma tarefa de link disponível, **When** o participante toca no botão da linha, **Then**
   acontece o mesmo que hoje (abre o link e credita os pontos).
3. **Given** uma tarefa com formulário, **When** o participante abre a linha, **Then** aparece o
   mesmo conteúdo de hoje; ao abrir outra, a anterior fecha sem perder o que foi digitado.
4. **Given** um erro ao enviar uma tarefa que está fechada, **When** o erro chega, **Then** a tarefa
   abre e mostra a mensagem.
5. **Given** um participante com 3 ou mais tarefas concluídas (não diárias), **When** vê a lista,
   **Then** elas ficam num grupo recolhido "Concluídas (N)" no fim.
6. **Given** um participante no celular que rolou além do cartão de progresso, **When** continua
   rolando, **Then** a barra do rodapé mostra os pontos, "N de M tarefas" e "Próxima tarefa", que
   leva à próxima tarefa disponível (obrigatória primeiro), abre-a e põe o foco nela.
7. **Given** um participante que concluiu tudo, **When** abre a página, **Then** vê "Você concluiu
   todas as tarefas!", o convite para indicar amigos e a lista recolhida em "Ver tarefas concluídas
   (N)"; a barra do rodapé não aparece.

---

### User Story 3 - Prêmios, ranking e regulamento compactos (Priority: P2)

Prêmios aparecem como uma lista de linhas com miniatura, posição, nome e quantidade; o ranking como
uma lista curta; o regulamento como uma linha com link.

**Why this priority**: segunda maior fonte de altura, mas não bloqueia participação.

**Independent Test**: campanha com 5 prêmios e ranking de 10: conferir 3 prêmios e 3 posições no
celular, 5 e 5 no computador, e os botões "Ver todos".

**Acceptance Scenarios**:

1. **Given** 5 prêmios, **When** a página abre no celular, **Then** aparecem 3 e "Ver todos os 5
   prêmios"; no computador aparecem os 5.
2. **Given** um prêmio com descrição, **When** listado, **Then** a descrição aparece em uma linha
   (cortada se longa) junto da quantidade; o 1º prêmio tem destaque.
3. **Given** um ranking de 10, **When** a página abre, **Then** aparecem 3 (celular) ou 5
   (computador) e "Ver os 10 primeiros"; o participante atual fora do recorte aparece numa linha
   extra marcada "(você)".
4. **Given** campanha com prêmios, **When** a página abre no celular, **Then** o topo mostra "1º
   prêmio: {nome} e mais N prêmios", que leva à lista de prêmios.

---

### User Story 4 - Campanha encerrada, pausada ou agendada (Priority: P3)

**Acceptance Scenarios**:

1. **Given** uma campanha encerrada, **When** um visitante abre, **Then** vê "Inscrições encerradas"
   com a data e o aviso de que os ganhadores serão avisados por e-mail, sem a lista de tarefas; um
   inscrito vê também os pontos finais e as tarefas recolhidas; os ganhadores, quando houver, aparecem
   no lugar do ranking; sem barra no rodapé.
2. **Given** uma campanha pausada, **Then** a mensagem é "A participação está pausada no momento.".
3. **Given** uma campanha agendada, **Then** o contador diz "Começa em" e a inscrição fica
   desabilitada como hoje.

---

### User Story 5 - Preview do construtor continua igual ao celular (Priority: P3)

**Acceptance Scenarios**:

1. **Given** o organizador editando a campanha, **When** olha o preview, **Then** vê o layout de
   celular da página nova, sem rolagem horizontal, e nada no preview é clicável (como hoje).

### Edge Cases

- Campanha sem prêmios: sem seção de prêmios nem chamada de prêmio no topo.
- Campanha sem imagem de prêmio: miniatura com ícone de troféu.
- Títulos longos de tarefa e de prêmio: até 2 linhas visíveis; o nome completo continua disponível
  para leitores de tela.
- Descrição curta (até 3 linhas): sem botão "Ver mais".
- Campanha com 4 tarefas ou menos: sem "Ver todas".
- Largura intermediária (768 px): layout de uma coluna centralizada; duas colunas a partir de 896 px
  de largura útil.
- Zoom de 200 % no computador: layout de uma coluna, sem rolagem horizontal.
- Imagem de fundo (Cobrir, Mosaico, Fixa) e tons claro/escuro: todas as seções continuam legíveis.
- Usuário que pede menos movimento: sem animação de setas e rolagem instantânea.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: A página MUST ter dois arranjos escolhidos pela largura disponível para a página (não
  pela largura da janela): uma coluna abaixo de 896 px; duas colunas a partir de 896 px, com largura
  máxima de 1152 px.
- **FR-002**: No arranjo de duas colunas, o topo da campanha MUST ocupar as duas colunas; a coluna
  principal MUST conter inscrição ou progresso e as tarefas; a lateral MUST conter prêmios, ranking e
  regulamento, e rola com a página.
- **FR-003**: A ordem de leitura e de navegação por teclado MUST ser a mesma nos dois arranjos: topo,
  inscrição/progresso, tarefas, prêmios, ranking, regulamento, barra do rodapé, rodapé.
- **FR-004**: O topo MUST reunir título, descrição (3 linhas + "Ver mais"/"Ver menos" só quando há
  mais texto), contador compacto com número de participantes e, se houver, o botão "Assistir ao
  vídeo", que abre o vídeo numa janela e só o carrega ao abrir.
- **FR-005**: No arranjo de uma coluna, o topo MUST mostrar a chamada "1º prêmio: {nome}" (e "e mais
  N prêmios") que leva à lista de prêmios.
- **FR-006**: O formulário de inscrição MUST manter os mesmos campos, regras e mensagens; no arranjo
  largo, os campos podem ficar lado a lado.
- **FR-007**: O participante inscrito MUST ver um cartão de progresso com pontos, "N de M tarefas
  concluídas" e, quando não houver tarefa de indicação, botões para copiar o link e compartilhar por
  WhatsApp e e-mail.
- **FR-008**: Cada tarefa MUST aparecer como uma linha com ícone, título, pontos, selos (obrigatória,
  diária) e estado (concluída, feita hoje, bloqueada com o motivo).
- **FR-009**: Tarefas de link disponíveis MUST ter o botão de ação na própria linha, com o mesmo
  efeito de hoje; tarefas com formulário, instruções ou descrição MUST abrir o conteúdo atual ao tocar
  na linha, uma por vez, preservando o que foi digitado.
- **FR-010**: Nenhuma tarefa MUST abrir sozinha ao carregar; a tarefa MUST abrir sozinha quando
  chegar um erro de envio para ela ou quando o participante for levado a ela por "Próxima tarefa".
- **FR-011**: O visitante MUST ver no máximo 4 tarefas, sem ação, com "Ver todas as N tarefas" e a
  indicação de que precisa se inscrever para liberar.
- **FR-012**: Com 3 ou mais tarefas concluídas (não diárias), elas MUST descer para um grupo
  recolhido "Concluídas (N)" no fim da lista.
- **FR-013**: Prêmios MUST aparecer em linhas (miniatura, posição, nome em até 2 linhas, quantidade e
  descrição ou pontos mínimos em 1 linha), com destaque no 1º; 3 visíveis no celular e 5 no
  computador, com "Ver todos os N prêmios" / "Ver menos".
- **FR-014**: O ranking MUST aparecer como lista curta (3 no celular, 5 no computador) com "Ver os N
  primeiros"; o participante atual MUST aparecer marcado, numa linha extra quando estiver fora do
  recorte.
- **FR-015**: O regulamento MUST ocupar uma linha com o link "Ler regulamento" (nova aba).
- **FR-016**: No arranjo de uma coluna MUST existir uma barra no rodapé que só aparece depois que o
  cartão de inscrição/progresso sai da tela por cima: "Participar agora" para visitante; pontos, "N
  de M tarefas" e "Próxima tarefa" para inscrito; ausente quando tudo foi concluído ou a campanha não
  está aberta.
- **FR-017**: Os estados encerrada, pausada e agendada MUST seguir a User Story 4.
- **FR-018**: O preview do construtor MUST mostrar o arranjo de uma coluna sem mudanças no construtor.
- **FR-019**: As cores do organizador, os tons claro/escuro e os modos de imagem de fundo MUST
  continuar funcionando em todas as seções novas.
- **FR-020**: Todos os textos novos MUST existir em português, inglês e espanhol.
- **FR-021**: Regras de tarefas, pontos, inscrição e indicação MUST permanecer iguais (mudança só de
  apresentação).

### Key Entities

Sem dados novos. Usa os dados atuais da campanha, das tarefas, dos prêmios, do ranking e do
participante.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Campanha de 9 tarefas e 5 prêmios, visitante: altura total ≤ 2450 px a 375 × 812 (hoje
  5215) e ≤ 1600 px a 1440 × 900 (hoje 5031).
- **SC-002**: Mesma campanha, inscrito com todas as tarefas fechadas: ≤ 2450 px a 375 e ≤ 1650 px a
  1440.
- **SC-003**: Campanha `demo` (3 tarefas, 2 prêmios), visitante: ≤ 2000 px a 375 (hoje 3325) e ≤ 1300
  px a 1440 (hoje 3293).
- **SC-004**: O botão "Participar agora" visível sem rolar a 375 × 812 e a 1440 × 900; o 1º prêmio
  visível sem rolar a 1440 × 900.
- **SC-005**: Nenhuma rolagem horizontal a 320, 375, 768, 1024, 1280, 1440 e 1920 px e no preview do
  construtor.
- **SC-006**: 0 violações de acessibilidade WCAG 2.1 A/AA a 375 e 1440 px nos estados visitante,
  inscrito, tudo concluído e encerrada, nos tons claro e escuro e com imagem de fundo.
- **SC-007**: Todas as tarefas continuam cumpríveis com o mesmo resultado de pontos de hoje (testes
  existentes de tarefas continuam passando).

## Assumptions

- O design de referência é `docs/design/campaign-page-layout.md` (com §13 aprovado) e o mockup; em
  conflito, esta spec prevalece.
- O widget embarcável continua com o layout atual (fora do escopo); o cartão de tarefa atual segue
  disponível para ele.
- A visão "computador" no preview do construtor fica para depois (D6).
- A campanha de medição com 9 tarefas e 5 prêmios é a `layout12` do banco local (ou equivalente
  recriada pela API).
- Nenhuma mudança de backend é necessária.
