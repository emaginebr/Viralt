# Feature Specification: Mapeamento das formas de pontuar e liberação das mais simples

**Feature Branch**: `008-simple-entry-methods`
**Created**: 2026-12-06
**Status**: Draft
**Input**: User description: "mapeia e implemente as outras formas de pontuar. Mapeie as mais simples e implemente nessa spec"

## Clarifications

### Session 2026-12-06

- Q: Até que nível esta feature libera? → A: **Níveis 1 e 2** (40 ações): as 35 de link e as 5 de resposta (código secreto, pergunta bônus, ação personalizada, carteira de criptomoedas e adicionar à agenda). Os níveis 3 e 4 continuam "Em breve".
- Q: Onde o organizador vê as respostas? → A: Na **tela de participantes da campanha**, com as respostas de cada tarefa por participante. Exportação em planilha fica fora.

## Contexto

O catálogo de métodos de pontuar tem 49 ações, mas só **Visitar página** está disponível. As
outras 48 aparecem no construtor com o selo "Em breve". Em Visitar página, o participante abre um
link e ganha os pontos, sem verificação real (sistema de honra, como no SweepWidget).

Esta feature faz duas coisas:

1. **Mapeia** as 48 ações restantes por complexidade, conforme o mapa abaixo. O mapa vira a
   referência das próximas liberações.
2. **Libera** as ações do nível mais simples.

### Mapa de complexidade

| Nível | Critério | Ações |
|---|---|---|
| **1. Link (honra)** | Mesmo mecanismo de Visitar página: o organizador informa um link, o participante abre e ganha os pontos. Muda só o nome, o ícone, o texto do botão e o texto padrão | Seguir no Instagram (2), Facebook (9), YouTube (10), TikTok (11), X (12), Pinterest (13), Threads (17), Twitch (18), LinkedIn (19), Telegram (20), Comentar no blog (21), Discord (23), Baixar o app (24), Deixar avaliação (25), Bluesky (26), Kick (27), Reddit (28), Spotify (29), SoundCloud (30), Tumblr (31), Medium (32), Etsy (33), Eventbrite (34), Feed RSS (35), Patreon (36), Steam (37), Snapchat (38), eBay (39), Podcast (40), Bandcamp (41), Substack (42), Financiamento coletivo (43), Product Hunt (44), Vimeo (45), Goodreads (48) |
| **2. Resposta do participante** | Sem integração externa: o participante digita algo e o sistema confere ou guarda | Código secreto (8: confere com o código do organizador), Pergunta bônus (7: guarda a resposta), Ação personalizada (6: instrução livre, link opcional), Carteira de criptomoedas (22: guarda o endereço), Adicionar à agenda (49: gera o evento para a agenda do participante) |
| **3. Fluxo próprio, ainda sem integração** | Depende de moderação ou de uma regra nova de pontos | Indicar amigos (3: pontos por indicação confirmada), Enviar arquivo (5: envio com moderação), Compra manual (16: comprovante moderado), Assinar a newsletter (4: consentimento e lista para exportar), Pesquisa (46: várias perguntas), Bônus de fidelidade (47: participação em campanhas anteriores) |
| **4. Integração externa** | Exige API de terceiros, OAuth ou webhook | Compra na Shopify (14), Compra no WooCommerce (15) e a verificação real de seguir em redes sociais (versões "verificadas" do nível 1) |

**Escopo desta feature (clarificação):** níveis 1 e 2, ou seja, 40 ações liberadas. Os níveis 3 e
4 ficam mapeados para features futuras.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Organizador usa ações de link em redes e plataformas (Priority: P1)

O organizador escolhe, no modal "Escolher ação", uma ação de rede ou plataforma, por exemplo
"Seguir no Instagram". Ele informa o link do perfil, define os pontos e salva. O participante vê
um cartão com o ícone e o nome da plataforma e um botão próprio ("Seguir no Instagram"). Ao abrir o
link, ganha os pontos.

**Why this priority**: libera 35 das 48 ações reaproveitando o mecanismo que já existe. É o maior
ganho de catálogo com o menor risco.

**Independent Test**: criar uma campanha com "Seguir no Instagram" e "Inscrever-se no YouTube",
publicar e, como participante, clicar em cada cartão: o link abre e os pontos aparecem.

**Acceptance Scenarios**:

1. **Given** o modal "Escolher ação", **When** o organizador procura "Instagram", **Then** a ação
   aparece disponível, sem o selo "Em breve", e ao escolhê-la a tarefa é criada com o texto padrão
   da plataforma e o campo de link.
2. **Given** uma ação de link sem URL ou com URL inválida, **When** o organizador tenta avançar,
   **Then** o erro aparece no campo, como em Visitar página.
3. **Given** uma campanha publicada com "Seguir no Instagram", **When** o participante inscrito
   clica no botão do cartão, **Then** o link abre em nova aba, os pontos são creditados e o cartão
   passa a "Feito" (ou "Volte amanhã", se for diária).
