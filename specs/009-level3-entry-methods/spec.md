# Feature Specification: Métodos de pontuar do nível 3 (fluxo próprio)

**Feature Branch**: `009-level3-entry-methods`
**Created**: 2026-12-06
**Status**: Draft
**Input**: User description: "implemente os métodos de pontuar do nível 3"

## Clarifications

### Session 2026-12-06

- Q: Quando entram os pontos de "Enviar arquivo" e "Compra manual"? → A: **Só na aprovação** do
  organizador (opção recomendada, adotada ao seguir para o plano sem resposta).
- Q: O ponto fixo por indicação (1 ponto, sem tarefa) continua? → A: **Não.** A indicação só pontua
  quando a campanha tem a tarefa "Indicar amigos", com os pontos definidos nela (opção recomendada,
  adotada ao seguir para o plano sem resposta).

## Contexto

Desde a feature 008, 41 das 49 ações do catálogo estão disponíveis (níveis 1 e 2). As 8 restantes
aparecem com o selo "Em breve". O mapa de complexidade (`docs/METODOS_DE_PONTUAR.pt-BR.md`) define
o **nível 3** como "fluxo próprio, ainda sem integração": ações que dependem de moderação do
organizador ou de uma regra nova de pontos, mas não de serviços de terceiros.

Esta feature libera as **6 ações do nível 3**:

| Valor | Ação | Mecanismo |
|---|---|---|
| 3 | Indicar amigos | Pontos por indicação confirmada (amigo que se inscreve pelo link do participante) |
| 4 | Assinar a newsletter | Consentimento explícito do participante e lista exportável para o organizador |
| 5 | Enviar arquivo | Envio de arquivo com moderação do organizador |
| 16 | Compra manual | Envio do comprovante de compra com moderação do organizador |
| 46 | Pesquisa | Formulário com várias perguntas (texto, escolha única, múltipla escolha) |
| 47 | Bônus de fidelidade | Pontos para quem participou de campanhas anteriores do mesmo organizador |

O nível 4 (Shopify, WooCommerce e verificação real de redes sociais) continua "Em breve". Com esta
feature, o catálogo passa a **47 ações disponíveis**.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Participante ganha pontos indicando amigos (Priority: P1)

O organizador adiciona a tarefa "Indicar amigos", define os pontos por indicação e, se quiser, um
limite de indicações que pontuam. Na página pública, o participante inscrito vê o seu link de
indicação, com os botões Copiar e Compartilhar, e quantas indicações já foram confirmadas. Cada
amigo que se inscreve pelo link credita os pontos ao participante.

**Why this priority**: indicação é o motor viral da plataforma. A base (link `?ref=` e registro da
indicação) já existe; falta transformá-la numa tarefa configurável com pontos visíveis.

**Independent Test**: criar uma campanha com "Indicar amigos" valendo 3 pontos e limite 2, inscrever
um participante, inscrever três amigos pelo link dele e conferir que ele ganhou 6 pontos e que o
cartão mostra "2 de 2 indicações".

**Acceptance Scenarios**:

1. **Given** uma campanha publicada com "Indicar amigos" (3 pontos), **When** um amigo se inscreve
   pelo link do participante, **Then** o participante ganha 3 pontos e o contador do cartão sobe.
2. **Given** o limite de 2 indicações atingido, **When** um terceiro amigo se inscreve pelo link,
   **Then** a inscrição do amigo funciona normalmente, mas o participante não ganha mais pontos e o
   cartão mostra "Limite atingido".
3. **Given** um participante que tenta usar o próprio link com o mesmo e-mail, **When** ele se
   inscreve de novo, **Then** nenhuma indicação é registrada.
