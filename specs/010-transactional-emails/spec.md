# Feature Specification: E-mails transacionais e métodos de pontuar por e-mail

**Feature Branch**: `010-transactional-emails`
**Created**: 2026-12-07
**Status**: Draft
**Input**: User description: "implemente o envio de e-mail usando a skill dotnet-mailersend para: confirmar a criação de conta; recuperação de senha; validação de e-mail do usuário que criou a conta; criar um novo entry para confirmar email; criar um novo entry para indicar um amigo; etc. Crie uma pasta com os templates dos emails"

## Clarifications

### Session 2026-12-07

- Q: Quando entram os pontos do convite por e-mail? → A: **No envio do convite** (opção B): cada
  convite enviado com sucesso credita os pontos da tarefa, dentro dos limites de convites.
- Q: O que o organizador sem e-mail confirmado fica impedido de fazer? → A: **Nada** (opção B): ele
  usa o painel normalmente e vê apenas o aviso com o botão de reenvio.

## Contexto

Hoje o Viralt envia só dois e-mails, com o texto escrito direto no código:

- **Redefinição de senha** do organizador (já funciona);
- **Aviso ao ganhador** do sorteio.

Faltam e-mails importantes e não existe confirmação de e-mail em lugar nenhum:

- a conta do organizador é criada sem confirmação e sem e-mail de boas-vindas;
- a campanha tem a opção "Exigir verificação de e-mail" e a configuração "E-mail de boas-vindas"
  (assunto e texto), mas nada é enviado: as duas opções não fazem nada hoje;
- não há como o participante provar que o e-mail é dele.

Esta feature:

1. Cria uma **pasta de modelos de e-mail** versionada no projeto, com um modelo por mensagem, e
   faz todos os e-mails (novos e existentes) usarem esses modelos.
2. Envia os e-mails do **organizador**: boas-vindas e confirmação de e-mail na criação da conta,
   reenvio da confirmação, redefinição de senha (já existente, migrada para modelo) e aviso de senha
   alterada.
3. Envia os e-mails do **participante**: confirmação de e-mail, boas-vindas da campanha (a
   configuração que já existe) e aviso ao ganhador (já existente, migrado para modelo).
4. Cria **dois métodos de pontuar novos**:
   - **Confirmar e-mail**: o participante recebe um link e ganha os pontos ao confirmar;
   - **Convidar amigos por e-mail**: o participante informa e-mails de amigos e o Viralt envia o
     convite com o link de indicação dele.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Participante confirma o e-mail e ganha pontos (Priority: P1)

O organizador adiciona a tarefa "Confirmar e-mail". O participante inscrito toca em "Enviar link de
confirmação", recebe um e-mail com um link e, ao abrir o link, o e-mail fica confirmado e os pontos
são creditados. A página da campanha passa a mostrar a tarefa como concluída.

**Why this priority**: é o primeiro método de pontuar que prova a posse do e-mail. Ele reduz
inscrições falsas e destrava a opção "Exigir verificação de e-mail", que hoje não faz nada.

**Independent Test**: criar uma campanha com "Confirmar e-mail" (5 pontos), inscrever-se, pedir o
link, abrir o link recebido e conferir os 5 pontos e o cartão "Concluída".

**Acceptance Scenarios**:

1. **Given** um participante inscrito com e-mail, **When** ele pede o link, **Then** recebe um
   e-mail com o link de confirmação e o cartão mostra "Enviamos um link para seu e-mail".
2. **Given** o link recebido, **When** o participante o abre, **Then** vê uma página de "E-mail
   confirmado", o e-mail fica marcado como confirmado e os pontos da tarefa são creditados.
3. **Given** um link já usado, vencido (mais de 24 horas) ou adulterado, **When** é aberto, **Then**
   a página explica o problema e oferece pedir um novo link; nenhum ponto é creditado.
4. **Given** um participante que já confirmou o e-mail, **When** ele vê a tarefa, **Then** ela já
   aparece concluída e os pontos foram creditados uma vez só.
5. **Given** pedidos seguidos do mesmo participante, **When** ele pede o link mais de uma vez em
   1 minuto, **Then** recebe a mensagem para aguardar antes de pedir de novo.
