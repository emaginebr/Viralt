# Feature Specification: Filtro por marca, logo da marca e página da campanha com desempenho

**Feature Branch**: `015-campaign-insights`
**Created**: 2026-12-11
**Status**: Draft
**Input**: User description: "Faça algumas melhorias: - Na lista de campanhas, crie um filtro por marca; - Na campanha use a logomarca da marca de forma obrigatória; - Reformule a página da campanha: - Mostre a previa na mesma posição do cadastro - Mostre graficos de desempenho, com a quantidade de cadastros por diaria - Mostre outro grafico com o entry que está dando mais retorno"

## Contexto

Desde a feature 014 toda campanha pertence a uma **marca** (nome, logo, site, e-mail de contato e
perfis sociais). Três lacunas ficaram:

- a lista de campanhas do painel não permite ver só as campanhas de uma marca;
- o logo exibido na campanha ainda pode ser o **logo antigo da própria campanha** (legado), e uma
  marca pode existir sem logo — então a identidade visual da campanha nem sempre é a da marca;
- a página da campanha no painel (`/campaigns/{id}`) mostra só três números (participantes,
  pontos, visualizações), atalhos e o código de incorporação: o organizador não vê a campanha como o
  participante vê, nem como ela evolui no tempo, nem quais tarefas trazem resultado.

## Clarifications

### Session 2026-12-11

- Q: Campanhas com logo legado diferente do logo da marca? → A: passam a mostrar o logo da marca na hora; o logo legado é descartado.
- Q: O logo passa a ser obrigatório na marca? → A: não; marca sem logo é permitida e a campanha fica sem logo.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Ver o desempenho da campanha em gráficos (Priority: P1)

O organizador abre a página de uma campanha no painel e vê, além dos números totais, um gráfico com
a **quantidade de cadastros por dia** e outro com as **tarefas (métodos de pontuar) que mais dão
retorno**, para decidir onde investir divulgação e quais tarefas manter, destacar ou remover.

**Why this priority**: é o pedido de maior valor: hoje o organizador não tem nenhuma visão de
evolução nem de eficácia das tarefas sem exportar dados.

**Independent Test**: criar uma campanha com algumas tarefas, cadastrar participantes em dias
diferentes e cumprir tarefas; abrir a página da campanha e conferir que os gráficos batem com os
dados (cadastros de cada dia e ranking das tarefas).

**Acceptance Scenarios**:

1. **Given** uma campanha com cadastros em vários dias, **When** o organizador abre a página da
   campanha, **Then** vê um gráfico com um ponto/barra por dia do período, com a quantidade de novos
   participantes de cada dia, incluindo os dias sem cadastro (valor zero).
2. **Given** uma campanha com tarefas cumpridas, **When** o organizador abre a página da campanha,
   **Then** vê um gráfico com as tarefas ordenadas da que mais deu retorno para a que menos deu,
   com o nome (título) de cada tarefa e o valor medido.
3. **Given** uma campanha sem nenhum participante, **When** o organizador abre a página, **Then** os
   gráficos mostram um estado vazio explicativo ("Ainda não há cadastros"), sem erro.
4. **Given** uma campanha de outro organizador, **When** alguém tenta ver o desempenho dela,
   **Then** recebe "não encontrada", como nas demais leituras do painel.

---

### User Story 2 - Ver a prévia da campanha na página da campanha (Priority: P2)

Na página da campanha, o organizador vê a **prévia da página pública** na mesma posição em que ela
aparece no construtor (coluna à direita, no formato de celular), ao lado das informações e gráficos,
sem precisar abrir a página pública nem entrar em edição.

**Why this priority**: dá contexto visual imediato e consistência com o construtor; depende só de
dados que a página já carrega.

**Independent Test**: abrir a página de uma campanha com capa, cores, tarefas e prêmios e conferir
que a prévia mostra a mesma página que o construtor mostra na sua prévia, na mesma posição e
tamanho, nas três larguras do painel.

**Acceptance Scenarios**:

1. **Given** o painel em tela larga, **When** o organizador abre a página da campanha, **Then** a
   prévia aparece na coluna à direita, com a mesma largura e aparência da prévia do construtor, e o
   conteúdo (números, gráficos, atalhos, código de incorporação) fica à esquerda.
