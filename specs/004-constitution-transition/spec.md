# Feature Specification: Resolver as pendências de transição da constitution

**Feature Branch**: `004-constitution-transition`
**Created**: 2026-11-27
**Status**: Draft
**Input**: User description: "Resolver as pendências da seção Transição da constitution v4.0.1:
- TODO(AUTH-JWT): substituir o NAuth (Basic token, NAuth__*, chave login-with-metamask:auth) por JWT
  Bearer próprio via dotnet-auth, com migração dos usuários existentes. Corrigir junto o token de
  indicação do participante (o backend resolve ?ref= pelo Token secreto em vez do ReferralToken).
- TODO(DEPLOY-K8S): substituir o deploy via SSH (docker-compose-prod.yml, deploy-prod.yml) pelo
  deploy no cluster Kubernetes da emagine (skill k8s-deploy).
- TODO(A11Y): auditar e corrigir a acessibilidade das telas administrativas (WCAG 2.1 AA).

Incluir também os desvios menores: remover o locale fr (a constitution define pt, en, es) e
renomear o pacote frontend de monexup-app para viralt."

## Clarifications

### Session 2026-11-28

- Q: Como os organizadores existentes recuperam o acesso após a troca do login? → A: Não há
  migração. As contas são criadas do zero no Viralt, e eventuais campanhas de teste existentes são
  reatribuídas manualmente ou descartadas.
- Q: A virada de DNS e o desligamento do servidor atual fazem parte da feature? → A: O sistema ainda
  não está em produção, então não há virada. A feature prepara o deploy no cluster (pipeline,
  manifestos e segredos) e remove o deploy via SSH.

## Contexto

A constitution v4.0.1 lista três pendências na seção "Transição". São padrões já adotados que o
código ainda não segue:

1. **Autenticação**: os organizadores entram por um serviço externo legado (NAuth), com token
   Basic. As contas ficam nesse serviço, e o Viralt guarda só o identificador do dono em cada
   campanha.
2. **Deploy**: o repositório só tem um deploy por servidor SSH com docker compose, e não o deploy
   no cluster Kubernetes compartilhado da emagine. O sistema ainda não está em produção.
3. **Acessibilidade**: as telas públicas foram auditadas na feature 003. As telas do painel do
   organizador ainda não.

Além disso:

- **Link de indicação**: o link que um participante compartilha leva o token secreto dele, e não
  um código público de indicação. Quem recebe o link consegue agir em nome do participante. Isso foi
  detectado na feature 003.
- **Francês**: o frontend oferece francês, que a constitution não prevê, e as traduções estão
  incompletas.
- **Nome do pacote**: o pacote do frontend ainda tem o nome de outro produto.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Organizador entra com conta própria do Viralt (Priority: P1)

Um organizador de campanhas cria a conta, entra, sai e recupera a senha diretamente no Viralt, sem
depender do serviço externo legado. O sistema ainda não está em produção, então não há contas a
migrar: todas as contas são criadas do zero no Viralt.

**Why this priority**: é a pendência de maior risco e a base de todo o painel. Enquanto o login
depender do serviço legado, o Viralt herda as falhas e a indisponibilidade dele, e viola a
constitution.

**Independent Test**:
1. Cadastrar uma conta nova, entrar, criar uma campanha, sair e entrar de novo.
2. Uma requisição autenticada com o formato antigo (Basic) é recusada.

**Acceptance Scenarios**:

1. **Given** um visitante sem conta, **When** ele se cadastra com nome, e-mail e senha, **Then** a
   conta é criada, ele fica logado e chega ao painel.
2. **Given** um organizador com conta, **When** ele entra com e-mail e senha corretos, **Then** ele
   acessa o painel, e a sessão continua válida até expirar ou até ele sair.
3. **Given** um organizador logado, **When** ele sai, **Then** as telas do painel deixam de abrir
   sem novo login.
4. **Given** um organizador que esqueceu a senha, **When** ele pede a recuperação, **Then** recebe
   por e-mail um link de uso único e validade limitada para definir uma senha nova.