4. **Given** a tarefa bloqueada para o participante (obrigatória pendente ou "Liberar após N
   pontos"), **When** um amigo se inscreve pelo link dele, **Then** a indicação fica registrada mas
   não pontua (sem crédito retroativo), e o cartão explica que as indicações pontuam depois que a
   tarefa for liberada.

---

### User Story 2 - Participante envia arquivo ou comprovante e o organizador modera (Priority: P1)

O organizador adiciona "Enviar arquivo" (por exemplo, "Envie uma foto com o produto") ou "Compra
manual" (comprovante de compra, com número do pedido opcional). O participante envia o arquivo pelo
cartão. O envio fica **Em análise**. O organizador vê os envios na tela de participantes, abre o
arquivo e **aprova** ou **recusa** (com motivo opcional). Os pontos entram **só na aprovação**.

**Why this priority**: são as duas ações de moderação do nível 3 e compartilham o mesmo fluxo
(envio → análise → decisão). Concursos de foto e comprovação de compra são casos de uso comuns de
campanhas virais.

**Independent Test**: criar uma campanha com "Enviar arquivo" (5 pontos), enviar uma imagem como
participante, ver o cartão "Em análise", aprovar como organizador e conferir os pontos e o cartão
"Concluída". Repetir recusando, com motivo, e conferir que o participante vê o motivo e pode enviar
de novo.

**Acceptance Scenarios**:

1. **Given** a tarefa "Enviar arquivo", **When** o participante envia um JPG de 2 MB, **Then** o
   cartão mostra "Em análise" e o envio aparece para o organizador.
2. **Given** um arquivo de tipo não aceito ou acima do limite, **When** o participante tenta
   enviar, **Then** o envio é recusado com a mensagem do motivo (tipo ou tamanho), sem gravar nada.
3. **Given** um envio em análise, **When** o organizador aprova, **Then** o participante passa a ter
   os pontos da tarefa e o cartão mostra "Concluída".
4. **Given** um envio em análise, **When** o organizador recusa com o motivo "Foto ilegível",
   **Then** o cartão do participante mostra "Recusado: Foto ilegível" e permite um novo envio.
5. **Given** a tarefa "Compra manual", **When** o participante envia o comprovante e o número do
   pedido, **Then** o organizador vê os dois na moderação.
6. **Given** um envio em análise, **When** o participante volta à página, **Then** ele não consegue
   enviar outro arquivo para a mesma tarefa enquanto a análise não terminar.
7. **Given** um arquivo enviado por um participante, **When** qualquer pessoa sem acesso ao painel
   tenta descobrir ou abrir o arquivo, **Then** ela não consegue listar os envios, e o endereço do
   arquivo não é exibido na página pública.

---

### User Story 3 - Participante responde a uma pesquisa (Priority: P2)

O organizador adiciona "Pesquisa" e monta até 10 perguntas. Cada pergunta é de texto livre, escolha
única ou múltipla escolha (com 2 a 10 opções) e pode ser obrigatória ou não. O participante responde
no próprio cartão e ganha os pontos ao enviar. O organizador vê as respostas no modal "Respostas" da
tela de participantes.

**Why this priority**: amplia a "Pergunta bônus" do nível 2 para coleta de dados estruturada, sem
moderação nem integração.

**Independent Test**: criar uma pesquisa com uma pergunta de texto obrigatória, uma de escolha única
e uma de múltipla escolha, responder como participante e conferir os pontos e as respostas no modal.

**Acceptance Scenarios**:

1. **Given** uma pesquisa com 3 perguntas, **When** o participante responde todas as obrigatórias e
   envia, **Then** ganha os pontos e o cartão mostra "Concluída".
2. **Given** uma pergunta obrigatória sem resposta, **When** o participante envia, **Then** o erro
   aparece junto da pergunta e nenhum ponto é creditado.
3. **Given** uma pergunta de escolha única, **When** o participante tenta enviar uma opção que não
   existe (alterando a requisição), **Then** o servidor recusa o envio.
4. **Given** uma pesquisa respondida, **When** o organizador abre "Respostas" do participante,
   **Then** vê cada pergunta com a resposta, como texto puro.
5. **Given** uma pesquisa sem perguntas ou com escolha sem opções, **When** o organizador tenta
   salvar, **Then** o erro aparece no campo.

---

### User Story 4 - Participante assina a newsletter com consentimento (Priority: P2)

O organizador adiciona "Assinar a newsletter" e escreve o texto de consentimento (por exemplo,
"Quero receber novidades da Loja X por e-mail"). O participante marca a caixa de consentimento e
confirma. O organizador exporta a lista de quem consentiu (nome, e-mail, data e texto aceito) em
CSV, na tela de participantes.

**Why this priority**: gera valor direto ao organizador (lista de contatos com consentimento), sem
integração. A integração com serviços de e-mail marketing fica para o nível 4.

**Independent Test**: criar a tarefa, assinar como dois participantes, exportar o CSV e conferir as
duas linhas com o texto de consentimento.

**Acceptance Scenarios**:

1. **Given** a tarefa "Assinar a newsletter", **When** o participante confirma sem marcar a caixa,
   **Then** o erro aparece e nenhum ponto é creditado.
2. **Given** a caixa marcada, **When** o participante confirma, **Then** ganha os pontos e o
   consentimento fica registrado com a data e o texto exibido naquele momento.
3. **Given** uma campanha com inscritos na newsletter, **When** o organizador exporta, **Then** o
   CSV traz uma linha por participante que consentiu, com nome, e-mail, data e texto aceito.
4. **Given** um participante inscrito sem e-mail (campanha que não pede e-mail), **When** ele vê a
   tarefa, **Then** a tarefa não pode ser cumprida e o cartão explica que é preciso e-mail.

---

### User Story 5 - Participante recorrente ganha bônus de fidelidade (Priority: P3)

O organizador adiciona "Bônus de fidelidade" e define o mínimo de campanhas anteriores (padrão 1).
O participante clica em "Resgatar bônus". Se o e-mail dele aparece em pelo menos esse número de
outras campanhas do mesmo organizador, ganha os pontos; senão, vê a mensagem de que o bônus é para
quem já participou antes.

**Why this priority**: recompensa a base fiel, mas depende de o organizador ter histórico de
campanhas; tem menos impacto que as demais.

**Independent Test**: com um organizador que tem a campanha A encerrada, criar a campanha B com o
bônus, inscrever em B um participante que já estava em A e outro novo, e conferir que só o primeiro
ganha os pontos.

**Acceptance Scenarios**:

1. **Given** um participante cujo e-mail está em uma campanha anterior do mesmo organizador,
   **When** ele resgata o bônus (mínimo 1), **Then** ganha os pontos.
2. **Given** um participante novo, **When** ele resgata, **Then** recebe a recusa "Bônus para quem
   já participou antes" e nenhum ponto.
3. **Given** um participante que esteve só em campanhas de **outro** organizador, **When** ele
   resgata, **Then** é recusado.
4. **Given** qualquer resposta ao resgate, **When** o participante a lê, **Then** ela não revela
   quais campanhas nem quantas foram encontradas.

---

### User Story 6 - Organizador configura as ações do nível 3 no construtor (Priority: P1)

No modal "Escolher ação", as 6 ações deixam de ter o selo "Em breve". Cada uma abre os campos
próprios no passo "Métodos de pontuar", com validação junto do campo e resumo na tarefa recolhida.
O preview mostra o cartão correspondente, inerte.

**Why this priority**: sem a configuração, nenhuma das outras histórias é usável.

**Independent Test**: no construtor, adicionar as 6 ações, preencher os campos, salvar, recarregar e
conferir que tudo voltou como salvo; o modal "Escolher ação" mostra 47 disponíveis e 2 "Em breve".

**Acceptance Scenarios**:

1. **Given** o modal "Escolher ação", **When** o organizador procura "Pesquisa", **Then** a ação
   aparece disponível e, ao escolhê-la, o editor de perguntas é exibido.
2. **Given** um campo obrigatório vazio (texto de consentimento, pergunta da pesquisa), **When** o
   organizador tenta avançar, **Then** o erro aparece no campo.
3. **Given** a tela de participantes, **When** há envios em análise, **Then** o organizador vê
   quantos estão pendentes e consegue filtrar por eles.

---

### Edge Cases

- **Tarefa removida com envios pendentes**: os envios pendentes deixam de aparecer na moderação e não
  pontuam; pontos já creditados são mantidos (regra existente).
- **Campanha encerrada com envios em análise**: o organizador ainda pode aprovar ou recusar depois
  do término, para não prejudicar quem enviou dentro do prazo.
- **Indicação de quem já estava inscrito**: um e-mail já inscrito na campanha não gera indicação.
- **Indicação em campanha sem tarefa "Indicar amigos"**: a indicação continua registrada (quem
  indicou quem), mas não dá pontos. O ponto fixo que existia deixa de ser creditado.
- **Duas tarefas "Indicar amigos" na mesma campanha**: o construtor permite só uma.
- **Indicação obrigatória**: "Indicar amigos" não pode ser marcada como obrigatória (travaria as
  demais tarefas até um amigo se inscrever).
- **Tarefa diária**: "Indicar amigos" e "Bônus de fidelidade" não podem ser diárias (a opção fica
  desabilitada); "Enviar arquivo", "Compra manual", "Pesquisa" e "Newsletter" seguem a regra
  existente (newsletter e fidelidade, uma vez só).
- **Arquivo malicioso**: o tipo é conferido pelo conteúdo do arquivo, não pela extensão; arquivos
  fora dos tipos aceitos são recusados.
- **Pesquisa alterada depois de respostas**: mudar perguntas vale para novas respostas; as antigas
  continuam visíveis com o texto da pergunta da época.
- **Texto de consentimento alterado**: o consentimento de cada participante guarda o texto que ele
  aceitou.
- **Força bruta e abuso**: o limite de requisições por IP já existente vale também para envios e
  resgates; envios de arquivo têm limite próprio mais baixo.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: As 6 ações do nível 3 (3, 4, 5, 16, 46, 47) MUST ficar disponíveis no construtor e
  aceitas pelo servidor. As 2 do nível 4 (14, 15) continuam "Em breve".
- **FR-002**: Indicar amigos MUST creditar os pontos da tarefa ao participante a cada indicação
  confirmada (amigo novo inscrito pelo link, com e-mail diferente do de quem indicou), com a tarefa liberada
  para quem indicou no momento da inscrição do amigo,
  respeitando o limite opcional de indicações configurado pelo organizador.
- **FR-003**: O cartão de Indicar amigos MUST mostrar o link de indicação do participante, as ações
  Copiar e Compartilhar e o número de indicações confirmadas (e o limite, se houver).
- **FR-004**: Enviar arquivo e Compra manual MUST aceitar imagens (JPG, PNG, WEBP, GIF) e PDF de até
  10 MB, com o tipo conferido pelo conteúdo. Compra manual aceita também um número de pedido
  opcional (até 100 caracteres).
- **FR-005**: Os envios MUST passar por moderação: estado Em análise, Aprovado ou Recusado (com motivo
  opcional de até 300 caracteres). Um participante tem no máximo um envio em análise por tarefa e
  pode enviar de novo após uma recusa.
- **FR-006**: Os arquivos enviados MUST ser acessíveis só ao organizador da campanha pelo painel;
  nunca são listados nem expostos na página pública, no widget ou no GraphQL público.
- **FR-007**: O organizador MUST moderar os envios na tela de participantes da campanha: ver o
  arquivo, o número do pedido, a data, aprovar ou recusar, e filtrar os pendentes.
- **FR-008**: Pesquisa MUST permitir de 1 a 10 perguntas, cada uma de texto livre (até 300
  caracteres), escolha única ou múltipla escolha (2 a 10 opções de até 100 caracteres), marcadas como
  obrigatórias ou não. O servidor confere as obrigatórias e que as opções escolhidas existem.
- **FR-009**: Assinar a newsletter MUST exigir o texto de consentimento (até 300 caracteres) no
  construtor e a marcação explícita da caixa pelo participante; o registro guarda data e texto
  aceito. Exige que o participante tenha e-mail.
- **FR-010**: O organizador MUST exportar em CSV a lista de quem assinou a newsletter (nome, e-mail,
  data e texto aceito).
- **FR-011**: Bônus de fidelidade MUST creditar os pontos quando o e-mail do participante aparece em
  pelo menos N outras campanhas do mesmo organizador (N de 1 a 10, padrão 1), sem revelar quais.
- **FR-012**: As respostas da Pesquisa MUST aparecer no modal "Respostas" da tela de participantes,
  como texto puro, junto das respostas do nível 2.
- **FR-013**: Todas as regras de cumprimento existentes MUST valer para as ações novas (campanha
  aberta, obrigatória primeiro, liberar após N pontos, única ou diária no fuso da campanha), com as
  exceções desta spec (indicação e fidelidade nunca diárias; pontos de envio conforme a moderação).
- **FR-014**: Cada ação MUST ter código de recusa próprio e mensagem clara ao participante (por
  exemplo: arquivo de tipo inválido, arquivo grande demais, envio já em análise, pesquisa
  incompleta, consentimento não marcado, sem e-mail, bônus não elegível).
- **FR-015**: A página pública e o preview MUST mostrar os cartões novos (link de indicação,
  envio de arquivo com estado da análise, formulário da pesquisa, caixa de consentimento, resgate do
  bônus), acessíveis por teclado e leitor de tela.
- **FR-016**: Os textos novos MUST existir em pt, en e es.
- **FR-017**: A documentação de métodos de pontuar MUST ser atualizada (mapa, catálogo, campos,
  regras, moderação e exportação).

### Key Entities

- **Método de pontuar (tarefa)**: ganha os campos próprios do nível 3: limite de indicações, texto de
  consentimento, mínimo de campanhas anteriores e as perguntas da pesquisa (com opções).
- **Pergunta da pesquisa**: texto, tipo (texto, escolha única, múltipla), obrigatória, ordem e
  opções.
- **Cumprimento**: ganha o estado de moderação (em análise, aprovado, recusado), o motivo da recusa,
  o arquivo enviado e o número do pedido; guarda as respostas da pesquisa e o texto de consentimento
  aceito.
- **Indicação**: liga quem indicou e quem foi indicado na campanha; passa a registrar se pontuou e
  por qual tarefa.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: O catálogo passa de 41 para 47 ações disponíveis; só as 2 do nível 4 ficam "Em breve".
- **SC-002**: O organizador configura qualquer ação do nível 3 em menos de 2 minutos (a pesquisa com
  3 perguntas incluída).
- **SC-003**: O organizador modera um envio (abrir, decidir) em menos de 30 segundos.
- **SC-004**: 100% dos envios recusados ou em análise não somam pontos ao participante, e 100% dos
  arquivos ficam inacessíveis fora do painel do organizador.
- **SC-005**: 100% das indicações acima do limite, de e-mail repetido ou de autoindicação não geram
  pontos.
- **SC-006**: 0 violações de acessibilidade A/AA na página pública com as ações novas, no modal
  "Escolher ação" e na moderação, a 375 e a 1280 px.
- **SC-007**: As 41 ações já disponíveis continuam funcionando sem mudança (0 regressões).

## Assumptions

- Não há integração com serviços externos: newsletter é só a lista exportável; compra manual é só o
  comprovante moderado. Integrações ficam no nível 4.
- Os arquivos usam o mesmo armazenamento de arquivos já usado pelas imagens das campanhas (feature
  007), numa área separada e sem listagem pública.
- O limite de 10 MB e os tipos aceitos (imagens e PDF) atendem fotos e comprovantes; vídeo fica fora.
- Os arquivos ficam guardados enquanto a campanha existir; não há rotina de expiração nesta versão.
- O "Bônus de fidelidade" considera participação pelo e-mail normalizado, em qualquer campanha
  anterior do organizador (publicada), independentemente de ter pontuado.
- A moderação acontece na tela de participantes já existente (decisão da feature 008 de concentrar
  ali o que o organizador vê de cada participante).
- Não existe hoje fluxo de verificação de e-mail do participante (só a opção na campanha). Por isso,
  indicação e fidelidade usam o e-mail informado na inscrição, sem exigir verificação. Quando a
  verificação existir, a regra pode passar a exigi-la.
- A tabela legada `submissions` (envios de concurso com votos) não é usada por esta feature: os
  envios de arquivo e de comprovante são cumprimentos de tarefa.
- O seed de desenvolvimento antigo criou tarefas do tipo 3 sem configuração; elas passam a funcionar
  como "Indicar amigos" sem limite.
