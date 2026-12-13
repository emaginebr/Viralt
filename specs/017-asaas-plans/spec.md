# Feature Specification: Planos pagos com assinatura e tabela de preços

**Feature Branch**: `017-asaas-plans`
**Created**: 2026-12-12
**Status**: Draft
**Input**: User description: "Implemente o pagamento com o asaas: usando a skill /pagamento-asaas; crie
uma tabela de preços na página principal; use o agente ux-designer para criar o layout; não precisa de
aprovação, depois implemente com o agente react-developer. Planos: Gratuito R$ 0,00 (1 campanha, 1
marca, sem time — apenas um usuário, redes sociais limitadas, sem MCP, logomarca da Viralt); Basic
R$ 49,90 (10 campanhas, 3 marcas, time ilimitado, redes sociais ilimitadas, sem MCP, sem logomarca da
Viralt); Business R$ 99,90 (campanhas ilimitadas, 10 marcas, time ilimitado, pode criar um time
ilimitado, redes sociais limitadas, com MCP, sem logomarca da Viralt); Business R$ 199,90 (campanhas
ilimitadas, marcas ilimitadas, time ilimitado, pode criar um time ilimitado, redes sociais limitadas,
com MCP, sem logomarca da Viralt)."

## Contexto

Hoje o Viralt é gratuito e sem limites por conta além do teto técnico de 10 marcas (feature 014). Toda
conta pode criar campanhas e marcas, montar um time (feature 016), usar todas as redes sociais nas
tarefas, usar o servidor MCP com tokens de acesso (feature 013), e as páginas públicas não mostram a
marca Viralt de forma obrigatória. Esta feature cria planos com limites e uma assinatura mensal paga
dentro do próprio site (PIX, boleto ou cartão de crédito, sem sair do Viralt), e mostra a tabela de
preços na página principal.

## Clarifications

### Session 2026-12-12

- Q: Nome do plano de R$ 199,90 e redes dos planos Business? → A: o plano de R$ 199,90 se chama
  **Enterprise**; Business e Enterprise têm redes sociais **ilimitadas** (o "limitadas" era erro).
- Q: O que são "Redes Sociais Limitadas" no Gratuito? → A: só o nível mais básico de cada rede, o
  **visitar**. As redes com uma única ação (visitar página/perfil/link: Facebook, YouTube, TikTok, X,
  LinkedIn etc.) ficam disponíveis; no Instagram só "Visitar perfil"; seguir, curtir, comentar,
  marcar amigos, compartilhar e publicar exigem plano pago. Tarefas que não são de rede social
  (pergunta, código secreto, newsletter, indicação, upload, pesquisa etc.) não mudam.
- Q: Plano das contas existentes no lançamento? → A: todas começam no **Gratuito**; nada é apagado nem
  despublicado, só fica bloqueado criar acima do limite.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Ver os planos na página principal (Priority: P1)

Um visitante (ou organizador) abre a página principal do Viralt e vê uma tabela de preços com os
planos, o preço mensal de cada um e o que cada plano inclui, e escolhe um plano.

**Why this priority**: é a vitrine da monetização; sem ela ninguém conhece nem escolhe um plano.

**Independent Test**: abrir a página principal sem estar logado; a tabela mostra os planos com preço e
itens; o botão do plano gratuito leva ao cadastro e o de um plano pago leva ao cadastro/login e depois
à contratação daquele plano.

**Acceptance Scenarios**:

1. **Given** um visitante na página principal, **When** rola até "Planos", **Then** vê os planos lado
   a lado (empilhados no celular) com nome, preço mensal em reais, itens incluídos e não incluídos, e o
   plano recomendado em destaque.
2. **Given** um visitante sem conta, **When** escolhe um plano pago, **Then** cria a conta (ou entra) e
   chega direto à contratação do plano escolhido.
3. **Given** um organizador logado, **When** abre a tabela, **Then** vê qual é o seu plano atual.

---

### User Story 2 - Assinar um plano pago (Priority: P1)

O organizador escolhe um plano pago e paga a assinatura mensal no próprio site com PIX, boleto ou
cartão de crédito. Quando o pagamento é confirmado, a conta passa para o plano contratado.

**Why this priority**: é a receita; sem pagamento não há plano pago.

**Independent Test**: um organizador no plano Gratuito contrata o Basic com cartão de crédito; após a
confirmação a conta mostra "Basic" e já consegue criar a 2ª marca; repetir com PIX (QR Code e copia e
cola na tela) e boleto (linha digitável e PDF).

