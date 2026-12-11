# Feature Specification: Marcas (brands)

**Feature Branch**: `014-brands`
**Created**: 2026-12-10
**Status**: Draft
**Input**: User description: "Implementar marcas: o usuário pode cadastrar mais de uma marca; dados como redes sociais, websites, e-mails que são usados na campanha ficam na marca; as campanhas ficam relacionadas às marcas, os dados são retirados dessas marcas; o cadastro de marcas deve ter um item no menu do dashboard; o objetivo é limitar os usuários às marcas: eles vão poder criar quantas campanhas quiserem, mas serão limitados pela quantidade de marcas. Ele não poderá criar campanhas para empresas diferentes na mesma marca porque os dados como links de páginas ou redes sociais serão retirados das marcas e não mais da campanha."

## Clarifications

### Session 2026-12-10

- Q: Como o limite de marcas é definido? → A: valor fixo igual para todas as contas, na configuração do servidor, padrão 10.
- Q: Depois que a marca tem campanha publicada, o que pode ser editado? → A: tudo livremente.
- Q: Tarefas que apontam para conteúdo específico (post, vídeo, avaliação, app)? → A: endereço livre na tarefa, mas precisa ser do domínio do website ou do perfil/rede social da marca.

## Contexto

Hoje cada campanha guarda seus próprios dados de identidade (logo, links, redes sociais usadas nas
tarefas, e-mail de contato). Com isso, uma conta pode promover qualquer número de empresas
diferentes. A marca passa a ser a unidade de identidade **e** a unidade de limite: a conta tem um
número máximo de marcas, cada marca representa uma única empresa/produto, e toda campanha pertence a
uma marca e usa os dados dela. Campanhas continuam ilimitadas.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Cadastrar e gerenciar marcas (Priority: P1)

O organizador abre "Marcas" no menu lateral do painel, vê suas marcas e cadastra uma nova
informando nome, logo, website, e-mail de contato e os perfis da marca nas redes sociais. Pode
editar e excluir marcas dentro das regras de proteção.

**Why this priority**: sem marcas nenhuma outra parte da feature existe; é a base do limite.

**Independent Test**: com uma conta confirmada, criar, listar, editar e excluir uma marca pelo
painel; conferir que outra conta não vê nem altera essa marca.

**Acceptance Scenarios**:

1. **Given** um organizador logado, **When** abre o item "Marcas" do menu lateral, **Then** vê a
   lista das suas marcas com quantas campanhas cada uma tem e quantas marcas ainda pode criar.
2. **Given** um organizador abaixo do limite, **When** salva uma marca com nome válido, **Then** a
   marca aparece na lista.
3. **Given** um organizador que atingiu o limite, **When** tenta criar outra marca, **Then** a
   criação é recusada com uma mensagem clara dizendo o limite, e as marcas existentes continuam
   utilizáveis.
4. **Given** uma marca de outro organizador, **When** alguém tenta ler, editar ou excluir essa
   marca, **Then** o sistema responde como se ela não existisse.
5. **Given** uma marca com campanhas, **When** o organizador tenta excluí-la, **Then** a exclusão
   é recusada informando que existem campanhas vinculadas.

---

### User Story 2 - Campanha vinculada a uma marca (Priority: P1)

Ao criar uma campanha o organizador escolhe uma das suas marcas (obrigatório). A página pública da
campanha passa a mostrar o nome, o logo, o website e as redes sociais da marca. Os campos que
antes eram preenchidos na campanha e agora pertencem à marca deixam de existir no construtor da
campanha.

**Why this priority**: é o que efetivamente impede usar uma marca para várias empresas e o que dá
sentido ao limite.

**Independent Test**: criar uma campanha escolhendo a marca A; abrir a página pública e ver os
dados da marca A; alterar o website da marca A e ver a mudança refletida na campanha.

**Acceptance Scenarios**:

1. **Given** um organizador com ao menos uma marca, **When** cria uma campanha, **Then** precisa
   escolher a marca, e a campanha é salva vinculada a ela.
2. **Given** um organizador sem nenhuma marca, **When** tenta criar uma campanha, **Then** é
   orientado a cadastrar uma marca primeiro (com atalho para o cadastro).
3. **Given** uma campanha da marca A, **When** o organizador muda o logo ou um perfil social da
   marca A, **Then** a página pública da campanha passa a mostrar o dado novo sem editar a campanha.
4. **Given** uma campanha, **When** se tenta vinculá-la a uma marca de outro organizador, **Then**
   a operação é recusada.
5. **Given** uma campanha que já foi publicada ou já tem participantes, **When** o organizador
   tenta trocar a marca dela, **Then** a troca é recusada; enquanto a campanha é rascunho sem
   participantes, a troca é permitida.

---

### User Story 3 - Tarefas de redes sociais usam os perfis da marca (Priority: P2)

Ao adicionar uma tarefa que aponta para um perfil ou página da empresa (seguir no Instagram,
visitar o perfil, curtir a página no Facebook, inscrever-se no YouTube, visitar o site etc.), o
organizador não digita mais o endereço: a tarefa usa o perfil correspondente cadastrado na marca.
Se a marca não tiver aquele perfil, o organizador é avisado e pode completá-lo na marca.

**Why this priority**: fecha a brecha de usar a mesma marca para promover perfis de outras
empresas; depende das histórias 1 e 2.

**Independent Test**: cadastrar o Instagram na marca, criar uma tarefa "Seguir no Instagram" sem
informar endereço, ver na página pública o perfil da marca; trocar o perfil na marca e ver a tarefa
apontar para o novo.

**Acceptance Scenarios**:

1. **Given** uma marca com perfil de Instagram, **When** o organizador adiciona "Seguir no
   Instagram", **Then** a tarefa usa o perfil da marca e não pede endereço.
2. **Given** uma marca sem perfil de TikTok, **When** o organizador tenta adicionar uma tarefa de
   TikTok, **Then** é avisado de que a marca não tem esse perfil e não consegue salvar a tarefa
   até cadastrá-lo na marca.
3. **Given** uma tarefa de perfil existente, **When** o perfil da marca muda, **Then** a tarefa
   passa a apontar para o perfil novo.
4. **Given** uma tarefa que aponta para uma publicação específica (curtir/comentar um post),
   **When** o organizador informa o endereço, **Then** ele é aceito se for do perfil/domínio da marca e recusado caso contrário (FR-014).

---

### User Story 4 - Marcas pelo MCP (Priority: P3)

Quem usa o servidor MCP consegue listar, criar, editar e excluir marcas e informar a marca ao criar
campanhas, com as mesmas regras e limites do painel.

**Why this priority**: regra do projeto (todo endpoint do organizador tem ferramenta MCP), mas o
uso principal é o painel.

**Independent Test**: com um token de acesso, listar marcas, criar uma marca, criar uma campanha
nela e receber a recusa ao ultrapassar o limite.

**Acceptance Scenarios**:

1. **Given** um token válido, **When** o cliente MCP cria uma campanha sem marca, **Then** recebe
   um erro explicando que a marca é obrigatória.
2. **Given** a conta no limite de marcas, **When** o cliente MCP cria uma marca, **Then** recebe o
   mesmo erro de limite do painel.

---

### Edge Cases

- Contas e campanhas que já existem antes da feature: cada conta recebe automaticamente uma marca
  criada a partir dos dados das suas campanhas, e todas as campanhas existentes são vinculadas a
  ela; contas que já têm campanhas de empresas diferentes não perdem nada (ver Assumptions).
- Conta que, após a migração, tem mais marcas do que o limite (caso só possível se o limite for
  reduzido): as marcas existentes continuam funcionando; apenas a criação de novas fica bloqueada.
