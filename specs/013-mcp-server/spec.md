# Feature Specification: Servidor MCP do Viralt com tokens de acesso

**Feature Branch**: `013-mcp-server`
**Created**: 2026-12-09
**Status**: Draft
**Input**: User description: "Implemente um MCP: deve ter todas as funcionalidade que existem na API; deve funcionar em um projeto e container separado; o usuário pode criar tokens para acessar, onde ele pode definir a data de expiração; na tela desses tokens deve ensinar a usar"

## Contexto

O Viralt hoje é operado pelo painel web (organizador) e pela página pública (participante). Esta
feature cria um **servidor MCP** (Model Context Protocol) para que o organizador opere a própria conta
a partir de assistentes de IA (Claude, ChatGPT, editores com agente etc.): criar e editar campanhas,
tarefas, prêmios, ver participantes e números, moderar envios, sortear e avisar ganhadores.

O acesso é feito por **tokens pessoais** que o organizador cria no painel, com nome e data de
expiração. A mesma tela mostra como conectar o token aos assistentes mais comuns.

O servidor MCP roda como um serviço próprio, separado da API, e age sempre em nome do dono do token,
com as mesmas regras e limites do painel.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Criar e gerenciar tokens de acesso (Priority: P1)

O organizador abre "Tokens de acesso" no painel, informa um nome (ex.: "Claude no notebook") e a data
de expiração, e cria o token. O valor completo aparece **uma única vez**, com botão de copiar e o
aviso de que não será mostrado de novo. Na lista ele vê nome, início do token (prefixo), criação,
expiração, último uso e situação (ativo, expirado, revogado) e pode revogar qualquer token.

**Why this priority**: sem token não há acesso ao MCP; é a base de tudo e já entrega controle e
segurança ao organizador.

**Independent Test**: criar um token, ver o valor uma vez, recarregar a página e confirmar que só o
prefixo aparece; revogar e confirmar a situação "Revogado".

**Acceptance Scenarios**:

1. **Given** um organizador logado, **When** cria um token com nome e expiração válidos, **Then** o
   valor completo aparece uma vez com botão de copiar, e a lista passa a mostrar o token como "Ativo".
2. **Given** um token recém-criado, **When** o organizador fecha o aviso ou recarrega a página,
   **Then** o valor completo não pode mais ser visto, só o prefixo.
3. **Given** um token ativo, **When** o organizador o revoga (com confirmação), **Then** a situação
   vira "Revogado" e o token deixa de funcionar imediatamente.
4. **Given** uma data de expiração no passado ou acima do limite permitido, **When** o organizador
   tenta criar, **Then** a criação é recusada com mensagem clara.
5. **Given** um organizador, **When** abre a tela, **Then** vê apenas os próprios tokens.

---

### User Story 2 - Aprender a conectar na própria tela de tokens (Priority: P1)

Na tela de tokens há uma seção "Como usar" com: o que é o MCP do Viralt e o que dá para fazer, o
endereço do servidor, passo a passo para conectar nos assistentes mais usados (Claude Desktop, Claude
Code, Cursor/VS Code e um cliente MCP genérico), com blocos de configuração prontos para copiar,
exemplos de pedidos ("crie uma campanha de sorteio de um fone até sexta…", "quantos participantes a
campanha X tem?") e cuidados de segurança (não compartilhar o token, revogar se vazar, preferir
expiração curta).

**Why this priority**: o usuário pediu explicitamente; sem instrução, o token não tem uso para quem
não conhece MCP.

**Independent Test**: um organizador que nunca usou MCP segue a seção e conecta um assistente sem
ajuda externa.

**Acceptance Scenarios**:

1. **Given** a tela de tokens, **When** o organizador abre "Como usar", **Then** vê o endereço do
   servidor e um bloco de configuração para cada assistente listado, cada um com botão de copiar.
2. **Given** que um token acabou de ser criado, **When** o organizador copia um bloco de configuração,
   **Then** o bloco já vem com esse token preenchido (só enquanto o valor ainda está visível); depois
   disso o bloco mostra um marcador para o token.
3. **Given** a tela em pt, en ou es, **When** é aberta, **Then** todo o texto de ajuda aparece no idioma
   escolhido.

---

### User Story 3 - Operar campanhas pelo assistente de IA (Priority: P1)

