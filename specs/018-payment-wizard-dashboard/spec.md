# Feature Specification: Pagamento em wizard sem modais e dashboard com visão geral da conta

**Feature Branch**: `018-payment-wizard-dashboard`
**Created**: 2026-12-13
**Status**: Draft
**Input**: User description: "Melhorias: No pagamento não deve abrir nenhum link como modal; O pagamento deve seguir um formato wizard; Crie os layout usando o agente ux-designer, não aguarda aprovação, já implemente com o react-developer; No dashboard, as estatisticas que aparecem na campanha, deve aparecer estatisticas gerais na página inicial. Deve exibir tb todos os limites, plano atual e uma mensagem de bem vindo"

## Contexto

Hoje, na área de plano e pagamentos (feature 017), as ações abrem modais por cima da página:

- pagar um pedido pendente;
- trocar o cartão;
- trocar de plano;
- editar os dados do pagador.

O checkout já tem etapas, mas o estado delas fica só na memória da página. Voltar no navegador sai do checkout e um recarregamento perde o passo.

O dashboard (página inicial do painel) mostra só três números: campanhas ativas, participantes e participações. Ele não mostra:

- a evolução no tempo, que a página de uma campanha já mostra (feature 015);
- o plano atual;
- os limites do plano;
- uma saudação.

O processo de entrega foi pedido explicitamente:

1. O `ux-designer` cria o layout (spec + mockup) do wizard de pagamento e do novo dashboard.
2. O `react-developer` implementa logo em seguida, sem esperar aprovação do layout.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Assinar ou trocar de plano num wizard em página própria (Priority: P1)

Um organizador escolhe um plano pago, na tabela de preços ou na página do plano. Ele percorre um wizard de página inteira com passos numerados:

1. **Plano**: confirma o plano e vê o valor ou o crédito da troca.
2. **Dados do pagador**: confere ou preenche.
3. **Forma de pagamento**: cartão salvo, novo cartão, PIX ou boleto.
4. **Pagamento**: paga ou acompanha o PIX/boleto.
5. **Conclusão**.

Ele pode voltar a qualquer passo já concluído. Nenhuma parte do fluxo abre modal.

**Why this priority**: o pagamento é o fluxo que gera receita. Modais em cima de modais e a perda do passo ao voltar ou recarregar causam abandono.

**Independent Test**: com uma conta Free, escolher Basic e concluir o pagamento via PIX no Sandbox. Verificar que todas as telas são páginas do wizard, que o botão Voltar do navegador leva ao passo anterior e que recarregar a página mantém o passo atual.

**Acceptance Scenarios**:

1. **Given** um organizador Free, **When** escolhe o plano Basic, **Then** chega a uma página de wizard que mostra os 5 passos com o passo "Plano" ativo, sem nenhum modal.
2. **Given** o organizador no passo "Forma de pagamento", **When** clica em "Voltar" (na página ou no navegador), **Then** volta ao passo "Dados do pagador" com os dados preenchidos preservados.
3. **Given** o organizador no passo "Pagamento" com um PIX gerado, **When** recarrega a página, **Then** continua no passo "Pagamento" vendo o mesmo PIX (não gera nova cobrança).
4. **Given** um passo com dados inválidos, **When** clica em "Continuar", **Then** permanece no passo, com os erros mostrados junto aos campos.
5. **Given** o pagamento confirmado, **When** o sistema detecta a confirmação, **Then** o wizard avança sozinho para "Conclusão" com o novo plano e um atalho para o painel.
6. **Given** um organizador que já tem dados do pagador válidos, **When** entra no wizard, **Then** o passo "Dados do pagador" aparece preenchido para conferência e pode ser confirmado com um clique.

---

### User Story 2 - Toda ação de pagamento abre em página, não em modal (Priority: P1)

Na página do plano, cada ação leva a uma página (ou a um passo do wizard) com URL própria, breadcrumb e botão de voltar para a página do plano. As ações são:

- "Pagar" um pedido pendente;
- "Trocar cartão";
- "Trocar de plano";
- "Editar dados do pagador";
- "Ver PIX/boleto" de um pedido.

**Why this priority**: é o pedido explícito do usuário. Também deixa cada ação com link compartilhável e compatível com o botão Voltar.