5. **Given** uma requisição ao painel sem credencial ou com credencial inválida ou expirada,
   **When** ela chega à API, **Then** é recusada sem expor dados, e o frontend leva o usuário à tela
   de login.
6. **Given** o organizador A logado, **When** ele lista, abre, edita ou exclui campanhas, **Then**
   só vê e altera as dele, e nunca as do organizador B.

---

### User Story 2 - Link de indicação não expõe a identidade do participante (Priority: P1)

Um participante compartilha o link de indicação da campanha. Quem abre o link é contado como
indicação dele, mas não consegue completar ações, ver as entradas nem se passar pelo participante.

**Why this priority**: é uma falha de segurança ativa em produção. Afeta todos os participantes que
compartilham o link, que é o mecanismo central de viralização do produto.

**Independent Test**:
1. O participante A se inscreve e copia o link de indicação.
2. Verificar que o link não contém o identificador secreto de A.
3. O visitante B se inscreve pelo link: A ganha a indicação e B não ganha acesso às entradas de A.

**Acceptance Scenarios**:

1. **Given** um participante inscrito, **When** ele vê o link de indicação, **Then** o link contém
   só um código público de indicação, diferente da credencial secreta dele.
2. **Given** um visitante que abriu o link de indicação, **When** ele se inscreve, **Then** a
   indicação é creditada ao dono do link.
3. **Given** alguém que tem só o código público de indicação, **When** tenta completar ações ou
   consultar entradas com esse código, **Then** a operação é recusada.
4. **Given** links de indicação já compartilhados antes da correção, **When** são abertos, **Then**
   a inscrição continua funcionando, mas o código antigo deixa de dar acesso às ações do dono
   (ver FR-011).

---

### User Story 3 - Deploy do Viralt preparado para o cluster Kubernetes da emagine (Priority: P2)

A equipe passa a ter tudo pronto para publicar a API e o frontend do Viralt no cluster Kubernetes
compartilhado da emagine por um pipeline automatizado. O deploy via servidor SSH é removido. Como o
sistema ainda não está em produção, não há virada nem servidor a desligar.

**Why this priority**: não bloqueia usuários, mas é exigência da constitution e precisa estar
pronto antes do lançamento. A configuração de produção depende do login novo (US1), que traz a
chave de assinatura das sessões.

**Independent Test**: um push na branch principal publica uma versão no cluster. O endereço
configurado responde com essa versão, a API e o frontend ficam saudáveis, e voltar à versão
anterior é possível com um comando.

**Acceptance Scenarios**:

1. **Given** uma alteração aprovada na branch principal, **When** o pipeline roda, **Then** as
   imagens são publicadas e o cluster passa a servir a versão nova, sem intervenção manual.
2. **Given** a versão nova com falha de saúde, **When** o rollout falha, **Then** a versão anterior
   continua atendendo e o pipeline marca falha.
3. **Given** o Viralt publicado no cluster, **When** um usuário acessa o endereço configurado,
   **Then** o frontend, a API, a página pública da campanha e o widget embutido funcionam.
4. **Given** a entrega concluída, **When** se procura o deploy via SSH no repositório, **Then** o
   pipeline e os arquivos exclusivos dele não existem mais.
5. **Given** segredos de produção (banco, e-mail, storage, chave de assinatura do login), **When** a
   aplicação roda no cluster, **Then** eles vêm de segredos do cluster e nunca ficam versionados no
   repositório.

---

### User Story 4 - Painel do organizador acessível (Priority: P3)

Um organizador que usa teclado ou leitor de tela consegue usar todas as telas do painel: lista de
campanhas, criação e edição, detalhe, participantes, moderação, sorteio de ganhadores, conta e
dashboard.

**Why this priority**: a constitution exige WCAG 2.1 AA e as telas públicas já cumprem. O painel tem
menos usuários, mas sem ele a pendência não fecha.

**Independent Test**: a auditoria automática não encontra violações AA em nenhuma tela do painel,
com dados reais. O roteiro manual só por teclado completa os fluxos principais.

**Acceptance Scenarios**:

1. **Given** qualquer tela do painel com dados, **When** a auditoria automática roda nas larguras
   de celular e de desktop, **Then** não há violação de nível A nem AA.
