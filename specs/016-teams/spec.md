# Feature Specification: Times, acesso compartilhado às marcas e e-mail confirmado obrigatório

**Feature Branch**: `016-teams`
**Created**: 2026-12-11
**Status**: Draft
**Input**: User description: "Melhoria com usuários: - Um usuário pode ter um time, dentro desse todos tem acesso de leitura a todas as marcas - Uma marca pode tem N usuários, mas apenas um é o dono - O dono sempre tem acesso total e pode liberar acesso para gravação para os membros do seu time por marca - O usuário pode convidar pessoas para fazer perte de seu time, por email ou gerando um link de convite - O usuário só consegue usar o sistema depois de ter validado seu email"

## Contexto

Hoje cada conta é isolada: o organizador vê e altera só as próprias marcas e campanhas (feature
014: até 10 marcas por conta; toda campanha pertence a uma marca). Agências e empresas precisam que
várias pessoas trabalhem nas mesmas marcas sem compartilhar senha. Além disso, hoje uma conta com
e-mail não confirmado ainda usa quase todo o sistema (só criar/duplicar campanha é bloqueado).

## Clarifications

### Session 2026-12-11

- Q: Membros só com leitura veem dados pessoais dos participantes? → A: não; veem números, desempenho e a lista sem e-mail/telefone/respostas/arquivos; dados completos e exportações exigem gravação na marca.
- Q: O que a gravação libera numa marca? → A: campanhas da marca e também os dados da marca (nome, logo, site, perfis); excluir a marca continua só com o dono.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Convidar pessoas para o time (Priority: P1)

O organizador (dono do time) convida pessoas para o seu time informando o e-mail delas ou gerando um
link de convite. Quem aceita passa a ser membro do time.

**Why this priority**: sem membros não existe compartilhamento; é a base de todo o resto.

**Independent Test**: o dono convida um e-mail; a pessoa recebe o e-mail, cria a conta (ou entra com
a existente), aceita e aparece na lista de membros do time.

**Acceptance Scenarios**:

1. **Given** um organizador com e-mail confirmado, **When** convida `ana@exemplo.com`, **Then** Ana
   recebe um e-mail com o link do convite e o convite aparece como pendente na tela do time.
2. **Given** um convite pendente por e-mail, **When** Ana abre o link e entra (ou cria a conta) com
   esse mesmo e-mail, **Then** ela passa a ser membro do time.
3. **Given** um convite por e-mail, **When** outra pessoa (com e-mail diferente) tenta usá-lo,
   **Then** o convite é recusado com uma mensagem clara.
4. **Given** o dono gera um link de convite, **When** qualquer pessoa com conta confirmada abre o
   link e aceita, **Then** ela entra no time; o link vale até expirar, ser revogado ou atingir o
   limite de usos.
5. **Given** um convite expirado ou revogado, **When** alguém tenta aceitar, **Then** recebe "Convite
   inválido ou expirado".
6. **Given** um membro, **When** o dono o remove do time (ou o membro sai), **Then** ele perde
   imediatamente todo acesso às marcas e campanhas do time.

---

### User Story 2 - Membros veem todas as marcas do time (Priority: P1)

Todo membro do time tem acesso de **leitura** a todas as marcas do dono do time e às campanhas
dessas marcas, sem poder alterar nada que não tenha recebido permissão.

**Why this priority**: é o benefício principal do time (visibilidade compartilhada).

**Independent Test**: um membro sem permissões de gravação entra no painel, vê as marcas e campanhas
do time, abre o desempenho de uma campanha e não consegue editar nem criar nada nelas.

**Acceptance Scenarios**:

1. **Given** um membro do time, **When** abre a lista de marcas, **Then** vê as marcas do dono do
   time (identificadas como do time) além das suas próprias, se tiver.
2. **Given** um membro sem permissão de gravação na marca A, **When** abre uma campanha da marca A,
   **Then** vê os dados, a prévia e o desempenho, mas os botões de editar, publicar, excluir, sortear
   e moderar não aparecem, e qualquer tentativa direta é recusada.
3. **Given** um membro sem gravação na marca A, **When** abre os participantes de uma campanha da
   marca A, **Then** vê a lista com nome, pontos e situação, mas sem e-mail, telefone, respostas e
   arquivos enviados, e não consegue exportar; com gravação na marca A, vê e exporta tudo.

---

### User Story 3 - Dono libera gravação por marca (Priority: P1)

O dono do time escolhe, para cada membro e para cada marca, se o membro tem permissão de gravação.
O dono sempre tem acesso total a tudo.