Com o token configurado, o organizador pede ao assistente para listar, criar, editar, duplicar,
publicar e excluir campanhas; gerenciar tarefas (métodos de pontuar), prêmios e campos do formulário;
e enviar imagens. O assistente usa as ferramentas do MCP, que aplicam exatamente as mesmas validações
do painel e devolvem os mesmos erros.

**Why this priority**: é o valor central do MCP: fazer pelo assistente o que hoje se faz no construtor.

**Independent Test**: pelo assistente, criar uma campanha com 3 tarefas e 2 prêmios, publicá-la e
abrir a página pública dela no navegador.

**Acceptance Scenarios**:

1. **Given** um token válido, **When** o assistente pede a lista de campanhas, **Then** recebe só as
   campanhas do dono do token.
2. **Given** dados inválidos (ex.: tarefa de link sem endereço), **When** o assistente tenta salvar,
   **Then** recebe o mesmo erro e o mesmo código que o painel mostraria.
3. **Given** uma campanha de outro organizador, **When** o assistente tenta lê-la ou alterá-la, **Then**
   recebe "não encontrado", sem revelar que ela existe.
4. **Given** uma imagem enviada pelo assistente, **When** é salva, **Then** passa pelas mesmas regras
   de tipo e tamanho do painel e fica disponível para a campanha.

---

### User Story 4 - Acompanhar participantes, moderar e premiar (Priority: P2)

Pelo assistente, o organizador consulta números da campanha e do painel geral, lista e exporta
participantes, vê respostas e inscritos na newsletter, aprova ou recusa envios moderados, desclassifica
ou exclui participantes, sorteia ganhadores e envia os avisos aos ganhadores.

**Why this priority**: completa a cobertura da API para o dia a dia, mas depende da US3 para existir
campanha com dados.

**Independent Test**: numa campanha com participantes, pedir ao assistente o ranking, aprovar um envio
pendente, sortear 1 ganhador e avisá-lo; conferir no painel.

**Acceptance Scenarios**:

1. **Given** uma campanha com participantes, **When** o assistente pede os números, **Then** recebe os
   mesmos valores do painel.
2. **Given** um envio pendente, **When** o assistente o aprova, **Then** os pontos são creditados ao
   participante como no painel.
3. **Given** uma ação irreversível ou que envia e-mails (excluir campanha ou participante, sortear,
   avisar ganhadores), **When** é oferecida ao assistente, **Then** vem marcada como destrutiva, para
   que o assistente peça confirmação ao usuário antes de executar.

---

### User Story 5 - Token expirado, revogado ou inválido (Priority: P2)

Quando o token expira ou é revogado, o assistente passa a receber uma resposta clara de acesso negado,
com orientação para criar outro token no painel. O organizador recebe um aviso por e-mail alguns dias
antes de um token expirar.

**Why this priority**: segurança e boa experiência no fim de vida do token.

**Independent Test**: criar um token com expiração próxima, deixá-lo expirar e chamar qualquer
ferramenta; conferir a mensagem e a situação "Expirado" no painel.

**Acceptance Scenarios**:

1. **Given** um token expirado ou revogado, **When** é usado, **Then** o acesso é negado com mensagem
   que indica criar um novo token, e nenhum dado é retornado.
2. **Given** um token que expira em 7 dias, **When** chega esse prazo, **Then** o dono recebe um e-mail
   avisando, uma única vez por token.
3. **Given** um token válido, **When** é usado, **Then** o "último uso" na lista é atualizado.

### Edge Cases

- Token copiado errado (caractere a menos): acesso negado, sem diferenciar "não existe" de "errado".
- Muitas tentativas com tokens inválidos a partir do mesmo endereço: bloqueio temporário.
- Uso intenso de um token válido: limite de chamadas por minuto, com resposta que informa quando tentar
  de novo.
- Organizador que troca a senha: os tokens continuam válidos (são independentes da senha); a tela
  lembra que eles podem ser revogados.
- Conta do organizador removida ou bloqueada: todos os tokens dela deixam de funcionar.
- Limite de tokens ativos por organizador atingido: criação recusada com mensagem que sugere revogar
  algum.
- Ferramenta que devolve muitos itens (participantes, envios): resultado paginado, com indicação de que
  há mais.
- Exportação de participantes ou newsletter: o assistente recebe o conteúdo em texto (CSV), nunca um
  link público.