2. **Given** um organizador usando só o teclado, **When** ele cria uma campanha, adiciona prêmios,
   publica e sorteia um ganhador, **Then** consegue concluir tudo com foco visível e ordem lógica.
3. **Given** um leitor de tela, **When** o organizador navega pelo formulário de campanha e pela
   tabela de participantes, **Then** campos, erros, cabeçalhos de tabela e mensagens de status são
   anunciados corretamente.

---

### User Story 5 - Idiomas e identidade do projeto consistentes (Priority: P3)

O visitante só encontra os idiomas suportados (português, inglês e espanhol), e o projeto se
identifica como Viralt em todos os artefatos.

**Why this priority**: desvio pequeno, de baixo risco, que evita texto misturado para quem escolhe
francês.

**Independent Test**:
1. O seletor de idioma mostra só pt, en e es.
2. Um navegador configurado em francês recebe a interface num idioma suportado.
3. Nenhum artefato do frontend usa o nome do produto anterior.

**Acceptance Scenarios**:

1. **Given** um visitante, **When** abre o seletor de idioma, **Then** vê só Português, English e
   Español.
2. **Given** um navegador com idioma preferido francês, ou um idioma salvo anteriormente como
   francês, **When** o visitante abre o Viralt, **Then** a interface aparece no idioma padrão (pt),
   sem textos faltando.
3. **Given** o pacote do frontend, **When** se consulta o nome dele, **Then** é `viralt`.

### Edge Cases

- **Campanhas de teste com dono do sistema legado**: como não há migração, essas campanhas ficam
  com um dono que não existe mais. Elas são reatribuídas manualmente a uma conta nova ou descartadas
  (FR-006), e nunca ficam visíveis para outro organizador.
- **Sessão antiga do frontend** (credencial legada salva no navegador): o frontend descarta a
  sessão antiga e pede novo login, sem travar nem repetir erros.
- **Token de login expirado no meio de um formulário longo**: o organizador é levado ao login. A
  perda do rascunho é aceitável, mas a mensagem deixa claro o motivo.
- **Tentativas repetidas de senha errada**: o sistema limita as tentativas para dificultar força
  bruta, sem revelar se o e-mail existe.
- **Recuperação de senha para e-mail inexistente**: a resposta é igual à de um e-mail existente,
  para não revelar contas.
- **Código de indicação inexistente ou de outra campanha**: a inscrição segue normalmente, sem
  crédito de indicação e sem erro para o visitante.
- **Primeiro deploy no cluster com banco vazio**: as migrações de banco são aplicadas sem passo
  manual e a aplicação sobe saudável.
- **Rollout com falha**: a versão anterior continua atendendo. No primeiro deploy, que não tem
  versão anterior, o pipeline só marca a falha.

## Requirements *(mandatory)*

### Functional Requirements

**Autenticação (US1)**

- **FR-001**: O sistema DEVE permitir que organizadores criem conta com nome, e-mail e senha, e
  entrem e saiam, sem depender do serviço de autenticação legado.
- **FR-002**: Toda operação do painel DEVE exigir credencial de sessão válida emitida pelo próprio
  Viralt.
  - A credencial expira após um período configurável, com padrão de 90 dias, conforme a
    constitution.
  - O formato legado (Basic) DEVE ser recusado.
- **FR-003**: Senhas DEVEM ser armazenadas só como hash forte com sal, nunca em texto ou de forma
  reversível. O e-mail DEVE ser único por conta, sem diferenciar maiúsculas de minúsculas.
- **FR-004**: O organizador DEVE poder recuperar a senha por um link enviado por e-mail, de uso
  único e com validade de no máximo 1 hora.
- **FR-005**: O organizador logado DEVE poder ver e editar o próprio perfil (nome e e-mail) e
  trocar a senha, informando a senha atual.
- **FR-006**: Não há migração de contas do sistema legado. Todas as contas são criadas do zero no
  Viralt. Campanhas existentes cujo dono não tem conta nova são reatribuídas manualmente a uma conta
  ou descartadas, com o procedimento documentado no quickstart da feature.