6. **Given** um participante sem e-mail (campanha que não pede e-mail), **When** vê a tarefa,
   **Then** a tarefa não pode ser cumprida e o cartão explica o motivo.

---

### User Story 2 - Campanha que exige e-mail confirmado (Priority: P1)

O organizador liga a opção "Exigir verificação de e-mail" que já existe na campanha. Ao se
inscrever, o participante recebe o e-mail de confirmação automaticamente. Até confirmar, ele vê o
aviso "Confirme seu e-mail para começar a ganhar pontos" e não consegue cumprir tarefas; depois de
confirmar, tudo fica liberado.

**Why this priority**: a opção existe na tela do organizador e hoje não faz nada; isso engana o
organizador.

**Independent Test**: ligar a opção, inscrever-se, tentar cumprir uma tarefa (recusada com aviso),
confirmar pelo link e cumprir a tarefa.

**Acceptance Scenarios**:

1. **Given** a campanha com a opção ligada, **When** o participante se inscreve, **Then** o e-mail de
   confirmação é enviado sem ele pedir.
2. **Given** um participante ainda não confirmado, **When** tenta cumprir qualquer tarefa, **Then** a
   tarefa é recusada com a mensagem para confirmar o e-mail e um botão para reenviar o link.
3. **Given** o participante confirmado, **When** cumpre tarefas, **Then** tudo funciona normalmente.
4. **Given** a campanha com a opção ligada, **When** um amigo se inscreve pelo link de indicação ou
   pelo convite, **Then** a indicação só pontua para quem indicou depois que o amigo confirma o
   e-mail.

---

### User Story 3 - Participante convida amigos por e-mail (Priority: P1)

O organizador adiciona a tarefa "Convidar amigos por e-mail" e define os pontos por convite
enviado e, se quiser, quantos convites pontuam (até 20). O participante digita até 5 e-mails de
amigos de uma vez. O Viralt envia a cada amigo um convite com o nome do participante, o título da
campanha e o link de indicação dele. Cada convite enviado com sucesso dá os pontos da tarefa na
hora. Se o amigo se inscrever pelo link do convite, vale também a tarefa "Indicar amigos", quando a
campanha tiver essa tarefa.

**Why this priority**: amplia a indicação (feature 009) para quem não quer copiar e colar link;
o envio sai do Viralt, com aparência profissional.

**Independent Test**: criar a tarefa, convidar 2 e-mails, conferir que os 2 convites chegaram com o
link de indicação, que o participante ganhou os pontos dos 2 convites e que a lista "Convites
enviados" mostra os dois.

**Acceptance Scenarios**:

1. **Given** a tarefa, **When** o participante informa 2 e-mails válidos e envia, **Then** cada amigo
   recebe o convite, o participante ganha os pontos de cada convite enviado e o cartão lista os
   e-mails convidados (parcialmente ocultos, por exemplo
   "an***@gmail.com").
2. **Given** um e-mail inválido, repetido, já convidado nesta campanha ou já inscrito, **When** o
   participante envia, **Then** esse e-mail é recusado com o motivo, não dá pontos, e os demais seguem.
3. **Given** o limite de convites atingido (20 por participante por campanha, 5 por envio),
   **When** o participante tenta convidar mais, **Then** recebe a mensagem do limite.
4. **Given** o próprio e-mail do participante, **When** ele tenta se convidar, **Then** é recusado.
5. **Given** um amigo que já recebeu um convite desta campanha de outro participante, **When** é
   convidado de novo, **Then** o segundo convite não é enviado (um convite por e-mail por campanha).
6. **Given** o convite recebido, **When** o amigo abre o link, **Then** cai na página da campanha
   com a indicação do participante aplicada.

---

### User Story 4 - Organizador confirma o e-mail da conta (Priority: P2)

Ao criar a conta, o organizador recebe um e-mail de boas-vindas com o link para confirmar o e-mail.
No painel, enquanto não confirmar, vê um aviso com o botão "Reenviar e-mail de confirmação". Ao
abrir o link, o e-mail da conta fica confirmado e o aviso some. A falta de confirmação não
bloqueia nada no painel: o organizador continua criando e publicando campanhas normalmente.