**Independent Test**: na página do plano, acionar cada uma das ações listadas e verificar que todas mudam a URL e nenhuma abre camada modal.

**Acceptance Scenarios**:

1. **Given** um pedido pendente na lista de pedidos, **When** o organizador clica em "Pagar", **Then** vai para a página de pagamento daquele pedido (wizard já no passo "Pagamento"), com URL própria.
2. **Given** a página do plano, **When** clica em "Trocar cartão", **Then** abre uma página de troca de cartão com passos (dados do titular/cartão → confirmação). Ao concluir, volta para a página do plano com uma mensagem de sucesso.
3. **Given** a página do plano, **When** clica em "Trocar de plano", **Then** vai para uma página de escolha de plano. Ao escolher um plano pago, entra no wizard do US1. Ao escolher um plano menor, cai num passo de confirmação do downgrade agendado.
4. **Given** qualquer página dessas ações, **When** o organizador usa o botão Voltar do navegador, **Then** retorna à página anterior sem perder dados do servidor.
5. **Given** a ação "Cancelar assinatura", **When** acionada, **Then** a confirmação acontece numa página/passo próprio (sem modal), explicando até quando o plano continua ativo.

---

### User Story 3 - Dashboard com boas-vindas, plano atual e limites (Priority: P2)

Ao entrar no painel, o organizador vê uma mensagem de boas-vindas com o nome dele. Logo abaixo vê um resumo do plano: nome, situação (ativo, pendente, em atraso, cancelado ao fim do período) e próxima renovação. Também vê todos os limites do plano, com o uso atual:

- campanhas;
- marcas;
- time;
- acesso MCP;
- ações sociais do Instagram.

**Why this priority**: o organizador entende o que pode fazer e quando precisa de upgrade sem ir à página do plano. Isso também incentiva a conversão.

**Independent Test**: entrar no painel com uma conta Free que tem 1 campanha. Verificar a saudação com o nome, o plano "Gratuito" e as campanhas em "1 de 1" marcadas como no limite, com um atalho para fazer upgrade.

**Acceptance Scenarios**:

1. **Given** um organizador logado, **When** abre o painel, **Then** vê "Bem-vindo(a), {primeiro nome}" e uma frase curta conforme o estado da conta (sem campanhas → convite para criar a primeira; com campanhas → resumo).
2. **Given** um plano com limite de campanhas, **When** o dashboard carrega, **Then** mostra "usadas X de Y" com barra de progresso. Mostra aviso visual quando o uso chega a 80% e destaque quando chega a 100%.
3. **Given** um plano com recurso ilimitado, **When** o dashboard carrega, **Then** o limite aparece como "Ilimitado" (sem barra).
4. **Given** recursos que são só "incluído / não incluído" (time, MCP, ações sociais), **When** o dashboard carrega, **Then** cada um aparece com indicação clara de disponível ou indisponível. Os indisponíveis têm o nome do plano necessário e um link para a página de planos.
5. **Given** uma assinatura pendente ou em atraso, **When** o dashboard carrega, **Then** aparece um alerta com link para pagar (que abre a página de pagamento do US2, nunca modal).

---

### User Story 4 - Estatísticas gerais de todas as campanhas no dashboard (Priority: P2)

O dashboard mostra, somando todas as campanhas acessíveis ao organizador, as mesmas estatísticas que a página de uma campanha mostra:

- totais: campanhas ativas, participantes, participações/pontos e indicações;
- gráfico de novos participantes por dia, por padrão nos últimos 30 dias;
- desempenho das tarefas agregado por tipo de ação: conclusões, pontos e participantes distintos;
- as campanhas com mais participantes no período, com link para cada uma.

**Why this priority**: dá ao organizador uma visão de conjunto sem abrir campanha por campanha.

**Independent Test**: com uma conta que tem duas campanhas com participantes em dias diferentes, abrir o painel. Verificar que o gráfico diário soma os participantes das duas e que os totais conferem com a soma das páginas de cada campanha.

**Acceptance Scenarios**:

1. **Given** duas campanhas com 10 e 5 participantes, **When** o dashboard carrega, **Then** o total de participantes é 15.
2. **Given** participantes em dias diferentes, **When** o gráfico é exibido, **Then** cada dia do período aparece, com zero nos dias sem cadastros. O gráfico tem uma tabela de dados equivalente para acessibilidade, como na página da campanha.
3. **Given** o seletor de período (7, 30 ou 90 dias), **When** o organizador troca o período, **Then** o gráfico e as listas recalculam para o novo período.
4. **Given** uma conta sem campanhas, **When** o dashboard carrega, **Then** as estatísticas mostram um estado vazio com o botão "Criar primeira campanha".
5. **Given** um membro de time, **When** abre o dashboard, **Then** as estatísticas incluem as campanhas das marcas de times a que ele tem acesso, sem nenhum dado pessoal de participantes.

### Edge Cases

- Pedido pendente que expira ou é pago enquanto o organizador está no passo "Pagamento": o wizard detecta e mostra o resultado (pago → "Conclusão"; expirado → opção de gerar nova cobrança).
- Acesso direto pela URL a um passo posterior sem ter completado os anteriores: o wizard redireciona ao primeiro passo incompleto.
- Acesso à página de pagamento de um pedido de outra conta ou inexistente: mostra "pedido não encontrado" com link para a página do plano.
- Plano inválido ou igual ao atual na URL do wizard: redireciona para a página de escolha de plano com aviso.
- Pagamentos indisponíveis (sem chave configurada): o wizard e as ações mostram que o pagamento está indisponível no momento, e o dashboard continua mostrando plano e limites.
- Uso acima do limite (ex.: depois de um downgrade): o dashboard mostra "X de Y" com X > Y em destaque e uma explicação curta.
- Falha ao carregar as estatísticas: o restante do dashboard (boas-vindas, plano, limites) continua visível, e a seção de estatísticas mostra um erro com "Tentar novamente".
- Campanhas em fusos horários diferentes: os dias do gráfico do dashboard usam um único fuso (ver Assumptions).

## Requirements *(mandatory)*

### Functional Requirements

**Pagamento (wizard e sem modais)**

- **FR-001**: Nenhuma ação do fluxo de plano e pagamento pode abrir modal ou diálogo sobreposto. Isso vale para pagar pedido, ver PIX/boleto, trocar cartão, trocar de plano, editar dados do pagador e cancelar assinatura. Cada uma é uma página ou um passo de wizard com URL própria.
- **FR-002**: A assinatura e a troca de plano devem seguir um wizard com os passos Plano → Dados do pagador → Forma de pagamento → Pagamento → Conclusão. O wizard tem indicador de progresso, número do passo atual e rótulos visíveis.
- **FR-003**: O passo atual do wizard deve estar refletido na URL. O botão Voltar do navegador volta um passo, e recarregar a página mantém o passo e os dados já confirmados no servidor.
- **FR-004**: Cada passo deve validar seus dados antes de permitir avançar. Passos concluídos podem ser revisitados. Dados digitados de cartão (número, CVV) nunca são guardados ao voltar ou recarregar e devem ser digitados novamente.
- **FR-005**: O pagamento de um pedido pendente deve abrir o wizard diretamente no passo "Pagamento" daquele pedido, reutilizando a cobrança existente (sem gerar outra).
- **FR-006**: A troca de cartão deve ser uma página própria com passos (cartão → confirmação). Ao terminar, volta para a página do plano com mensagem de sucesso.
- **FR-007**: A escolha de plano a partir da página do plano deve ser uma página própria. Downgrade e cancelamento terminam num passo de confirmação que explica quando a mudança passa a valer e permite desfazer, como hoje.
- **FR-008**: Todas as páginas do fluxo devem ter breadcrumb ou link de retorno para a página do plano. Elas mantêm as regras atuais de segurança e de privacidade do provedor de pagamento: o nome do provedor nunca aparece e os dados do cartão nunca são gravados.
- **FR-009**: A confirmação do pagamento deve continuar sendo detectada automaticamente no passo "Pagamento" (PIX/boleto/cartão), avançando para "Conclusão".

**Dashboard**

- **FR-010**: O dashboard deve exibir uma mensagem de boas-vindas com o primeiro nome do organizador e um texto contextual (primeira visita sem campanhas vs. conta com campanhas).
- **FR-011**: O dashboard deve exibir o plano atual: nome, situação da assinatura e data da próxima renovação ou do fim do período. Deve ter link para a página do plano e, quando o plano não é o mais alto, um atalho de upgrade.
- **FR-012**: O dashboard deve exibir todos os limites do plano efetivo da conta, com o uso atual:
  - campanhas e marcas, como "usado de máximo" ou "Ilimitado";
  - time, acesso MCP e ações sociais, como disponível ou indisponível, com o plano necessário.