**Acceptance Scenarios**:

1. **Given** um organizador no Gratuito, **When** escolhe o Basic e paga com cartão aprovado, **Then**
   a conta passa para o Basic na hora e os limites do Basic valem imediatamente.
2. **Given** pagamento por PIX ou boleto, **When** o organizador gera a cobrança, **Then** vê o QR Code
   / copia e cola ou a linha digitável / PDF no próprio site e a tela acompanha a situação até a
   confirmação; o plano só muda depois que o pagamento é confirmado.
3. **Given** um pagamento recusado ou vencido, **When** a situação é atualizada, **Then** o plano não
   muda e o organizador vê uma mensagem clara com a opção de tentar de novo.
4. **Given** um organizador que marcou "Salvar este cartão", **When** a renovação mensal vence,
   **Then** o cartão salvo é cobrado automaticamente; sem cartão salvo ele recebe a cobrança do mês
   (PIX/boleto) por e-mail do Viralt.
5. **Given** um organizador com assinatura ativa, **When** troca para um plano mais caro, **Then** paga
   só a diferença proporcional do período e o plano novo vale logo após a confirmação; **When** troca
   para um plano mais barato ou cancela, **Then** o plano atual continua até o fim do período pago.

---

### User Story 3 - Limites do plano no uso do sistema (Priority: P1)

Cada conta tem os limites do seu plano: campanhas, marcas, time, redes sociais nas tarefas, acesso ao
MCP e a marca Viralt nas páginas públicas. Ao bater num limite, o organizador vê o motivo e o convite
para fazer upgrade.

**Why this priority**: sem limites os planos pagos não têm valor.

**Independent Test**: uma conta no Gratuito cria 1 campanha e 1 marca; a 2ª é recusada com mensagem e
link para os planos; não consegue convidar para o time nem criar token de acesso ao MCP; a página
pública das suas campanhas mostra a marca Viralt. Após assinar o Business, tudo isso fica liberado
conforme o plano.

**Acceptance Scenarios**:

1. **Given** uma conta no Gratuito com 1 campanha, **When** tenta criar ou duplicar outra, **Then** é
   recusada com a explicação do limite e o link para os planos.
2. **Given** uma conta no Gratuito ou Basic, **When** tenta criar um token de acesso ao MCP ou usar um
   token existente, **Then** é recusada com a explicação de que o MCP é do plano Business.
3. **Given** uma conta no Gratuito, **When** tenta convidar alguém para o time, **Then** é recusada; a
   tela do time mostra o convite para fazer upgrade.
4. **Given** uma campanha de uma conta no Gratuito, **When** um participante abre a página pública ou o
   widget, **Then** vê a marca Viralt ("Feito com Viralt") de forma visível; em planos pagos ela não
   aparece.
5. **Given** uma conta no Gratuito, **When** cria uma tarefa de rede social fora das permitidas no
   plano, **Then** é recusada com a explicação; no Gratuito só as ações de "visitar" de cada rede são
   permitidas (no Instagram, só "Visitar perfil").

---

### User Story 4 - Gerenciar a assinatura e o histórico (Priority: P2)

O organizador vê o plano atual, a próxima cobrança, o cartão salvo (bandeira e final), o histórico de
pagamentos, e pode trocar de plano, trocar o cartão ou cancelar.

**Why this priority**: necessário para a vida da assinatura, mas o essencial (assinar e limitar) vem
antes.

**Independent Test**: com assinatura ativa, abrir "Plano e pagamentos": ver plano, próxima cobrança,
cartão, histórico; cancelar e ver que o plano vale até a data do fim do período.

**Acceptance Scenarios**:

1. **Given** uma assinatura ativa, **When** o organizador abre "Plano e pagamentos", **Then** vê plano,
   valor, data da próxima cobrança, forma de pagamento, cartão salvo (só bandeira e final) e o
   histórico com situação de cada pagamento.
2. **Given** a renovação não paga, **When** passa o prazo de tolerância, **Then** a conta volta aos
   limites do Gratuito (nada é apagado) e o organizador recebe aviso por e-mail antes e depois.
3. **Given** um membro de time, **When** abre a área de plano, **Then** vê só o plano do dono, sem
   botões de pagamento.

### Edge Cases