- Organizador renomeia uma marca para outra empresa: permitido (FR-009); a troca vale para todas
  as campanhas da marca ao mesmo tempo, então campanhas de duas empresas diferentes não convivem na
  mesma marca.
- Exclusão de marca com campanhas: recusada (inclusive campanhas encerradas ou não publicadas).
- Marca sem logo ou sem website: a campanha é exibida sem esses elementos, sem erro.
- Tarefa de perfil cujo perfil é removido da marca depois: a remoção é recusada enquanto houver
  tarefa ativa usando aquele perfil, informando quais campanhas o usam.
- Duplicar campanha: a cópia fica na mesma marca da original.
- E-mails enviados aos participantes (boas-vindas, vencedor) passam a usar o nome e o e-mail de
  contato da marca onde hoje usam dados da campanha/organizador.

## Requirements *(mandatory)*

### Functional Requirements

**Cadastro de marcas**

- **FR-001**: O organizador MUST poder criar, listar, ver, editar e excluir as próprias marcas; marcas
  de outros organizadores são invisíveis (respondidas como inexistentes).
- **FR-002**: A marca MUST conter: nome (obrigatório), logo (upload, como as imagens de campanha),
  website, e-mail de contato e um perfil por rede social suportada (Instagram, Facebook, X, TikTok,
  YouTube, LinkedIn, Threads, Pinterest, Twitch, Telegram, Discord, Spotify e as demais redes que
  hoje têm tarefa), todos opcionais exceto o nome. Endereços MUST ser validados (formato de
  endereço web; perfis de Instagram normalizados como hoje).
- **FR-003**: O painel MUST ter o item "Marcas" no menu lateral do dashboard, levando à lista e ao
  cadastro de marcas.