- **FR-007**: O vínculo entre campanha e dono DEVE apontar para a conta própria do Viralt.
  Nenhuma campanha pode ficar visível para quem não é o dono dela.
- **FR-008**: Cada organizador DEVE ver e alterar só as próprias campanhas, e os prêmios,
  participantes, ganhadores e envios delas. A lista de campanhas do painel DEVE ser filtrada pelo
  dono.
- **FR-009**: Toda a dependência do serviço legado DEVE ser removida do backend, do frontend, da
  configuração e da documentação. Isso inclui:
  - pacotes;
  - variáveis de configuração `NAuth__*`;
  - a chave de sessão legada do navegador.
- **FR-010**: Tentativas de login com falha DEVEM ser limitadas por conta e por origem. As
  mensagens de erro de login e de recuperação NÃO DEVEM revelar se um e-mail está cadastrado.

**Indicação (US2)**

- **FR-011**: Cada participante DEVE ter um código público de indicação distinto da credencial
  secreta.
  - O link de indicação DEVE usar só o código público.
  - A atribuição de indicação DEVE usar só o código público.
  - Ações e consultas do participante DEVEM aceitar só a credencial secreta.
  - Links antigos com a credencial secreta podem continuar creditando a indicação por compatibilidade.
    Eles NÃO DEVEM dar ao portador nenhum acesso além do que o código público dá.
- **FR-012**: Participantes existentes sem código público DEVEM recebê-lo automaticamente, sem
  alterar a credencial secreta, para não deslogar quem já está inscrito.

**Deploy (US3)**

- **FR-013**: A API e o frontend DEVEM ser publicados no cluster Kubernetes compartilhado da
  emagine. O padrão da constitution e da skill `k8s-deploy` define o namespace próprio, a entrada
  pelo túnel e ingress compartilhados e as imagens num registro de contêineres.
- **FR-014**: O deploy DEVE ser disparado automaticamente a cada versão aprovada na branch
  principal, com verificação de saúde e retorno automático à versão anterior se o rollout falhar.
- **FR-015**: Segredos de produção DEVEM vir de segredos do cluster e nunca ficar versionados. O
  repositório DEVE ter só exemplos com valores fictícios.
- **FR-016**: O deploy no cluster DEVE manter as URLs públicas no mesmo formato: a página pública
  `/c/:slug` e o widget `/widget/:slug`. As migrações de banco DEVEM ser aplicadas sem passo manual.
- **FR-017**: O pipeline de deploy via SSH e os arquivos exclusivos dele DEVEM ser removidos nesta
  feature, porque não há produção a preservar. O ambiente local de desenvolvimento com docker
  compose continua. A escolha do domínio definitivo e a configuração de DNS de lançamento ficam fora
  do escopo; o deploy funciona com um host configurável.

**Acessibilidade (US4)**

- **FR-018**: Todas as telas do painel do organizador DEVEM atender WCAG 2.1 AA. São elas:
  - campanhas: lista, criação e edição, detalhe;
  - participantes, moderação de envios e ganhadores;
  - dashboard;
  - conta: perfil, senha, login, cadastro e recuperação;
  - as demais telas administrativas que restarem.
- **FR-019**: A auditoria automática DEVE rodar com dados reais em cada tela do painel, nas larguras
  de celular e de desktop, e o resultado DEVE ficar registrado na documentação da feature.
- **FR-020**: Os fluxos principais do painel DEVEM ser completáveis só por teclado: criar,
  editar e publicar campanha, adicionar prêmios, moderar e sortear ganhador.

**Desvios menores (US5)**

- **FR-021**: O idioma francês DEVE ser removido do seletor e dos arquivos de tradução.
  Preferências salvas ou de navegador em idioma não suportado DEVEM cair no idioma padrão (pt).
- **FR-022**: O pacote do frontend DEVE se chamar `viralt`, e restos do nome do produto anterior
  DEVEM ser removidos dos artefatos do frontend: metadados, títulos e textos de preço.

**Encerramento**