**Why this priority**: garante que o organizador consegue recuperar a senha e receber avisos, e
reduz contas falsas.

**Independent Test**: criar uma conta, conferir o e-mail de boas-vindas com o link, ver o aviso no
painel, abrir o link e conferir que o aviso sumiu.

**Acceptance Scenarios**:

1. **Given** um cadastro novo, **When** a conta é criada, **Then** o organizador recebe um único
   e-mail de boas-vindas com o link de confirmação.
2. **Given** um organizador não confirmado, **When** entra no painel, **Then** vê o aviso com o botão
   de reenvio; o reenvio respeita o limite de 1 por minuto e 5 por hora.
3. **Given** o link de confirmação, **When** aberto dentro de 24 horas, **Then** a conta fica
   confirmada; vencido ou já usado, a página explica e oferece reenviar.
4. **Given** um organizador que troca o e-mail da conta, **When** salva, **Then** o novo e-mail
   volta a ficar não confirmado e recebe um novo link.
5. **Given** contas criadas antes desta feature, **When** o organizador entra, **Then** elas são
   tratadas como confirmadas (para não bloquear quem já usa o sistema).

---

### User Story 5 - Avisos de segurança e recuperação de senha com modelo (Priority: P2)

A redefinição de senha passa a usar o modelo de e-mail. Quando a senha é alterada (pela tela de
troca de senha ou pela redefinição), o organizador recebe o aviso "Sua senha foi alterada", com a
orientação de redefinir a senha se não foi ele.

**Why this priority**: o envio já existe; aqui ele ganha o modelo padronizado e o aviso de
segurança que hoje falta.

**Independent Test**: pedir a redefinição, conferir o e-mail com o modelo novo, redefinir e
conferir o aviso de senha alterada.

**Acceptance Scenarios**:

1. **Given** o pedido de redefinição, **When** o e-mail existe, **Then** chega o e-mail com o link
   (validade de 1 hora, uso único), no modelo padrão; a resposta da tela continua a mesma para
   e-mails existentes e inexistentes.
2. **Given** a senha alterada por qualquer caminho, **When** a alteração é concluída, **Then** chega
   o aviso de senha alterada, sem a senha nem link de acesso direto.

---

### User Story 6 - Participante recebe as boas-vindas da campanha (Priority: P3)

Quando a campanha tem "E-mail de boas-vindas" ligado (assunto e texto já configuráveis no passo
Configurações), o participante recebe esse e-mail ao se inscrever, dentro do modelo padrão, com o
texto do organizador e o link de indicação dele.

**Why this priority**: a configuração já existe e hoje não faz nada.

**Independent Test**: ligar as boas-vindas com assunto e texto, inscrever-se e conferir o e-mail.

**Acceptance Scenarios**:

1. **Given** as boas-vindas ligadas, **When** o participante se inscreve com e-mail, **Then** recebe
   o e-mail com o assunto e o texto do organizador e o link de indicação.
2. **Given** o texto do organizador com HTML ou script, **When** o e-mail é montado, **Then** o texto
   aparece como texto (com quebras de linha), nunca interpretado como HTML.
3. **Given** a campanha que exige verificação, **When** o participante se inscreve, **Then** a
   confirmação e as boas-vindas vão num único e-mail.

---

### User Story 7 - Pasta de modelos de e-mail (Priority: P1)

Todos os e-mails do Viralt vêm de modelos guardados numa pasta do projeto, um por mensagem, com
versão em HTML e em texto simples, a identidade visual do Viralt (logo e cores) e campos variáveis
(nome, link, título da campanha). Quem mantém o sistema altera o texto de um e-mail editando só o
modelo.

**Why this priority**: é a base de todos os outros e-mails.

**Independent Test**: abrir a pasta, conferir um modelo por mensagem e uma página de pré-visualização
de cada modelo com dados de exemplo.

**Acceptance Scenarios**:

1. **Given** a pasta de modelos, **When** é aberta, **Then** tem um modelo para cada e-mail desta
   spec, nos idiomas suportados.
