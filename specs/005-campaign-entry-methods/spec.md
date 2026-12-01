# Feature Specification: Métodos de pontuar, novo fluxo de criação e preview da campanha

**Feature Branch**: `005-campaign-entry-methods`
**Created**: 2026-12-01
**Status**: Draft
**Input**: User description: "Correções gerais: para ganhar o concurso o participante faz tarefas (normalmente em redes sociais). A criação da campanha segue os passos Informações básicas → Métodos de pontuar → Prêmios → Login (opcional) → Aparência (opcional) → Revisar e Publicar. Os métodos de pontuar trazem as ações e os pontos que valem. Começar só pela ação 'Visit Page' (Entry Label, prêmio em pontos, Worth # entries, URL, Daily Entry, Mandatory, Unlock after # of entries); com exceção da URL, os demais campos valem para todas as ações. O ícone de olho leva à página da campanha, que deve ser mobile-first, e um preview dessa página aparece durante todo o formulário."

## Clarifications

### Session 2026-12-01

- Q: "Prêmio em pontos" e "Worth # entries" são o mesmo campo? → A: Sim, um único campo "Pontos"; cada ponto é uma entrada no sorteio e soma no ranking.
- Q: Onde ficam as configurações atuais (pixels, e-mail de boas-vindas, VPN/países, termos, redirecionamento)? → A: Num 7º passo opcional "Configurações", antes de Revisar e Publicar.

## Conceito

Uma campanha Viralt é um concurso em que o **participante ganha pontos cumprindo tarefas** definidas
pelo organizador (seguir um perfil, visitar uma página, indicar amigos...). Cada tarefa é um **método
de pontuar** (no SweepWidget, *entry method*): diz o que o participante precisa fazer e quantos pontos
(entradas) ele ganha ao fazer. Quanto mais pontos, mais chances no sorteio ou melhor posição no
ranking, conforme o tipo da campanha.

O catálogo de ações é longo (redes sociais, newsletter, indicação, upload, código secreto, compras,
avaliações...) e será entregue aos poucos. **Esta feature entrega a estrutura comum a todas as ações
e uma única ação: "Visitar página" (Visit Page).**

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Configurar métodos de pontuar com "Visitar página" (Priority: P1)

O organizador, ao criar ou editar uma campanha, chega ao passo **Métodos de pontuar**, abre o catálogo
de ações, escolhe "Visitar página" e preenche: rótulo da tarefa, pontos que vale, URL, se pode ser
repetida diariamente, se é obrigatória e a partir de quantos pontos ela é liberada. Pode adicionar
várias tarefas, editar, remover e reordenar.

**Why this priority**: sem métodos de pontuar a campanha não tem mecânica — é o coração do produto e o
ponto que o usuário diz que "não ficou claro".

**Independent Test**: criar uma campanha com duas tarefas "Visitar página" (uma obrigatória, outra
liberada após 5 pontos), salvar, reabrir a edição e conferir que as duas voltam com todos os valores.

**Acceptance Scenarios**:

1. **Given** o passo Métodos de pontuar vazio, **When** o organizador abre o catálogo, **Then** vê as
   ações agrupadas por categoria, com "Visitar página" disponível e as demais marcadas como
   "em breve" (não selecionáveis).
2. **Given** o formulário de "Visitar página" aberto, **When** salva sem URL válida (http/https) ou com
   pontos menor que 1, **Then** o formulário aponta o campo inválido e não adiciona a tarefa.
3. **Given** duas tarefas adicionadas, **When** o organizador muda a ordem, **Then** a nova ordem é a
   mesma exibida ao participante e no preview.
4. **Given** uma campanha salva com tarefas, **When** o organizador reabre a edição, **Then** todas as
   tarefas voltam com rótulo, pontos, URL, diária, obrigatória e desbloqueio preservados.
5. **Given** a tentativa de publicar uma campanha sem nenhuma tarefa, **When** clica em Publicar,
   **Then** o passo Revisar indica que é preciso ao menos um método de pontuar.

---

### User Story 2 - Participante cumpre a tarefa "Visitar página" e ganha pontos (Priority: P1)