- Arquivo de envio moderado (privado): só o dono do token acessa, e nunca por endereço público.
- Serviço MCP fora do ar: a API e o painel continuam funcionando normalmente.
- Duas ações ao mesmo tempo pelo painel e pelo assistente: valem as mesmas regras de hoje (o último
  salvamento vence).

## Requirements *(mandatory)*

### Functional Requirements

**Tokens**

- **FR-001**: O organizador MUST poder criar tokens de acesso pessoais informando nome (1–60
  caracteres) e data de expiração.
- **FR-002**: A data de expiração MUST ser escolhida entre atalhos (7, 30, 90 dias, 1 ano) ou uma data
  personalizada, sempre no futuro e no máximo 1 ano após a criação; token sem expiração não é
  permitido.
- **FR-003**: O valor completo do token MUST ser exibido uma única vez, na criação; depois o sistema
  guarda apenas uma forma irreversível dele e mostra só o prefixo identificador.
- **FR-004**: O token MUST ter um prefixo reconhecível do Viralt, para ser identificado em vazamentos
  e varreduras de segredos.
- **FR-005**: A lista MUST mostrar nome, prefixo, criação, expiração, último uso e situação (Ativo,
  Expira em breve, Expirado, Revogado), apenas dos tokens do próprio organizador.
- **FR-006**: O organizador MUST poder revogar um token (com confirmação); a revogação vale
  imediatamente e não pode ser desfeita.
- **FR-007**: Cada organizador MUST ter no máximo 10 tokens ativos ao mesmo tempo.
- **FR-008**: O sistema MUST enviar ao dono um e-mail 7 dias antes da expiração de cada token ativo
  (uma vez por token), no idioma da conta, pelos modelos de e-mail existentes.
- **FR-009**: Criar e revogar token MUST exigir a sessão normal do painel; um token não pode criar,
  listar nem revogar tokens.

**Tela "Tokens de acesso"**

- **FR-010**: O painel MUST ter a página "Tokens de acesso", acessível pelo menu da conta, com a lista,
  o botão de criar e a seção "Como usar".
- **FR-011**: "Como usar" MUST conter: explicação curta do que é o MCP do Viralt e o que ele permite;
  endereço do servidor; passo a passo e bloco de configuração pronto para Claude Desktop, Claude Code,
  Cursor/VS Code e cliente MCP genérico; ao menos 5 exemplos de pedidos; cuidados de segurança.
- **FR-012**: Os blocos de configuração MUST ter botão de copiar e vir com o token recém-criado
  preenchido enquanto ele estiver visível; fora disso, com um marcador claro no lugar do token.
- **FR-013**: Toda a tela MUST estar em pt, en e es e seguir o design system e a acessibilidade do
  painel.

**Servidor MCP**

- **FR-014**: O MCP MUST ser um serviço separado da API, publicado em container próprio, no ambiente
  local e no cluster, com endereço próprio e verificação de saúde.
- **FR-015**: O MCP MUST aceitar conexões remotas de clientes MCP por HTTP, autenticadas pelo token no
  cabeçalho de autorização.
- **FR-016**: Toda ferramenta MUST agir em nome do dono do token, com as mesmas regras de propriedade,
  validações, códigos de erro e limites da API; o MCP não acessa dados por fora dessas regras.
- **FR-017**: O MCP MUST oferecer ferramentas para todas as funcionalidades do organizador na API:
  - conta: ver o próprio perfil;
  - campanhas: listar, buscar, ver detalhe, criar, editar, publicar e despublicar, duplicar, excluir;
  - tarefas (métodos de pontuar): listar com estatísticas, criar, editar, reordenar, excluir; consultar
    o catálogo de tipos habilitados e suas regras;
  - campos do formulário: criar, editar, excluir;
  - prêmios: listar, criar, editar, excluir;
  - imagens: enviar imagem de campanha (conteúdo do arquivo) e receber o endereço;
  - participantes: listar, ver detalhe, ranking, desclassificar, excluir, exportar (CSV);
  - respostas, envios moderados (listar, ver arquivo, aprovar, recusar), newsletter (CSV);
  - galeria/submissões de concurso: listar e moderar;
  - ganhadores: sortear, listar, avisar um, avisar todos;
  - números: painel geral e da campanha.