- Conta que passa para um plano menor (downgrade, cancelamento ou inadimplência) com mais campanhas,
  marcas ou membros que o novo limite: nada é apagado nem despublicado; só fica bloqueado criar novos
  itens acima do limite até ficar abaixo dele ou fazer upgrade.
- Time numa conta que volta ao Gratuito: os membros perdem o acesso às marcas do dono enquanto o dono
  estiver no Gratuito; os vínculos e permissões ficam guardados e voltam com o upgrade.
- Marca Viralt e MCP mudam junto com o plano, sem ação do organizador.
- Clique duplo em "Pagar" não gera duas cobranças; uma cobrança pendente é reaproveitada.
- Pagamento confirmado depois que o organizador fechou a tela: o plano muda do mesmo jeito.
- Conta com e-mail não confirmado não contrata plano (regra da feature 016).
- Valor da cobrança diferente do preço do plano no momento da confirmação: não libera e fica para
  revisão.
- Limites contam só o que é do dono (campanhas e marcas da conta); campanhas criadas por membros contam
  para o dono da marca.
- Contas que já existem no lançamento começam no Gratuito; as que passam dos limites mantêm tudo (nada
  é apagado nem despublicado) e só ficam bloqueadas para criar acima do limite. Tarefas de rede social
  já criadas fora do nível "visitar" continuam funcionando; só não se cria nem altera para tipo
  bloqueado.
- Ao voltar ao Gratuito, campanhas existentes com tarefas de rede social bloqueadas continuam como estão.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: A página principal MUST mostrar a tabela de preços com os planos, preço mensal em reais,
  itens incluídos e não incluídos, destaque para o plano recomendado e botão de escolha por plano.
- **FR-002**: O sistema MUST ter os planos e limites abaixo (valores por conta do dono):

  | Item | Gratuito | Basic | Business | Enterprise |
  |---|---|---|---|---|
  | Preço mensal | R$ 0,00 | R$ 49,90 | R$ 99,90 | R$ 199,90 |
  | Campanhas | 1 | 10 | ilimitadas | ilimitadas |
  | Marcas | 1 | 3 | 10 | ilimitadas |
  | Time | não (só o dono) | ilimitado | ilimitado | ilimitado |
  | Redes sociais nas tarefas | só "visitar" | todas | todas | todas |
  | MCP (tokens de acesso) | não | não | sim | sim |
  | Marca Viralt nas páginas públicas | sim | não | não | não |

- **FR-003**: Os planos, preços e limites MUST ficar em um único lugar do sistema (catálogo de planos),
  de onde saem a tabela de preços, as verificações de limite e a cobrança.
- **FR-004**: Toda conta MUST ter um plano; sem assinatura paga ativa, o plano é o Gratuito.
- **FR-005**: O organizador MUST poder assinar um plano pago com cobrança mensal recorrente, pagando por
  PIX (QR Code e copia e cola), boleto (linha digitável e PDF) ou cartão de crédito, tudo no próprio
  site, sem abrir página de terceiros; cartão de débito não é oferecido.
- **FR-006**: O plano pago MUST ser liberado só depois que o pagamento for confirmado e conferido no
  provedor (situação e valor); nunca pelo retorno do navegador.
- **FR-007**: Dados de cartão (número, validade, código) MUST NOT ser guardados nem registrados; com o
  consentimento "Salvar este cartão", guarda-se só a referência cifrada do provedor, a bandeira e o
  final, para as renovações.
- **FR-008**: O nome do provedor de pagamento MUST NOT aparecer para o usuário (telas, e-mails,
  mensagens de erro, endereços); e-mails de cobrança são do Viralt, em português.
- **FR-009**: Upgrade MUST cobrar a diferença proporcional ao período restante e valer após a
  confirmação; downgrade e cancelamento MUST valer no fim do período pago, sem cobrança imediata.
- **FR-010**: Renovação não paga MUST ter um prazo de tolerância (padrão 7 dias) com avisos por e-mail;
  depois a conta passa para os limites do Gratuito sem apagar dados.
- **FR-011**: Ao criar ou duplicar campanha, criar marca, convidar para o time ou aceitar convite num
  time cujo dono já está no limite, o sistema MUST recusar acima do limite do plano do dono com um
  código de erro específico, mensagem clara e indicação do plano que libera.
- **FR-012**: Contas fora dos planos com MCP MUST NOT criar tokens de acesso, e os tokens existentes
  MUST ser recusados (com mensagem clara) enquanto a conta não tiver um plano com MCP; voltam a
  funcionar no upgrade se ainda forem válidos.