Na página pública da campanha, já inscrito, o participante vê a lista de tarefas com o rótulo e os
pontos de cada uma. Ao tocar em "Visitar página", a URL abre em nova aba e os pontos são creditados.
Tarefas bloqueadas mostram quantos pontos faltam para liberar.

**Why this priority**: fecha o ciclo de valor — sem isso a configuração da US1 não tem efeito.

**Independent Test**: inscrever-se numa campanha com uma tarefa de 3 pontos, cumprir a tarefa e ver o
total subir para 3 e a tarefa marcada como concluída; recarregar a página e o estado se mantém.

**Acceptance Scenarios**:

1. **Given** um participante inscrito e uma tarefa não diária, **When** cumpre a tarefa, **Then** ganha
   os pontos configurados uma única vez e a tarefa aparece como concluída.
2. **Given** uma tarefa diária já cumprida hoje, **When** o participante volta no dia seguinte,
   **Then** pode cumpri-la de novo e ganha os pontos novamente; no mesmo dia, não.
3. **Given** uma tarefa com desbloqueio em 5 pontos e o participante com 2, **When** vê a lista,
   **Then** a tarefa aparece bloqueada com "faltam 3 pontos" e não pode ser cumprida.
4. **Given** uma tarefa obrigatória não cumprida, **When** o participante tenta cumprir outra tarefa,
   **Then** a obrigatória fica destacada e as demais só liberam depois dela.
5. **Given** um visitante não inscrito, **When** tenta cumprir uma tarefa, **Then** é levado primeiro ao
   formulário de inscrição.

---

### User Story 3 - Novo fluxo de criação em 7 passos (Priority: P2)

O construtor de campanhas passa a seguir a ordem: **Informações básicas → Métodos de pontuar →
Prêmios → Login (opcional) → Aparência (opcional) → Configurações (opcional) → Revisar e Publicar**. Os passos opcionais podem ser
pulados sem bloquear a publicação.

**Why this priority**: organiza a experiência em torno da mecânica; depende da US1 para o passo novo.

**Independent Test**: criar uma campanha percorrendo só os passos obrigatórios (pulando Login, Aparência e
Configurações) e publicá-la com sucesso.

**Acceptance Scenarios**:

1. **Given** o construtor aberto, **When** o organizador vê os passos, **Then** eles aparecem nessa
   ordem, com Login, Aparência e Configurações marcados como opcionais.
2. **Given** os passos obrigatórios completos, **When** o organizador vai direto a Revisar, **Then**
   consegue publicar sem passar pelos opcionais (que usam valores padrão).
3. **Given** o passo Revisar, **When** o organizador o abre, **Then** vê o resumo de cada passo, incluindo
   a lista de métodos de pontuar com os pontos de cada um, e um atalho para editar cada passo.

---

### User Story 4 - Preview da página da campanha durante a criação (Priority: P2)

Em todos os passos do construtor, o organizador vê ao lado um preview da página pública da campanha,
atualizado conforme preenche (título, descrição, imagem, prêmios, tarefas, aparência).

**Why this priority**: torna claro "como funciona" para o organizador, que é a queixa principal.

**Independent Test**: digitar o título no passo 1 e adicionar uma tarefa no passo 2; o preview reflete
as duas mudanças sem salvar.

**Acceptance Scenarios**:

1. **Given** um campo alterado em qualquer passo, **When** o organizador digita, **Then** o preview
   mostra a mudança em até 1 segundo, sem precisar salvar.
2. **Given** uma tela larga (desktop), **When** o construtor está aberto, **Then** o preview fica
   visível ao lado do formulário, no formato de celular.
3. **Given** uma tela estreita (celular), **When** o construtor está aberto, **Then** o preview fica
   atrás de um botão "Ver preview" que o abre em tela cheia e fecha voltando ao mesmo ponto.
4. **Given** o preview, **When** o organizador toca numa tarefa dentro dele, **Then** nada é
   registrado (o preview não cria inscrições nem pontos).

---

### User Story 5 - Página pública mobile-first e atalho do olho (Priority: P3)