**Why this priority**: sem gravação o time só observa; a permissão por marca é o controle pedido.

**Independent Test**: o dono dá gravação na marca A para Ana; Ana consegue criar e editar campanhas
da marca A e continua só lendo a marca B.

**Acceptance Scenarios**:

1. **Given** Ana é membro, **When** o dono marca "gravação" para Ana na marca A, **Then** Ana passa a
   poder, só na marca A: criar, editar, duplicar, publicar e despublicar campanhas; gerenciar tarefas,
   prêmios, campos, participantes, moderação e sorteio; e editar os dados da marca (nome, logo, site,
   e-mail de contato e perfis). Excluir a marca continua exclusivo do dono.
2. **Given** Ana tem gravação na marca A, **When** o dono retira a permissão, **Then** Ana volta a
   só ler a marca A imediatamente.
3. **Given** qualquer membro, **When** tenta excluir uma marca, gerenciar membros, convites ou
   permissões, **Then** é recusado: essas ações são exclusivas do dono.
4. **Given** uma marca com N membros com gravação, **When** se consulta a marca, **Then** ela tem um
   único dono (o dono do time) e a lista de quem pode gravar.

---

### User Story 4 - Uso do sistema só com e-mail confirmado (Priority: P1)

Qualquer usuário só consegue usar o painel (e o acesso por token/MCP) depois de confirmar o e-mail.
Até lá, vê apenas a tela de confirmação, com reenvio do e-mail, edição do e-mail e sair.

**Why this priority**: convites e permissões dependem de identidade por e-mail confiável.

**Independent Test**: criar conta nova, entrar sem confirmar: todo o painel leva à tela "Confirme seu
e-mail"; após confirmar, o painel abre normalmente.

**Acceptance Scenarios**:

1. **Given** um usuário com e-mail não confirmado, **When** entra ou abre qualquer página do painel,
   **Then** vê só a tela de confirmação (reenviar, corrigir o e-mail, sair).
2. **Given** um usuário não confirmado, **When** chama qualquer operação do painel pela API ou pelo
   MCP, **Then** recebe a recusa `EMAIL_NOT_CONFIRMED`, exceto login, dados do próprio perfil,
   reenvio/confirmação e sair.
3. **Given** um usuário que já existe e ainda não confirmou, **When** a mudança entra no ar, **Then**
   ele passa pela mesma regra (as campanhas publicadas dele continuam no ar para os participantes).
4. **Given** um convite por link, **When** uma pessoa sem conta o abre, **Then** cria a conta,
   confirma o e-mail e só então entra no time.

### Edge Cases

- Convidar alguém que já é membro: informa "já faz parte do time", sem duplicar.
- Convidar o próprio e-mail: recusado.
- O mesmo e-mail com convite pendente: reenviar substitui o anterior (um pendente por e-mail).
- Pessoa sem conta recebe convite por e-mail: o link leva ao cadastro com o e-mail preenchido; ao
  confirmar o e-mail, o convite é aceito.
- Membro removido com campanhas que criou nas marcas do time: as campanhas continuam do time (a
  marca e as campanhas são do dono); o histórico de quem criou não muda a propriedade.
- Dono exclui a conta: fora do escopo (não há exclusão de conta hoje).
- Limite de marcas (10) continua por dono: membros não consomem nem ampliam o limite do dono.
- Membro que também é dono de outro time: cada usuário tem o próprio time e pode ser membro de
  outros; as marcas e campanhas de cada time aparecem identificadas pelo dono.
- Token de acesso pessoal (MCP) de um membro: tem exatamente as mesmas permissões do membro.
- Permissão retirada enquanto o membro edita: a próxima gravação é recusada.
- Convites por e-mail têm limite de envio (anti-abuso) e expiram em 7 dias; links de convite expiram
  no prazo escolhido (padrão 7 dias) e podem ser revogados.

## Requirements *(mandatory)*

### Functional Requirements

**Time e membros**

- **FR-001**: Cada usuário MUST ter o próprio time, do qual é o dono; o time contém as marcas do dono.
- **FR-002**: Um usuário MUST poder ser membro de times de outros usuários (além de dono do próprio)
  e o painel MUST deixar claro a qual time (dono) pertence cada marca e campanha.
- **FR-003**: O dono MUST poder listar membros, ver convites pendentes, remover membros e revogar
  convites; o membro MUST poder sair de um time.
- **FR-004**: Um time MUST ter no máximo 20 membros (configurável no servidor).

**Convites**