- **FR-004**: A lista MUST mostrar, por marca, o número de campanhas, e o uso do limite ("2 de 3
  marcas").

**Limite**

- **FR-005**: Cada conta MUST ter um número máximo de marcas igual para todas as contas, definido
  na configuração do servidor, com valor padrão **10**. Não há limite por conta nem tela de
  administração.
- **FR-006**: Ao atingir o limite, a criação de nova marca MUST ser recusada com mensagem e código de
  erro próprios; criar campanhas nas marcas existentes continua ilimitado.
- **FR-007**: Excluir uma marca (sem campanhas) MUST liberar a vaga no limite.

**Campanhas e marca**

- **FR-008**: Toda campanha MUST pertencer a exatamente uma marca do mesmo organizador; criar
  campanha sem marca MUST ser recusado (painel, API e MCP).
- **FR-009**: Todos os dados da marca MUST poder ser editados a qualquer momento, inclusive com
  campanhas publicadas; a alteração vale para todas as campanhas da marca (FR-011). Não há trava
  contra renomear a marca.
- **FR-010**: A marca de uma campanha MUST poder ser trocada apenas enquanto a campanha não está
  publicada e não tem participantes (uma campanha despublicada e sem participantes pode trocar).
- **FR-011**: A página pública, a pré-visualização do construtor e o widget MUST exibir o nome, o
  logo, o website e os perfis sociais da marca da campanha, sempre com os dados atuais da marca.
- **FR-012**: O construtor de campanha MUST deixar de pedir os dados que passaram para a marca (logo,
  website/links da empresa, e-mail de contato, perfis sociais) e mostrar de qual marca eles vêm, com
  atalho para editar a marca.
- **FR-013**: Os e-mails aos participantes que hoje usam nome/e-mail da campanha ou do organizador
  como remetente/assinatura MUST usar o nome e o e-mail de contato da marca.

**Tarefas**

- **FR-014**: As tarefas que apontam para um perfil ou página da empresa MUST usar o endereço
  cadastrado na marca para aquela rede, sem endereço livre na tarefa. Para tarefas que apontam para
  conteúdo específico (uma publicação para curtir/comentar, um vídeo, uma página de avaliação, um
  app), o endereço continua informado na tarefa, mas MUST pertencer à marca: ao domínio do website
  da marca ou ao domínio/perfil da rede social correspondente cadastrada na marca (quando o
  endereço da rede identifica o perfil, MUST ser desse perfil; quando não identifica, como posts do
  Instagram, basta ser do domínio da rede e a marca ter aquele perfil cadastrado). Endereços fora
  disso MUST ser recusados com mensagem indicando o motivo.
- **FR-015**: Uma tarefa de perfil MUST NOT poder ser salva se a marca não tiver o perfil
  correspondente; a mensagem MUST indicar qual perfil falta.
- **FR-016**: Remover um perfil da marca MUST ser recusado enquanto houver tarefa usando-o, listando
  as campanhas afetadas.

**Migração e integrações**

- **FR-017**: Na implantação, cada conta com campanhas MUST receber uma marca criada a partir dos
  dados existentes (nome da conta ou da campanha mais recente, logo e links), com todas as suas
  campanhas vinculadas e as tarefas convertidas para usar os perfis da marca, sem mudar o que os
  participantes veem; contas sem campanhas começam sem marca.
- **FR-018**: Todas as operações de marca e a escolha de marca na campanha MUST estar disponíveis no
  servidor MCP com as mesmas regras, limites e códigos de erro.
- **FR-019**: A leitura pública da campanha MUST expor apenas os dados públicos da marca (nome,
  logo, website, perfis sociais); o e-mail de contato só é exibido se a marca optar por mostrá-lo.

### Key Entities

- **Marca**: identidade de uma empresa/produto de um organizador. Nome, logo, website, e-mail de
  contato (com opção de exibir publicamente), perfis por rede social, data de criação. Pertence a um
  organizador; tem muitas campanhas.
- **Organizador (conta)**: passa a ter um limite de marcas e a contagem das marcas em uso.
- **Campanha**: passa a referenciar obrigatoriamente uma marca; perde os campos de identidade que
  migraram para a marca; mantém aparência própria (imagens de topo/fundo, cores, textos).
- **Tarefa (método de pontuar)**: tarefas de perfil referenciam a rede social da marca em vez de um
  endereço próprio.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Um organizador cadastra uma marca completa (nome, logo, site e 3 redes) em menos de
  3 minutos.
- **SC-002**: 100% das campanhas (novas e existentes após a migração) pertencem a uma marca.
- **SC-007**: 100% dos endereços de tarefas de conteúdo fora do domínio/perfil da marca são recusados.
- **SC-003**: 0 tentativas de criar marca acima do limite são aceitas, por qualquer canal (painel,
  API, MCP).
- **SC-004**: Após a migração, 100% das páginas públicas existentes mostram os mesmos links e perfis
  que mostravam antes.
- **SC-005**: Alterar um perfil na marca reflete em todas as campanhas da marca na próxima abertura
  da página, sem editar campanha nenhuma.
- **SC-006**: Nenhum organizador consegue ver ou alterar marca de outro (verificado por teste em
  todos os canais).

## Assumptions

- A tabela de marcas que já existe no banco (sem uso pela interface hoje) é a base da entidade e
  pode ser ampliada; o campo "domínio próprio" dela fica fora do escopo.
- Aparência continua na campanha: imagens de topo e fundo, cores e textos são por campanha; o logo
  passa para a marca.
- Pixels de rastreamento (Google Analytics, Meta, TikTok, GTM) continuam por campanha.
- Contas existentes com campanhas de empresas diferentes não são forçadas a se dividir: todas as
  campanhas ficam na marca migrada; a regra vale para o que for criado a partir daí.
- O limite conta marcas existentes, não campanhas; campanhas encerradas continuam contando para a
  marca (a marca não pode ser excluída com campanhas).
- Não há planos pagos nem cobrança nesta feature.
- Exigência de e-mail confirmado para criar campanhas (já em produção) também vale para criar marcas.