A página pública da campanha é desenhada primeiro para celular (uma coluna, botões grandes, tarefas
em cartões). No painel, o ícone de olho na lista de campanhas abre essa página pública.

**Why this priority**: a maioria dos participantes chega por redes sociais no celular; o atalho é uma
correção pequena.

**Independent Test**: abrir `/c/<slug>` a 375 px de largura sem rolagem horizontal e com todos os
botões de tarefa tocáveis; clicar no olho da lista e cair na página pública.

**Acceptance Scenarios**:

1. **Given** a lista de campanhas, **When** o organizador clica no olho, **Then** abre a página pública
   da campanha em nova aba.
2. **Given** a página pública a 375 px, **When** carregada, **Then** não há rolagem horizontal e cada
   alvo de toque tem pelo menos 44×44 px.
3. **Given** a página pública a 1280 px, **When** carregada, **Then** o conteúdo continua legível
   numa coluna centralizada (sem esticar até as bordas).

### Edge Cases

- Tarefa com desbloqueio maior que a soma de pontos de todas as outras tarefas: o construtor avisa que
  ela nunca será liberada.
- Tarefa obrigatória com desbloqueio > 0: o construtor impede a combinação (obrigatória precisa estar
  liberada desde o início).
- Organizador remove uma tarefa que participantes já cumpriram: os pontos já ganhos são mantidos; a
  tarefa some da lista pública.
- Organizador muda os pontos de uma tarefa após participantes a cumprirem: vale só para cumprimentos
  novos.
- URL da tarefa fora do ar: o participante ganha os pontos ao abrir o link mesmo assim (não há como
  verificar a visita).
- Campanha encerrada ou fora do período: as tarefas aparecem desabilitadas.
- Diária: o "dia" vira à meia-noite no fuso da campanha.

## Requirements *(mandatory)*

### Functional Requirements

**Estrutura comum dos métodos de pontuar**

- **FR-001**: Todo método de pontuar MUST ter os campos comuns: rótulo (texto exibido ao participante),
  pontos que vale (inteiro ≥ 1), diária (sim/não), obrigatória (sim/não) e desbloqueio a partir de N
  pontos (inteiro ≥ 0; 0 = liberada desde o início).
- **FR-002**: Cada tipo de ação MAY ter campos próprios além dos comuns; para "Visitar página", o único
  campo próprio é a URL (http/https, obrigatória).
- **FR-003**: O sistema MUST oferecer um catálogo de ações agrupado por categoria (Redes sociais,
  Engajamento, Compras, Outros...), listando as ações do SweepWidget; só "Visitar página" é
  selecionável nesta entrega, as demais aparecem como "em breve".
- **FR-004**: O organizador MUST poder adicionar, editar, remover e reordenar métodos de pontuar; a
  ordem definida é a usada na página pública e no preview.
- **FR-005**: O rótulo MUST vir pré-preenchido com um texto padrão da ação (ex.: "Visite nossa página")
  e ser editável; os pontos começam em 1.
- **FR-006**: O sistema MUST impedir publicar campanha sem ao menos um método de pontuar.
- **FR-007**: O sistema MUST impedir tarefa obrigatória com desbloqueio > 0 e avisar quando o
  desbloqueio de uma tarefa for inalcançável.

**Participação**

- **FR-008**: O participante inscrito MUST ver as tarefas na ordem definida, com rótulo, pontos e estado
  (disponível, concluída, bloqueada com "faltam N pontos", disponível de novo amanhã).
- **FR-009**: Ao cumprir "Visitar página", o sistema MUST abrir a URL em nova aba e creditar os pontos
  configurados ao participante.
- **FR-010**: Tarefa não diária MUST ser creditada no máximo uma vez por participante; tarefa diária,
  no máximo uma vez por dia por participante.
- **FR-011**: Enquanto houver tarefa obrigatória não cumprida, as demais MUST ficar indisponíveis.
- **FR-012**: Tarefa bloqueada MUST liberar automaticamente quando o total de pontos do participante
  atingir o desbloqueio.
- **FR-013**: As regras de FR-010 a FR-012 MUST ser garantidas pelo servidor, não só pela interface.