2. **Given** um campo variável com caracteres especiais (`<`, `&`, aspas), **When** o e-mail é
   montado, **Then** o valor aparece escapado, sem quebrar o HTML.
3. **Given** um campo variável ausente num modelo, **When** o e-mail é montado, **Then** o envio é
   recusado com erro claro nos testes (o modelo nunca sai com `{{campo}}` visível).

---

### Edge Cases

- **Provedor de e-mail fora do ar ou sem configuração**: a ação principal (cadastro, inscrição,
  redefinição) não falha por causa do e-mail; a falha é registrada no log e o usuário pode pedir o
  reenvio.
- **Envios em massa por abuso**: pedidos de link e convites têm limite por participante, por e-mail
  e por IP.
- **E-mail com letras maiúsculas ou espaços**: comparado sem diferença de caixa e sem espaços nas
  pontas.
- **Link aberto em outro dispositivo**: a confirmação funciona sem estar logado; o link carrega
  tudo o que é preciso.
- **Participante confirma depois de a campanha encerrar**: o e-mail fica confirmado, mas os pontos
  da tarefa não entram (campanha fechada).
- **Tarefa "Confirmar e-mail" adicionada depois de o participante já ter confirmado**: a tarefa
  aparece concluída assim que ele a vê, com os pontos creditados uma vez.
- **Convite para um e-mail que depois se inscreve sem usar o link**: não conta como indicação (o
  vínculo é pelo link).
- **Duas tarefas "Confirmar e-mail" ou "Convidar amigos" na mesma campanha**: o construtor permite
  só uma de cada.
- **Aviso ao ganhador**: continua com o mesmo comportamento, agora com o modelo padrão.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: O sistema MUST manter uma pasta de modelos de e-mail no projeto, com um modelo por
  mensagem, versões HTML e texto simples, identidade visual do Viralt e campos variáveis
  escapados.
- **FR-002**: Todos os e-mails (novos e os dois existentes) MUST ser montados a partir desses
  modelos e enviados pelo provedor de e-mail já integrado.
- **FR-003**: Na criação da conta, o organizador MUST receber um e-mail de boas-vindas com o link de
  confirmação do e-mail (validade de 24 horas, uso único).
- **FR-004**: O organizador MUST poder reenviar a confirmação pelo painel (limite de 1 por minuto e 5
  por hora) e ver o aviso "e-mail não confirmado" até confirmar. A falta de confirmação MUST NOT
  bloquear nenhuma ação do painel.
- **FR-005**: Contas existentes antes desta feature MUST ser consideradas confirmadas; trocar o
  e-mail da conta MUST exigir nova confirmação.
- **FR-006**: A redefinição de senha MUST usar o modelo e manter as regras atuais (1 hora, uso único,
  resposta igual para e-mails existentes e inexistentes).
- **FR-007**: Toda alteração de senha MUST gerar o aviso "senha alterada" ao organizador.
- **FR-008**: O método de pontuar "Confirmar e-mail" MUST enviar o link ao participante, confirmar o
  e-mail ao abrir o link (24 horas, uso único) e creditar os pontos uma vez, respeitando as regras de
  cumprimento existentes (campanha aberta, obrigatória primeiro, desbloqueio).
- **FR-009**: A confirmação de e-mail do participante MUST valer para a campanha toda: uma vez
  confirmado, o participante fica confirmado nessa campanha independentemente da tarefa.
- **FR-010**: Com "Exigir verificação de e-mail" ligada, o sistema MUST enviar a confirmação na
  inscrição e recusar o cumprimento de tarefas até a confirmação, com mensagem e reenvio.
- **FR-011**: Com "Exigir verificação de e-mail" ligada, indicações (link e convite) MUST pontuar só
  depois que o amigo confirmar o e-mail.
- **FR-012**: O método de pontuar "Convidar amigos por e-mail" MUST enviar um convite por e-mail de
  amigo com o nome do participante, o título da campanha e o link de indicação, e creditar os pontos
  da tarefa a cada convite enviado com sucesso (até o limite de convites que pontuam definido pelo
  organizador, no máximo 20); até 5 e-mails por
  envio, 20 por participante por campanha, um convite por e-mail de destino por campanha; recusa
  e-mails inválidos, o próprio e-mail e e-mails já inscritos.