4. **Given** as regras existentes (obrigatória primeiro, liberar após N pontos, diária), **When** o
   participante cumpre uma ação de link, **Then** valem as mesmas regras de Visitar página.
5. **Given** o preview do construtor, **When** a campanha tem ações de link, **Then** cada cartão
   mostra o ícone, o nome e o texto do botão da plataforma.

---

### User Story 2 - Ações com resposta do participante (Priority: P1)

O organizador cria tarefas em que o participante precisa **digitar algo**:

- **Código secreto**: o organizador define o código, por exemplo divulgado numa live ou numa
  embalagem. O participante só ganha os pontos se digitar o código certo.
- **Pergunta bônus**: o organizador escreve a pergunta. O participante responde e ganha os pontos.
  A resposta fica guardada.
- **Ação personalizada**: o organizador descreve o que fazer, com um link opcional. O participante
  confirma que fez e ganha os pontos.
- **Carteira de criptomoedas**: o participante informa o endereço da carteira, que fica guardado.
- **Adicionar à agenda**: o participante adiciona o evento da campanha (ou um evento informado pelo
  organizador) à agenda dele e ganha os pontos.

**Why this priority**: são as mais pedidas depois das redes (código secreto e pergunta) e não
dependem de terceiros.

**Independent Test**: criar uma tarefa "Código secreto" com o código `VIRALT2026`. Como
participante, digitar um código errado (recusado, sem pontos) e depois o certo (pontos
creditados).

**Acceptance Scenarios**:

1. **Given** uma tarefa "Código secreto", **When** o participante digita um código diferente,
   **Then** recebe "Código incorreto", não ganha pontos e pode tentar de novo.
2. **Given** a mesma tarefa, **When** digita o código certo, **Then** ganha os pontos. A comparação
   ignora maiúsculas e minúsculas e espaços nas pontas.
3. **Given** a página pública, **When** o participante inspeciona os dados da campanha, **Then** o
   código secreto não aparece em lugar nenhum (nem na página, nem nas respostas públicas).
4. **Given** uma "Pergunta bônus", **When** o participante envia uma resposta não vazia, **Then**
   ganha os pontos e a resposta fica associada a ele, visível ao organizador.
5. **Given** uma "Ação personalizada" com instrução e link, **When** o participante clica em
   "Feito", **Then** o link, se houver, abre e os pontos são creditados.
6. **Given** uma "Carteira de criptomoedas", **When** o participante informa um endereço válido,
   **Then** ganha os pontos e o endereço fica guardado. Um endereço vazio ou com caracteres
   inválidos é recusado.
7. **Given** "Adicionar à agenda", **When** o participante clica no botão, **Then** recebe as opções
   de agenda (arquivo de calendário e Google Agenda) com o evento preenchido e ganha os pontos.
8. **Given** qualquer ação deste grupo, **When** o participante já cumpriu uma tarefa não diária,
   **Then** não consegue enviar de novo.

---

### User Story 3 - Organizador vê as respostas dos participantes (Priority: P2)

O organizador abre a lista de participantes da campanha e vê, para cada um, as respostas das
tarefas com resposta: pergunta bônus, carteira e o código enviado.

**Why this priority**: sem isso, as respostas guardadas não têm uso para o organizador.

**Independent Test**: com dois participantes que responderam a pergunta bônus, o organizador vê as
duas respostas, cada uma com o nome do participante.

**Acceptance Scenarios**:

1. **Given** participantes que responderam a uma pergunta bônus, **When** o organizador abre os
   participantes da campanha, **Then** vê a resposta de cada um, identificada pela tarefa.
2. **Given** a tela de participantes, **When** um participante não respondeu a uma tarefa de
   resposta, **Then** a tarefa aparece como "Sem resposta" ou não aparece, sem erro.
3. **Given** a resposta de um participante com HTML ou script, **When** ela é exibida, **Then**
   aparece como texto puro.
4. **Given** o código secreto, **When** o organizador vê as respostas, **Then** vê apenas o código
   que acertou (as tentativas erradas não são guardadas como resposta).

---

### Edge Cases

- **Tarefa antiga de tipo recém-liberado**: o seed antigo criou tarefas de Instagram (2) e
  indicação (3). Com o tipo 2 liberado, uma tarefa antiga sem link fica inválida. O construtor
  mostra o erro e pede o link antes de publicar. A página pública não oferece o cartão enquanto
  não houver link.
- **Alteração depois de publicada**: valem as regras existentes de alteração. Mudar o código
  secreto depois de publicado vale só para tentativas futuras.
- **Força bruta no código secreto**: muitas tentativas erradas seguidas do mesmo participante (ou
  IP) são limitadas por um tempo, com mensagem clara.