2. **Given** o painel em largura média ou estreita, **When** o organizador abre a página, **Then** a
   prévia se comporta como no construtor nessas larguras (reduzida ou atrás de um botão "Ver
   prévia"), sem quebrar o layout.
3. **Given** a prévia exibida, **When** o organizador clica em botões dentro dela, **Then** nada é
   enviado (é apenas visualização, como no construtor).

---

### User Story 3 - Filtrar a lista de campanhas por marca (Priority: P2)

Na lista de campanhas do painel, o organizador escolhe uma marca e vê só as campanhas dela,
combinando com a busca por texto e o filtro de status que já existem.

**Why this priority**: com várias marcas por conta (até 10), a lista mistura empresas; o filtro é
simples e muito usado.

**Independent Test**: com duas marcas e campanhas em cada uma, escolher uma marca no filtro e
conferir que só as campanhas dela aparecem, com a contagem e a paginação corretas.

**Acceptance Scenarios**:

1. **Given** campanhas de duas marcas, **When** o organizador escolhe a marca A no filtro, **Then**
   a lista mostra só as campanhas da marca A e a contagem de resultados reflete isso.
2. **Given** um filtro de marca ativo, **When** o organizador também digita uma busca ou escolhe um
   status, **Then** os filtros se combinam (todas as condições).
3. **Given** um filtro de marca ativo, **When** o organizador limpa os filtros, **Then** volta a ver
   todas as campanhas.
4. **Given** uma conta com uma única marca, **When** o organizador abre a lista, **Then** o filtro
   de marca pode ser omitido ou exibido, sem atrapalhar (não é obrigatório usá-lo).

---

### User Story 4 - Logo da campanha sempre vem da marca (Priority: P3)

O logo mostrado na página pública, na prévia, nos widgets e nos e-mails ao participante é sempre o
**logo da marca** da campanha; o organizador troca o logo em um lugar só (a marca).

**Why this priority**: consolida a regra de identidade da feature 014; é pequeno, mas muda o que
páginas já publicadas exibem.

**Independent Test**: em uma campanha com logo antigo próprio e uma marca com outro logo, abrir a
página pública e conferir que aparece o logo da marca; trocar o logo da marca e conferir que a
página muda.

**Acceptance Scenarios**:

1. **Given** uma campanha com logo legado próprio, **When** a página pública é aberta, **Then** o
   logo exibido é o da marca, na hora (o logo legado da campanha é descartado, inclusive nas campanhas
   já publicadas).
2. **Given** uma marca sem logo, **When** o organizador tenta criar uma campanha com ela ou salvar a
   marca, **Then** a operação é permitida (logo da marca continua opcional) e a campanha fica sem
   logo enquanto a marca não tiver um; nenhum logo próprio da campanha é usado no lugar.
3. **Given** a marca teve o logo trocado, **When** qualquer campanha dela é aberta, **Then** mostra o
   novo logo, sem editar a campanha.

---

### Edge Cases

- Campanha com cadastros em um único dia, ou com período muito longo (ex.: 6 meses): o gráfico diário
  continua legível (rolagem ou agrupamento visual sem perder os valores por dia).
- Dias sem cadastro dentro do período aparecem com zero (a série não "pula" dias).
- Dias são contados no **fuso horário da campanha**, como as tarefas diárias.
- Campanha ainda não iniciada (início no futuro) sem cadastros: estado vazio, sem erro.
- Campanha encerrada: o gráfico cobre do início ao fim da campanha (não até hoje).
- Participantes desqualificados ou excluídos não contam nos gráficos.
- Tarefa excluída depois de ter sido cumprida não aparece no ranking; tarefa sem nenhuma conclusão
  aparece com zero (para o organizador ver que ela não está funcionando).
- Envios pendentes ou recusados (upload, compra) não contam como retorno; só os aprovados.
- Campanha com muitas tarefas (ex.: 20+): o gráfico de tarefas mostra todas de forma legível
  (rótulos truncados com o título completo acessível).
- Marca excluída não aparece no filtro; filtro de marca com zero campanhas mostra o estado vazio da
  lista.
- A prévia da campanha na página de detalhe não pode registrar visualização nem participação.

## Requirements *(mandatory)*

### Functional Requirements

**Filtro por marca (lista de campanhas)**

- **FR-001**: A lista de campanhas do painel MUST oferecer um filtro por marca com as marcas do
  organizador (nome; logo quando houver) e a opção "Todas as marcas".
- **FR-002**: O filtro de marca MUST se combinar com a busca por texto e o filtro de status
  existentes, e refletir na contagem de resultados e na paginação.
- **FR-003**: O filtro escolhido SHOULD ser preservado ao voltar para a lista (ex.: pelo endereço da
  página), para que o organizador não perca o filtro ao abrir e voltar de uma campanha.
- **FR-004**: O acesso por MCP à lista de campanhas MUST aceitar o mesmo filtro por marca.

**Logo da marca obrigatório na campanha**

- **FR-005**: O logo exibido em todos os lugares que representam a campanha para o participante
  (página pública, widget, prévia, e-mails) MUST ser o logo da marca da campanha; o logo próprio
  (legado) da campanha deixa de ter prioridade.
- **FR-006**: Campanhas com logo legado próprio MUST passar a exibir o logo da marca imediatamente
  após a entrega, inclusive as publicadas; o logo legado é descartado (não é copiado para a marca) e
  deixa de ser gravado em qualquer fluxo (criação, edição, duplicação, MCP).
- **FR-007**: O logo da marca continua opcional: marca sem logo pode ser salva e usada em campanhas,
  e nesse caso a campanha é exibida sem logo (com o nome da marca), sem recorrer ao logo legado.

**Página da campanha (painel)**

- **FR-008**: A página da campanha MUST exibir a prévia da página pública usando a mesma
  apresentação da prévia do construtor (mesmo componente de página, mesmos dados, mesmo formato de
  celular) e na mesma posição relativa (coluna lateral direita em tela larga; reduzida ou atrás de
  "Ver prévia" nas larguras menores, como no construtor).
- **FR-009**: A prévia MUST ser somente visualização: não registra visualizações, cadastros nem
  conclusões de tarefas.
- **FR-010**: A página da campanha MUST exibir um gráfico de **cadastros por dia**: para cada dia do
  período da campanha (do início — ou do primeiro cadastro, se anterior — até o fim da campanha ou
  hoje, o que vier primeiro), a quantidade de novos participantes daquele dia, com zero nos dias sem
  cadastro.
- **FR-011**: Os dias do gráfico MUST ser contados no fuso horário da campanha.
- **FR-012**: A página da campanha MUST exibir um gráfico das **tarefas com mais retorno**, ordenadas
  da maior para a menor, considerando todas as tarefas atuais da campanha (inclusive as com zero).
- **FR-013**: O "retorno" de cada tarefa MUST ser medido pela **quantidade de conclusões aprovadas**
  da tarefa (cada vez que um participante cumpre a tarefa e ela é aceita; tarefas diárias contam
  cada dia cumprido), e o gráfico SHOULD mostrar também os **pontos gerados** pela tarefa e o
  **número de participantes distintos** que a cumpriram (como detalhe/legenda), para que o
  organizador compare volume e valor.
- **FR-014**: Participantes desqualificados ou excluídos e envios pendentes/recusados MUST NOT entrar
  nas contagens dos gráficos.
- **FR-015**: Os gráficos MUST ter estado de carregamento, estado vazio explicativo e estado de erro
  que não quebra o resto da página.
- **FR-016**: Os gráficos MUST ser acessíveis: título, descrição, valores legíveis por leitor de tela
  (ex.: tabela equivalente ou rótulos) e cores do tema do painel.
- **FR-017**: Os dados de desempenho MUST ser restritos ao dono da campanha (campanha de outro
  organizador → "não encontrada"), inclusive quando lidos por token de acesso pessoal (MCP).
- **FR-018**: O MCP MUST expor os mesmos dados de desempenho (cadastros por dia e retorno por tarefa)
  ao organizador.
- **FR-019**: A página da campanha MUST manter os números totais, os atalhos (participantes,
  ganhadores, editar) e o código de incorporação que já existem.

### Key Entities *(include if feature involves data)*

- **Desempenho diário da campanha**: série de pares (dia no fuso da campanha, quantidade de novos
  participantes válidos), calculada a partir dos participantes da campanha; não é armazenada.
- **Retorno por tarefa**: para cada tarefa da campanha — título, tipo, quantidade de conclusões
  aprovadas, pontos gerados e participantes distintos; calculado a partir das conclusões; não é
  armazenado.
- **Marca** (existente, feature 014): passa a ser a única fonte do logo exibido nas campanhas.
- **Campanha** (existente): o logo próprio (legado) deixa de ser usado na exibição.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: O organizador identifica o dia com mais cadastros e a tarefa com mais retorno de uma
  campanha em menos de 10 segundos ao abrir a página da campanha, sem exportar dados.
- **SC-002**: Os valores dos gráficos conferem 100% com a contagem manual dos participantes e das
  conclusões aprovadas da campanha (testado com dados conhecidos, incluindo dias zerados e fuso).
- **SC-003**: A página da campanha com prévia e gráficos fica utilizável em até 2 segundos para uma
  campanha com 10.000 participantes e 6 meses de duração.
- **SC-004**: Com o filtro de marca, o organizador encontra as campanhas de uma marca em um único
  passo, e o filtro combinado com busca e status nunca mostra campanha de outra marca.
- **SC-005**: 100% das páginas públicas, prévias, widgets e e-mails de campanhas exibem o logo da
  marca da campanha após a entrega.
- **SC-006**: A prévia na página da campanha é visualmente idêntica à prévia do construtor para a
  mesma campanha nas três larguras de painel.

## Assumptions

- "Cadastros" = novos participantes da campanha (registro na campanha), não pontos nem visualizações.
- "Entry que está dando mais retorno" = método de pontuar (tarefa) com mais conclusões aprovadas;
  pontos gerados e participantes distintos aparecem como informação complementar.
- O período do gráfico diário vai do início da campanha (ou do primeiro cadastro, se anterior) até o
  fim da campanha ou hoje; não há seletor de período nesta entrega.
- Os gráficos são calculados na hora a partir dos dados existentes; não há nova tabela de métricas.
- A prévia usa os dados salvos da campanha (não há edição na página de detalhe).
- O filtro de marca usa as marcas da própria conta (máximo 10).
- Visualizações por dia e origem dos cadastros (indicação × direto) ficam fora do escopo.
- Toda nova leitura do organizador ganha a ferramenta MCP correspondente na mesma entrega (regra do
  projeto).