**Fluxo de criação**

- **FR-014**: O construtor MUST ter os passos, nesta ordem: Informações básicas, Métodos de pontuar,
  Prêmios, Login (opcional), Aparência (opcional), Configurações (opcional), Revisar e Publicar.
- **FR-015**: O passo Login MUST reunir como o participante se identifica: campos pedidos na inscrição
  (nome, e-mail, telefone) e verificação de e-mail. Se pulado, vale o padrão: nome e e-mail
  obrigatórios, sem verificação.
- **FR-016**: As configurações hoje no passo "Configurações" (rastreamento, e-mail de boas-vindas,
  proteção, termos, redirecionamento) MUST continuar editáveis num 7º passo opcional,
  **Configurações**, logo antes de Revisar e Publicar. Se pulado, valem os padrões atuais.
- **FR-017**: O passo Revisar MUST mostrar o resumo de todos os passos, com atalho para editar cada um,
  e listar pendências que impedem a publicação.

**Preview**

- **FR-018**: Todos os passos MUST exibir um preview da página pública, atualizado a partir dos dados
  ainda não salvos, sem criar inscrições nem pontos.
- **FR-019**: Em telas largas o preview MUST ficar visível ao lado do formulário em formato de celular;
  em telas estreitas, acessível por um botão que o abre em tela cheia.

**Página pública e atalhos**

- **FR-020**: O ícone de olho na lista de campanhas MUST abrir a página pública da campanha em nova aba.
- **FR-021**: A página pública MUST ser projetada mobile-first: uma coluna, sem rolagem horizontal a
  partir de 320 px, alvos de toque ≥ 44×44 px, e coluna centralizada de largura limitada em telas
  largas.
- **FR-022**: Os textos novos MUST existir em pt, en e es e manter WCAG 2.1 AA (como o restante do
  painel).

### Key Entities

- **Método de pontuar (entry method)**: tarefa de uma campanha. Atributos comuns: tipo de ação, rótulo,
  pontos, diária, obrigatória, desbloqueio, ordem. Atributos específicos por tipo (Visitar página: URL).
- **Tipo de ação**: item do catálogo (ex.: Visitar página, Seguir no Instagram), com categoria, ícone,
  rótulo padrão, campos próprios e se já está disponível.
- **Cumprimento de tarefa**: registro de que um participante cumpriu um método de pontuar, com data e
  pontos ganhos; base do total de pontos e das regras de diária.
- **Participante**: inscrito na campanha; seu total de pontos determina desbloqueios e chances.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Um organizador cria e publica uma campanha com uma tarefa "Visitar página" em menos de
  3 minutos, sem consultar ajuda.
- **SC-002**: Em 100% dos testes, um participante não consegue ganhar pontos duas vezes pela mesma
  tarefa não diária, nem duas vezes no mesmo dia por uma tarefa diária, nem cumprir tarefa bloqueada.
- **SC-003**: O preview reflete qualquer alteração do formulário em até 1 segundo.
- **SC-004**: A página pública a 375 px não tem rolagem horizontal e passa na auditoria de
  acessibilidade com 0 violações A/AA.
- **SC-005**: Todas as tarefas salvas reabrem na edição com 100% dos campos preservados.

## Assumptions

- "Visitar página" não tem verificação real: abrir o link conta como cumprido (mesmo padrão do
  SweepWidget).
- Pontos e "entradas" são a mesma unidade: cada ponto conta como uma entrada no sorteio e soma no
  ranking. "Prêmio em pontos" e "Worth # entries" são o mesmo campo, exibido como **Pontos**.
- As demais ações do catálogo serão especificadas em features futuras, cada uma com seus campos
  próprios; a estrutura comum desta feature não muda.
- O tipo da campanha (sorteio, ranking, concurso, cupom) e as regras de sorteio continuam como estão.
- Campanhas existentes sem métodos de pontuar continuam acessíveis; só a publicação nova exige ao menos
  um.
- O fuso da campanha já existe nos dados da campanha; se não houver, usa-se o fuso de Brasília.
- Login social do participante (entrar com Google/Facebook) está fora do escopo.