- **FR-013**: O cartão de convite MUST listar os e-mails já convidados de forma parcialmente
  oculta, os pontos ganhos e quantos convidados se inscreveram.
- **FR-014**: Com "E-mail de boas-vindas" ligado, o participante MUST receber, ao se inscrever, o
  assunto e o texto do organizador (como texto puro) no modelo padrão, com o link de indicação.
- **FR-015**: O aviso ao ganhador MUST continuar funcionando, agora com o modelo padrão.
- **FR-016**: Falhas de envio MUST NOT impedir a ação principal e MUST ser registradas sem expor
  tokens, links de confirmação ou senhas no log.
- **FR-017**: Os pedidos de envio (confirmação, reenvio, convites) MUST ter limites por
  participante/organizador, por e-mail de destino e por IP.
- **FR-018**: Os novos métodos MUST aparecer no catálogo, no construtor, na página pública e no
  preview, com textos em pt, en e es, e a documentação MUST ser atualizada.

### Key Entities

- **Modelo de e-mail**: identificador da mensagem, idioma, assunto, corpo HTML, corpo texto e campos
  variáveis.
- **Token de confirmação de e-mail**: a quem pertence (organizador ou participante), e-mail
  confirmado, validade, uso; guardado de forma que o banco não revele o link.
- **Organizador (conta)**: ganha o estado de e-mail confirmado e a data da confirmação.
- **Participante**: o estado de e-mail confirmado (que já existe) passa a ser usado de fato.
- **Convite por e-mail**: campanha, participante que convidou, e-mail convidado (normalizado), data
  de envio e se o convidado se inscreveu.
- **Método de pontuar**: dois tipos novos (Confirmar e-mail e Convidar amigos por e-mail), com os
  pontos e, no convite, o limite opcional de convites que pontuam.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: 100% dos e-mails enviados pelo Viralt usam os modelos da pasta (nenhum texto de e-mail
  escrito direto no código).
- **SC-002**: O participante confirma o e-mail (pedir o link, abrir e voltar à campanha) em menos de
  1 minuto.
- **SC-003**: 100% dos links de confirmação vencidos, reutilizados ou adulterados são recusados sem
  creditar pontos.
- **SC-004**: Com "Exigir verificação de e-mail" ligada, 0 pontos são creditados a participantes não
  confirmados.
- **SC-005**: Nenhum e-mail recebe mais de um convite da mesma campanha, e nenhum participante envia
  mais de 20 convites por campanha.
- **SC-006**: Falha do provedor de e-mail não impede cadastro, inscrição nem redefinição de senha
  (0 erros mostrados ao usuário por causa do envio).
- **SC-007**: 0 violações de acessibilidade A/AA nos cartões novos, no aviso do painel e nas páginas
  de confirmação, a 375 e a 1280 px; os e-mails têm versão em texto simples.

## Assumptions

- O provedor de e-mail é o já integrado (MailerSend, chamado direto, sem serviço intermediário);
  remetente e credenciais vêm da configuração existente.
- Os modelos são arquivos do projeto (não modelos guardados no painel do provedor), para serem
  versionados e revisados junto com o código.
- Idioma dos e-mails: pt-BR para o organizador; para o participante, o idioma em que ele usava a
  página ao se inscrever (pt, en ou es), com pt como padrão.
- Validade dos links de confirmação: 24 horas; da redefinição de senha: 1 hora (como hoje).
- O convite por e-mail é enviado em nome do Viralt ("Fulano convidou você para…"), sem permitir texto
  livre do participante, para reduzir o uso como spam.
- Como os pontos do convite entram no envio, o abuso é contido pelos limites (20 convites por
  participante por campanha, um convite por e-mail de destino por campanha, recusa de e-mails já
  inscritos e do próprio e-mail) e pela ausência de texto livre no convite. Um endereço que não
  existe ainda conta como convite enviado: o Viralt não espera a confirmação de entrega.
- E-mails de moderação (envio aprovado ou recusado) e lembretes ficam fora desta versão.