- **FR-018**: Ficam **fora** do MCP: cadastro, login, troca e recuperação de senha, confirmação de
  e-mail, gestão de tokens, ações do participante (inscrever-se, cumprir tarefas, votar, convidar,
  confirmar e-mail de participante), verificação externa por chave, rotas de desenvolvimento e
  utilitários internos.
- **FR-019**: Cada ferramenta MUST ter nome, descrição e parâmetros claros (com exemplos e valores
  permitidos) para que o assistente a use sem consultar documentação externa.
- **FR-020**: Ferramentas irreversíveis ou que enviam e-mails (excluir campanha, tarefa, prêmio, campo
  ou participante; desclassificar; recusar envio; sortear; avisar ganhadores) MUST ser marcadas como
  destrutivas; ferramentas de leitura MUST ser marcadas como somente leitura.
- **FR-021**: Listas MUST ser paginadas (padrão 50, máximo 200 itens) com indicação de próxima página.
- **FR-022**: Erros MUST voltar como mensagem legível e código estável (os mesmos da API), sem expor
  detalhes internos.
- **FR-023**: O MCP MUST aplicar limite de uso por token (60 chamadas por minuto) e bloqueio temporário
  por endereço após 10 tokens inválidos em 1 minuto.
- **FR-024**: Cada uso válido MUST atualizar o "último uso" do token (com precisão de minutos).
- **FR-025**: O MCP MUST registrar cada chamada (token por prefixo, ferramenta, resultado, duração) sem
  gravar o valor do token, senhas, arquivos ou dados pessoais dos participantes.
- **FR-026**: Novas funcionalidades da API para o organizador MUST ganhar a ferramenta correspondente no
  MCP na mesma entrega (regra registrada na documentação do projeto).

### Key Entities

- **Token de acesso pessoal**: pertence a um organizador; nome, prefixo visível, forma irreversível do
  valor, criação, expiração, último uso, revogação (data) e aviso de expiração enviado (sim/não).
- **Ferramenta MCP**: ação exposta ao assistente; nome, descrição, parâmetros, tipo (leitura, escrita,
  destrutiva). Corresponde a uma funcionalidade do organizador na API.
- **Registro de uso**: chamada feita por um token; prefixo, ferramenta, resultado, duração, data.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: 100% das funcionalidades do organizador listadas no FR-017 estão disponíveis como
  ferramentas e cobertas por teste.
- **SC-002**: Um organizador cria um token e conecta um assistente seguindo só a tela "Como usar" em
  menos de 5 minutos.
- **SC-003**: Pelo assistente, criar e publicar uma campanha com 3 tarefas e 2 prêmios leva menos de
  3 minutos de conversa.
- **SC-004**: 0 casos de acesso a dados de outro organizador nos testes de isolamento (todas as
  ferramentas, com ids de outra conta).
- **SC-005**: Token revogado ou expirado é recusado em 100% das chamadas, a partir da primeira chamada
  após a revogação ou expiração.
- **SC-006**: O valor completo de um token não aparece em nenhum lugar depois da criação (tela, banco,
  registros).
- **SC-007**: Indisponibilidade do MCP não afeta a API nem o painel (0 erros no painel com o MCP
  parado).
- **SC-008**: 95% das chamadas de leitura respondem em até 2 segundos.

## Assumptions

- O MCP é para o **organizador** (conta do painel). Ações do participante ficam fora para evitar
  inscrições e pontos fabricados.
- "Todas as funcionalidades da API" = o que o organizador faz pela API REST e pelas consultas do
  painel; rotas de desenvolvimento, verificação externa e gestão de conta/senha ficam fora (FR-018).
- O token dá o mesmo acesso que a conta tem no painel (sem escopos de permissão nesta versão).
- O servidor MCP é remoto (HTTP), não um programa instalado no computador do usuário; os assistentes
  que só aceitam conexão local usam um conector genérico explicado em "Como usar".
- Envio de imagem pelo assistente usa o conteúdo do arquivo (não um link externo), mantendo a regra de
  imagens do projeto.
- O endereço público do MCP em produção segue o padrão do cluster (subdomínio próprio do Viralt);
  local: porta própria no docker compose.
- O MCP usa o mesmo banco e as mesmas regras de negócio do backend; nada é duplicado.
- Limites (10 tokens ativos, 1 ano de expiração máxima, 60 chamadas/min, aviso 7 dias antes) são padrões
  de mercado e podem ser ajustados no plano.