- **FR-013**: Páginas públicas, widget e e-mails para participantes de campanhas de contas no Gratuito
  MUST mostrar a marca Viralt de forma visível; nos planos pagos ela MUST NOT aparecer de forma
  obrigatória.
- **FR-014**: Contas no Gratuito MUST NOT convidar membros; membros de um dono que volta ao Gratuito
  perdem o acesso às marcas dele enquanto durar o Gratuito, sem perder o vínculo.
- **FR-015**: Só o dono da conta MUST poder contratar, trocar, cancelar e ver dados de pagamento;
  membros de time veem apenas o nome do plano do dono.
- **FR-016**: O organizador MUST ver "Plano e pagamentos" com plano atual, próxima cobrança, cartão
  salvo (bandeira e final), histórico de pagamentos e ações de trocar plano, trocar cartão e cancelar.
- **FR-017**: O webhook de pagamentos MUST ser autenticado, idempotente e conferir cada evento no
  provedor; uma rotina periódica MUST conciliar cobranças pendentes e renovações.
- **FR-018**: A contratação MUST exigir e-mail confirmado e os dados de cobrança exigidos (nome e
  CPF/CNPJ válido).
- **FR-019**: Cada nova ação de organizador (planos, assinatura, pagamentos) MUST ter ferramenta MCP
  correspondente quando não exigir dados de cartão; a contratação com cartão fica só no painel.

### Key Entities *(include if feature involves data)*

- **Plano**: nome, preço mensal, limites (campanhas, marcas, time, redes sociais, MCP, marca Viralt),
  ordem e destaque; catálogo fixo do sistema.
- **Assinatura**: conta (dono), plano, situação (ativa, pendente, em atraso, cancelada), início e fim do
  período pago, próxima cobrança, forma de pagamento, troca agendada (downgrade/cancelamento).
- **Pedido/Pagamento**: assinatura, tipo (contratação, renovação, upgrade), valor, forma, situação
  (pendente, confirmado, recusado, vencido, estornado), datas, dados para pagar (QR Code, linha
  digitável) enquanto pendente.
- **Cartão salvo**: conta, referência cifrada do provedor, bandeira, final; um por conta.
- **Evento de pagamento**: registro idempotente dos avisos recebidos do provedor.
- **Cliente de cobrança**: dados de cobrança da conta (nome, CPF/CNPJ) e referência no provedor.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Um visitante vai da página principal até o plano pago ativo em até 3 minutos pagando com
  cartão.
- **SC-002**: 100% das liberações de plano acontecem só após pagamento confirmado no provedor; nenhum
  dado de cartão aparece em banco, logs ou respostas (verificado por teste).
- **SC-003**: Pagamentos por PIX ou cartão aprovados liberam o plano em até 1 minuto após a
  confirmação; boleto em até 1 hora após a compensação ser informada.
- **SC-004**: 100% das tentativas acima do limite do plano são recusadas com mensagem que indica o
  plano que libera.
- **SC-005**: A tabela de preços é legível e utilizável em telas de 360 px a 1440 px e atende WCAG AA.
- **SC-006**: Nenhuma conta perde dados ao mudar para um plano menor.

## Assumptions

- Cobrança só mensal (sem plano anual nesta entrega); preços em reais com cobrança no Brasil.
- Pagamentos pelo Asaas (skill `pagamento-asaas`), com ambiente de testes (sandbox) local e produção
  configurados por variáveis; as chaves são fornecidas pelo dono do projeto.
- Plano recomendado em destaque na tabela: Business.
- "Time ilimitado" = sem limite de membros (o teto técnico de 20 membros da feature 016 deixa de valer
  nos planos pagos); "Pode criar um time ilimitado" foi entendido como o mesmo direito.
- Os limites são do dono: campanhas e marcas da conta (inclusive as criadas por membros nas marcas do
  dono). Ser membro do time de outra pessoa não depende do próprio plano.
- A marca Viralt no Gratuito é um selo "Feito com Viralt" com link para o site, na página pública, no
  widget e no rodapé dos e-mails aos participantes.
- O layout da tabela de preços e das telas de pagamento é feito pelo ux-designer e implementado em
  seguida pelo react-developer, sem etapa de aprovação do layout.
- Nota fiscal, cupons de desconto, período de teste grátis e reembolso automático ficam fora desta
  entrega.