- **FR-013**: Limites em 80% ou mais de uso devem ter aviso visual, e limites atingidos ou ultrapassados devem ter destaque com atalho de upgrade.
- **FR-014**: O dashboard deve exibir estatísticas gerais agregadas de todas as campanhas acessíveis ao organizador (próprias e de times):
  - campanhas ativas;
  - total de participantes;
  - total de participações/pontos;
  - indicações;
  - novos participantes por dia no período;
  - desempenho por tipo de tarefa (conclusões, pontos, participantes distintos);
  - ranking das campanhas com mais participantes no período.
- **FR-015**: O período das estatísticas deve ser selecionável entre 7, 30 e 90 dias, com padrão de 30 dias.
- **FR-016**: As estatísticas gerais seguem as mesmas regras de contagem da página da campanha: participantes desqualificados e conclusões pendentes ou rejeitadas ficam de fora. Elas não expõem nenhum dado pessoal de participante.
- **FR-017**: Assinatura pendente ou em atraso deve gerar um alerta no dashboard com link para a página de pagamento do pedido.
- **FR-018**: As novas informações do dashboard devem estar disponíveis também via MCP, seguindo a regra de que todo novo endpoint de organizador tem sua ferramenta.
- **FR-019**: Todos os textos novos devem existir em pt, en e es.

**Processo**

- **FR-020**: O layout do wizard de pagamento, das páginas de ação e do novo dashboard deve ser produzido pelo `ux-designer` (spec + mockup em `docs/design/`). A implementação no frontend é feita pelo `react-developer` logo após, sem etapa de aprovação do layout.

### Key Entities

- **Passo do wizard de pagamento**: posição no fluxo (plano, pagador, forma, pagamento, conclusão), estado (concluído, atual, futuro) e o pedido associado quando já existe.
- **Visão geral da conta (dashboard)**: saudação, plano efetivo e situação da assinatura, lista de limites (tipo, usado, máximo ou disponível, plano necessário) e estatísticas agregadas do período (totais, série diária, desempenho por tipo de tarefa, ranking de campanhas).

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: 0 modais em todo o fluxo de plano e pagamento, verificado percorrendo cada ação da página do plano e do checkout.
- **SC-002**: Em 100% dos passos do wizard, o botão Voltar do navegador leva ao passo anterior e o recarregamento mantém o passo atual.
- **SC-003**: Um organizador consegue assinar um plano pago via PIX em até 5 passos e menos de 3 minutos (excluído o tempo do banco).
- **SC-004**: O organizador identifica o plano atual e quanto resta de cada limite em até 5 segundos após abrir o painel, sem navegar para outra página.
- **SC-005**: Os totais do dashboard batem 100% com a soma das estatísticas das páginas individuais das campanhas no mesmo período.
- **SC-006**: O dashboard completo aparece em até 2 segundos para uma conta com até 50 campanhas.

## Assumptions

- "Nenhum link como modal" vale para todo o fluxo de plano e pagamento, inclusive edição do pagador, troca de cartão e cancelamento. Avisos curtos (toasts) continuam permitidos. As demais áreas do painel ficam fora do escopo.
- O wizard substitui o checkout atual e as modais da página do plano. As regras de cobrança, os códigos de erro e a lógica do provedor (feature 017) não mudam.
- O gráfico diário do dashboard usa o fuso horário do navegador do organizador para agrupar os dias, já que as campanhas podem ter fusos diferentes. As páginas de cada campanha continuam usando o fuso da campanha.
- "Estatísticas gerais" é a agregação das estatísticas já mostradas na página da campanha (feature 015). O desempenho das tarefas é agregado por tipo de ação, porque tarefas de campanhas diferentes não são comparáveis individualmente.
- Os limites exibidos são os do plano do próprio organizador, ou seja, do dono da conta logada. Os limites das campanhas de times em que ele é membro seguem o plano do dono da marca e não aparecem como limites dele.
- Visualizações de página (views) só entram nos totais se já forem contadas hoje. Não haverá nova coleta de dados.
- A mensagem de boas-vindas usa o nome do cadastro e, sem nome, uma saudação neutra.