- **Resposta longa demais**: respostas acima do limite são recusadas com o limite informado.
- **Conteúdo malicioso na resposta**: a resposta é sempre exibida como texto e nunca interpretada
  como HTML.
- **Agenda sem data**: se a campanha não tem data de término e o organizador não informou um evento,
  "Adicionar à agenda" usa a data de término da campanha. Se nenhuma existir, a ação não pode ser
  publicada.
- **Ações de nível 3 e 4**: continuam com "Em breve" e não podem ser criadas nem cumpridas.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: O sistema MUST documentar o mapa de complexidade das 49 ações (níveis 1 a 4) como
  referência das liberações futuras.
- **FR-002**: As 35 ações do nível 1 MUST ficar disponíveis no construtor. Cada uma tem:
  - campo de link obrigatório e válido;
  - texto padrão próprio;
  - ícone e cor da plataforma;
  - texto do botão próprio, nos três idiomas.

  O cumprimento é por sistema de honra, como em Visitar página.
- **FR-003**: As ações do nível 2 liberadas por esta feature MUST ter campos próprios no construtor:
  - **Código secreto**: o código (obrigatório).
  - **Pergunta bônus**: o texto da pergunta (obrigatório).
  - **Ação personalizada**: a instrução (obrigatória) e um link (opcional).
  - **Carteira de criptomoedas**: a rede, por exemplo Ethereum ou Bitcoin (opcional, só como rótulo).
  - **Adicionar à agenda**: título, início e fim do evento (opcionais; o padrão é a campanha).
- **FR-004**: O código secreto MUST ser conferido no servidor e nunca enviado à página pública. A
  comparação ignora maiúsculas e minúsculas e espaços nas pontas.
- **FR-005**: Tentativas erradas de código secreto MUST ser limitadas: depois de 5 erros seguidos,
  o participante espera 10 minutos.
- **FR-006**: As respostas do participante (pergunta, carteira, código enviado) MUST ser guardadas
  junto do cumprimento, com até 300 caracteres. A pergunta bônus exige resposta não vazia.
- **FR-007**: Todas as regras de cumprimento existentes MUST valer para as ações novas:
  - campanha aberta;
  - obrigatória primeiro;
  - liberar após N pontos;
  - única ou diária no fuso da campanha;
  - tipo habilitado.
- **FR-008**: A página pública e o preview MUST mostrar para cada ação o ícone, o nome e o botão
  próprios. Para as ações de resposta, mostram um campo de digitação com rótulo, o envio e o
  retorno de sucesso ou erro, acessíveis por teclado e leitor de tela.
- **FR-009**: As ações dos níveis 3 e 4 MUST continuar indisponíveis ("Em breve") no construtor e
  recusadas pelo servidor.
- **FR-010**: O organizador MUST ver as respostas guardadas de cada participante na tela de
  participantes da campanha (US3). Exportação em planilha está fora do escopo.
- **FR-011**: Os textos novos MUST existir em pt, en e es.

### Key Entities

- **Ação do catálogo**: tipo fixo (1–49), com nível de complexidade, categoria, ícone, texto padrão,
  texto do botão e campos próprios. Fica disponível ou não.
- **Método de pontuar (tarefa)**: ganha os campos próprios das ações novas (código secreto,
  pergunta, instrução, rede da carteira, dados do evento). O código secreto é privado.
- **Cumprimento**: guarda a resposta enviada pelo participante, quando houver.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: O catálogo passa de 1 para 40 ações disponíveis (35 de link + 5 de resposta), conforme
  o escopo confirmado.
- **SC-002**: O organizador cria uma tarefa de qualquer ação liberada em menos de 1 minuto.
- **SC-003**: 100% das tentativas com código errado são recusadas sem creditar pontos, e o código
  nunca aparece na página pública.
- **SC-004**: 0 violações de acessibilidade A/AA na página pública com ações de link e de resposta e
  no modal "Escolher ação", a 375 e a 1280 px.
- **SC-005**: As tarefas e campanhas existentes, com Visitar página, continuam funcionando sem
  mudança (0 regressões).

## Assumptions

- Ações de rede são de honra: abrir o link conta como cumprido, sem verificar se o participante
  realmente seguiu. A verificação real fica para o nível 4.
- Os valores do catálogo são fixos e não mudam. Cada ação liberada segue o roteiro de "Como habilitar
  uma ação nova" de `docs/METODOS_DE_PONTUAR.pt-BR.md`.
- A carteira de criptomoedas não é validada contra a blockchain. Só se confere o formato básico
  (caracteres alfanuméricos, entre 26 e 128 caracteres).
- "Adicionar à agenda" credita os pontos ao abrir as opções de agenda, sem confirmar que o evento foi
  salvo (honra).
- As cores e os ícones das plataformas seguem o redesenho do seletor colorido
  (`docs/design/entry-picker-redesign.md`).