- **FR-023**: Ao final, a seção "Transição" da constitution DEVE ser atualizada, removendo os TODOs
  resolvidos (AUTH-JWT, DEPLOY-K8S e A11Y). A documentação de execução e de configuração (README,
  CLAUDE.md e exemplos de ambiente) DEVE refletir a autenticação e o deploy novos.

### Key Entities *(include if feature involves data)*

- **Organizador (Usuário)**: pessoa que cria e administra campanhas. Tem identificador, nome, e-mail único, hash de senha, datas de criação e de último
  acesso, e estado (ativo ou bloqueado). É dono de campanhas.
- **Pedido de recuperação de senha**: vinculado a um organizador. Tem validade curta e é de uso
  único.
- **Participante (Client)**: pessoa inscrita numa campanha. Tem uma **credencial secreta**, para
  agir e consultar as próprias entradas, e um **código público de indicação**, para compartilhar.
- **Indicação (Referral)**: liga o participante que indicou ao participante indicado, resolvida
  pelo código público.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Após a entrega, toda campanha tem como dono uma conta própria do Viralt. Nenhuma fica
  vinculada a um identificador do sistema legado.
- **SC-002**: Um organizador novo cria conta e chega ao painel em menos de 2 minutos. A recuperação
  de senha leva menos de 5 minutos.
- **SC-003**: Zero requisições ao serviço de autenticação legado em produção após a entrega, e zero
  referências a ele no repositório.
- **SC-004**: Zero links de indicação gerados após a entrega contêm a credencial secreta do
  participante. Testes de segurança confirmam que o código público não completa ações nem lê
  entradas.
- **SC-005**: Um organizador nunca consegue ler nem alterar dados de campanhas de outro
  organizador. Os testes cobrem listar, abrir, editar, excluir e sortear.
- **SC-006**: Uma versão aprovada chega à produção no cluster em até 15 minutos, sem passo manual.
  Voltar à versão anterior leva menos de 5 minutos.
- **SC-007**: O primeiro deploy no cluster, com o banco vazio, sobe a API e o frontend saudáveis
  sem nenhum passo manual além de cadastrar os segredos.
- **SC-008**: A auditoria automática encontra zero violações AA nas telas do painel com dados, e o
  roteiro só por teclado completa 100% dos fluxos principais.
- **SC-009**: O seletor de idioma mostra exatamente 3 idiomas, e nenhum artefato do frontend contém
  o nome do produto anterior.
- **SC-010**: A seção "Transição" da constitution fica sem os TODOs AUTH-JWT, DEPLOY-K8S e A11Y.

## Assumptions

- O sistema ainda não está em produção: não há usuários reais nem dados a preservar.
- O padrão de autenticação é o da skill `dotnet-auth`: login por e-mail e senha, credencial com
  expiração padrão de 90 dias e Bearer em toda chamada autenticada. Login social e autenticação em
  dois fatores ficam fora do escopo.
- O e-mail de recuperação de senha usa o envio direto pelo MailerSend, que já existe no projeto
  (feature 002).
- O cluster, o túnel, o ingress compartilhado e o registro de contêineres da emagine já existem e
  estão operando. A feature só cria os recursos do Viralt dentro deles, conforme a skill
  `k8s-deploy`.
- O banco do ambiente no cluster é um PostgreSQL acessível pelo cluster, com a conexão passada por
  segredo. A feature não muda de tecnologia de banco.
- As telas legadas herdadas do produto anterior (rede, perfis, produtos, pedidos e faturas) que
  dependem só do serviço legado podem ser removidas se não tiverem função no Viralt. A decisão por
  tela fica registrada no plano.
- As entregas por história podem ir em PRs separados, nesta ordem: US2 e US5 (rápidas), US1, US3 e
  US4. A constitution só é atualizada quando a pendência correspondente é entregue.
- Os agentes responsáveis seguem a constitution:
  - `dotnet-developer`: backend;
  - `qa-developer`: testes do backend;
  - `react-developer`: frontend e acessibilidade;
  - `ux-designer`: ajustes visuais de acessibilidade, se necessários;
  - `devops-engineer`: Kubernetes e pipeline;
  - `analyst`: documentação.