- **FR-005**: O dono MUST poder convidar por e-mail; o convite vale só para aquele e-mail, expira em
  7 dias e é de uso único.
- **FR-006**: O dono MUST poder gerar link de convite com validade (1–30 dias, padrão 7) e limite
  opcional de usos; o link pode ser revogado a qualquer momento.
- **FR-007**: Aceitar convite MUST exigir conta com e-mail confirmado; pessoa sem conta é levada ao
  cadastro e entra no time após confirmar o e-mail.
- **FR-008**: O envio de convites por e-mail MUST ter limite anti-abuso e o e-mail MUST sair pelos
  modelos de e-mail do sistema (em português, como os demais e-mails ao organizador).

**Permissões**

- **FR-009**: Todo membro MUST ter leitura em todas as marcas do time e nas campanhas dessas marcas
  (dados da campanha, prévia, tarefas, prêmios, desempenho e lista de participantes **sem** dados
  pessoais: sem e-mail, telefone, respostas, arquivos e exportações).
- **FR-009a**: Dados pessoais dos participantes (e-mail, telefone, respostas, arquivos enviados,
  exportações de participantes e da newsletter) MUST exigir gravação na marca (ou ser o dono).
- **FR-010**: O dono MUST poder conceder ou retirar **gravação** por membro e por marca; o efeito é
  imediato. Gravação numa marca libera: campanhas da marca (criar, editar, duplicar, publicar,
  tarefas, prêmios, campos, participantes, moderação, sorteio e avisos aos ganhadores) e os dados da
  marca (nome, logo, site, e-mail de contato, perfis).
- **FR-011**: Ações exclusivas do dono: criar e excluir marca, gerenciar membros, convites e permissões,
  tokens de acesso próprios e dados da própria conta.
- **FR-012**: Toda marca MUST ter exatamente um dono; membros com gravação não se tornam donos.
- **FR-013**: Todas as verificações de acesso MUST valer igualmente no painel, na API e no MCP
  (tokens de acesso pessoal), e acessos negados a recursos fora do time continuam respondendo "não
  encontrado".
- **FR-014**: O limite de marcas continua por dono; campanhas criadas por membros pertencem à marca
  (e ao dono) e contam para o dono.

**E-mail confirmado**

- **FR-015**: Usuário com e-mail não confirmado MUST ser bloqueado em todo o painel, API do painel e
  MCP, exceto: login, ler/editar o próprio perfil e e-mail, reenviar e confirmar e-mail, sair.
- **FR-016**: A regra MUST valer para contas novas e existentes; campanhas já publicadas por contas
  não confirmadas continuam funcionando para os participantes.

### Key Entities *(include if feature involves data)*

- **Time**: pertence a um usuário (dono); reúne as marcas do dono e os membros.
- **Membro do time**: vínculo usuário ↔ time, com data de entrada.
- **Permissão de marca**: vínculo membro ↔ marca com o nível "gravação" (leitura é implícita para
  todo membro).
- **Convite**: por e-mail (destinatário fixo, uso único) ou por link (validade, limite de usos,
  revogável); estado pendente/aceito/expirado/revogado; quem convidou.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Um dono convida e um convidado entra no time em menos de 3 minutos (incluindo cadastro
  e confirmação de e-mail).
- **SC-002**: 100% das tentativas de alteração sem permissão são recusadas, no painel, na API e no
  MCP (verificado por testes de cada ação de escrita com membro sem gravação).
- **SC-003**: Retirar uma permissão ou remover um membro tem efeito na próxima ação do membro (sem
  esperar novo login).
- **SC-004**: 0 ações do painel disponíveis para contas com e-mail não confirmado, além das exceções
  listadas.
- **SC-005**: Um membro identifica a qual time cada marca pertence em um único olhar na lista de
  marcas e na lista de campanhas.

## Assumptions

- "Time" é o time do próprio usuário; cada usuário tem exatamente um time (o seu) e pode ser membro
  de outros.
- Leitura é implícita para todo membro em todas as marcas do time; não existe permissão "sem acesso"
  por marca.
- Só o dono convida, remove e dá permissões (não há papel de administrador intermediário).
- O dono do time é o dono de todas as marcas do time; transferência de propriedade de marca fica
  fora do escopo.
- Membros com gravação não podem excluir a marca.
- Limites padrão: 20 membros por time, convite por e-mail expira em 7 dias, link de convite 1–30
  dias.
- Notificações a membros (ex.: "você recebeu permissão") ficam fora do escopo, exceto o e-mail de
  convite.
