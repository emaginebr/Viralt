# Feature Specification: Testes E2E do fluxo completo em homologação

**Feature Branch**: `020-e2e-full-flow`  
**Created**: 2026-12-14  
**Status**: Draft  
**Input**: User description: "Implemente testes E2E:
- Implemente testes E2E, onde pode ser executado no docker local ou direto no k8s;
- O site viralt.site ainda não é produção, considere homologação até ser promovido a produção;
- O teste deve seguir um fluxo completo:
    - Criar usuário validando o email através de um endpoint apenas para homolog;
    - Esse endpoint de validação só pode ficar disponível em homolog;
    - Faz upgrade para o plano Basic pagando com cartão de crédito (atualmente asaas sandbox);
    - Crie uma nova marca;
    - Cria uma campanha completa;
    - Faz 15 participações com dados diferentes;
    - Executa o sorteio;
    - Finaliza a campanha;"

## Contexto

Hoje não existe teste que percorra o produto de ponta a ponta. Os testes de unidade do backend e do frontend
passam, mas não provam que um organizador novo consegue, no ambiente publicado, se cadastrar, pagar, montar uma
campanha, receber participantes e sortear.

O site `https://viralt.site` **ainda não é produção**: até ser promovido, ele é o ambiente de **homologação**. Os
pagamentos já correm no ambiente de testes do provedor (sandbox), sem dinheiro real. Ao ser promovido a produção, a
validação de e-mail de teste e o teste E2E deixam de funcionar contra ele.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Rodar o fluxo completo do organizador contra um ambiente escolhido (Priority: P1)

Quem mantém o Viralt roda um único comando, escolhendo o alvo: o ambiente **local** (containers na máquina do
desenvolvedor) ou o **cluster** (homologação, `https://viralt.site`). O teste usa o produto como uma pessoa usaria,
pelas telas do painel e pela página pública da campanha, e percorre o fluxo inteiro na ordem abaixo. Cada etapa só
começa se a anterior passou:

1. **Cadastro**: cria um organizador novo, com e-mail único da execução, e confirma o e-mail pelo recurso de
   confirmação exclusivo de homologação (US2). Termina logado no painel, sem a tela de "confirme seu e-mail".
2. **Upgrade**: contrata o plano **Basic** pelo wizard de pagamento, com cartão de crédito de teste do sandbox. O
   painel passa a mostrar o plano Basic ativo e o histórico mostra a cobrança paga.
3. **Marca**: cria uma marca com nome, logo enviado por upload, site e pelo menos um perfil de rede social.
4. **Campanha completa**: cria pelo construtor de campanhas uma campanha da marca com:
   - todos os passos preenchidos (dados básicos, tarefas, prêmios, cadastro, aparência, configurações, revisão);
   - pelo menos 3 tarefas de tipos diferentes, incluindo uma ação do Instagram, que só o plano pago libera;
   - pelo menos um prêmio com quantidade definida.

   A campanha termina publicada.
5. **Participações**: 15 participantes diferentes entram pela página pública da campanha. Cada um tem nome e e-mail
   próprios, e eles cumprem combinações diferentes de tarefas, de modo que as pontuações variam. Pelo menos um
   participante entra pelo link de indicação de outro.
6. **Sorteio**: o organizador sorteia os ganhadores no painel. O número de ganhadores é igual à quantidade de
   prêmios, e todos os ganhadores estão entre os 15 participantes.
7. **Finalização**: o organizador encerra a campanha. Ela aparece como "Encerrada" no painel, e a página pública
   mostra os ganhadores e não aceita novas participações.

**Why this priority**: este é o objetivo da feature. Ele prova, de uma vez, cadastro, cobrança, limites do plano,
marcas, construtor, página pública, pontuação, sorteio e encerramento no ambiente real.

**Independent Test**: rodar o comando contra o ambiente local com os containers no ar. A execução termina com sucesso
e mostra o resultado de cada uma das 7 etapas.

**Acceptance Scenarios**:

1. **Given** o ambiente local no ar em modo homologação, **When** o teste roda contra ele, **Then** as 7 etapas
   passam e o relatório lista cada etapa com o status e a duração.
2. **Given** o cluster `https://viralt.site` em homologação, **When** o teste roda com o alvo "cluster", **Then** as
   7 etapas passam contra o ambiente publicado, sem nenhum passo manual.
3. **Given** uma etapa que falha (ex.: o pagamento é recusado), **When** o teste para, **Then** o relatório diz qual
   etapa falhou e por quê, guarda uma captura da tela no momento da falha e não roda as etapas seguintes.
4. **Given** duas execuções seguidas contra o mesmo ambiente, **When** a segunda roda, **Then** ela passa também,
   porque cada execução usa dados únicos (e-mails, nomes e endereço da campanha) e não depende de dados anteriores.

---

### User Story 2 - Confirmar o e-mail de uma conta de teste só em homologação (Priority: P1)

Para o teste conseguir confirmar o e-mail sem caixa de entrada real, o sistema oferece um recurso de confirmação de
e-mail **exclusivo de homologação**. Ele só existe quando o ambiente está declarado como homologação ou
desenvolvimento, e só atende quem apresenta a chave de testes do ambiente. Em produção, ele simplesmente não existe:
a resposta é a mesma de um endereço inexistente.

**Why this priority**: sem ele, o fluxo da US1 não passa da primeira etapa. E, por ser um atalho de segurança, ele
precisa estar fechado em produção desde o primeiro dia.

**Independent Test**: com o ambiente em homologação, cadastrar uma conta e confirmar o e-mail pelo recurso, usando a
chave de testes. Depois, subir o ambiente declarado como produção e verificar que o mesmo pedido recebe "não
encontrado", com ou sem a chave.

**Acceptance Scenarios**:

1. **Given** o ambiente em homologação e uma conta de teste sem e-mail confirmado, **When** o recurso é chamado com
   a chave de testes correta, **Then** o e-mail da conta fica confirmado e a conta pode criar marcas e campanhas.
2. **Given** o ambiente em homologação, **When** o recurso é chamado sem a chave ou com uma chave errada, **Then** o
   pedido é recusado, nenhuma conta muda e a tentativa fica registrada no log, sem a chave.
3. **Given** o ambiente declarado como produção, **When** o recurso é chamado, com ou sem chave, **Then** a resposta
   é "não encontrado", igual a um endereço que não existe, e nenhuma conta muda.
4. **Given** o ambiente em homologação, **When** o recurso é chamado para um e-mail fora do domínio reservado de
   testes, **Then** o pedido é recusado: o atalho nunca confirma contas reais.
5. **Given** o ambiente em homologação sem a chave de testes configurada, **When** o recurso é chamado, **Then** ele
   se comporta como em produção ("não encontrado").

---

### User Story 3 - Saber em que ambiente o site está e impedir o teste em produção (Priority: P2)

O ambiente publicado passa a se declarar explicitamente como **homologação** ou **produção**. O cluster atual fica
como homologação até a promoção. O teste E2E confere o ambiente do alvo antes da primeira etapa e se recusa a rodar
em dois casos: se o alvo se declara produção ou se os pagamentos do alvo não estão no sandbox. Assim, nunca cria
contas falsas nem cobra cartão em produção.

**Why this priority**: protege a futura produção. Promover o site vira uma mudança de configuração, que desliga, de
uma vez, o atalho de e-mail e o teste E2E.

**Independent Test**: apontar o teste para um ambiente declarado como produção (ou com pagamentos reais) e verificar
que ele termina na verificação inicial, sem criar nada.

**Acceptance Scenarios**:

1. **Given** um alvo declarado como produção, **When** o teste começa, **Then** ele para antes da primeira etapa
   com a mensagem "alvo em produção: teste E2E não permitido" e não cria nenhum dado.
2. **Given** um alvo em homologação mas com pagamentos reais, **When** o teste começa, **Then** ele para antes da
   primeira etapa, dizendo que os pagamentos não estão em ambiente de testes.
3. **Given** o cluster atual, **When** a configuração é publicada, **Then** ele se declara homologação com
   pagamentos em sandbox. Promover a produção é trocar essa declaração e a chave de pagamentos, sem mudança de
   código.

---

### User Story 4 - Rodar o teste a partir do pipeline (Priority: P3)

Além da linha de comando, o teste pode ser disparado manualmente no GitHub Actions contra o cluster de homologação,
por exemplo logo depois de um deploy. O resultado (status por etapa e capturas de tela de falhas) fica guardado na
execução.

**Why this priority**: torna o teste rotina depois de cada deploy, sem depender da máquina de ninguém. O comando
local (US1) já entrega o valor principal.

**Independent Test**: disparar o workflow manualmente contra o cluster e conferir o relatório anexado à execução.

**Acceptance Scenarios**:

1. **Given** o cluster em homologação, **When** o workflow do teste E2E é disparado manualmente, **Then** ele roda o
   fluxo completo e anexa o relatório e as capturas à execução.
2. **Given** o deploy de produção, **When** ele roda, **Then** o teste E2E não é disparado sozinho: o deploy não
   passa a depender dele.

---

### Edge Cases

- **Limites por endereço IP:** os 15 participantes saem da mesma máquina. O teste respeita os limites existentes de
  cadastro, tarefas e login, espaçando as ações quando preciso. Ele não desliga nem afrouxa nenhum limite.
- **Pagamento assíncrono:** a confirmação do cartão pode levar alguns segundos. O teste espera a confirmação com um
  prazo máximo (2 minutos). Se o prazo passar, a etapa falha com a mensagem "pagamento não confirmado no prazo", sem
  tentar pagar de novo.
- **E-mails de teste:** todos os e-mails gerados pelo teste (organizador e participantes) usam um domínio reservado
  de testes. Em homologação, o sistema não envia e-mail de verdade para esse domínio, o que evita devoluções que
  prejudicam a reputação do remetente. O envio é registrado no log como "suprimido".
- **Falha no meio do fluxo:** o que já foi criado fica no ambiente, identificado pelo identificador da execução,
  para investigação. A execução seguinte não depende desses dados.
- **Ambiente local sem pagamentos configurados:** sem chave do sandbox, o teste para na verificação inicial, dizendo
  que os pagamentos estão indisponíveis no alvo. Ele não pula a etapa de upgrade.
- **Endereço da campanha já usado:** o endereço público (slug) inclui o identificador da execução, então duas
  execuções nunca colidem.
- **Sorteio com menos participantes elegíveis que prêmios:** não acontece no fluxo, porque são 15 participantes para
  no máximo 3 prêmios. Se acontecer, a etapa falha com a contagem encontrada.
- **Recurso de confirmação sob abuso:** além da chave, ele segue o limite de tentativas já usado nas ações de e-mail.

## Requirements *(mandatory)*

### Functional Requirements

**Ambiente**

- **FR-001**: Todo ambiente publicado deve se declarar como `desenvolvimento`, `homologação` ou `produção` por
  configuração. Na ausência da declaração, o ambiente é tratado como **produção**.
- **FR-002**: O cluster atual (`https://viralt.site`) deve ser declarado **homologação** até ser promovido. A
  promoção deve ser só troca de configuração: a declaração e a chave de pagamentos.
- **FR-003**: O ambiente deve expor, sem login, uma informação mínima de identificação: o tipo de ambiente e se os
  pagamentos estão em sandbox, desligados ou reais. Ela não pode trazer segredos, versões de dependências nem dados
  de contas.

**Confirmação de e-mail exclusiva de homologação**

- **FR-004**: O sistema deve oferecer, apenas em `desenvolvimento` e `homologação`, um recurso que marca como
  confirmado o e-mail de uma conta de organizador já cadastrada.
- **FR-005**: O recurso deve exigir a chave de testes do ambiente, que é um segredo configurado só em homologação e
  desenvolvimento. A comparação deve ser em tempo constante.
- **FR-006**: O recurso deve aceitar apenas e-mails do domínio reservado de testes e recusar qualquer outro.
- **FR-007**: Em `produção`, ou sem a chave de testes configurada, o recurso deve responder exatamente como um
  endereço inexistente, sem nenhum efeito.
- **FR-008**: Cada uso do recurso, aceito ou recusado, deve ficar registrado no log, sem a chave e sem tokens. O
  recurso deve seguir o limite de tentativas das ações de e-mail.
- **FR-009**: A confirmação pelo recurso deve ter o mesmo efeito da confirmação pelo link do e-mail: liberar a
  criação de marcas e campanhas e invalidar o cache de confirmação.

**E-mails do domínio de testes**

- **FR-010**: Em `desenvolvimento` e `homologação`, o sistema não deve enviar e-mails reais para o domínio reservado
  de testes. O envio deve ser registrado no log como suprimido, e o fluxo de negócio continua como se o e-mail
  tivesse saído.

**Teste E2E**

- **FR-011**: Deve existir um teste E2E que percorra, pelas telas do painel e da página pública, as 7 etapas da US1
  na ordem: cadastro, upgrade Basic com cartão, marca, campanha completa, 15 participações, sorteio e finalização.
- **FR-012**: O teste deve receber o alvo como parâmetro: o ambiente local (containers) ou o cluster
  (`https://viralt.site`). A chave de testes e os dados do cartão de teste vêm de variáveis de ambiente, nunca do
  código.
- **FR-013**: Antes da primeira etapa, o teste deve conferir o ambiente do alvo (FR-003). Ele se recusa a rodar se
  o alvo for `produção` ou se os pagamentos não estiverem em sandbox.
- **FR-014**: Cada execução deve gerar um identificador próprio, usado nos e-mails, nos nomes e no endereço da
  campanha, para que execuções seguidas não colidam e os dados de cada uma sejam fáceis de achar.
- **FR-015**: Os 15 participantes devem ter nome e e-mail distintos. Eles devem cumprir combinações diferentes de
  tarefas, com pelo menos duas pontuações diferentes entre eles, e pelo menos um deve entrar por indicação de outro.
- **FR-016**: A campanha deve ter todos os passos do construtor preenchidos: pelo menos 3 tarefas de tipos
  diferentes, sendo uma delas ação do Instagram liberada pelo plano Basic, e pelo menos 1 prêmio. Ela deve ser
  publicada antes das participações.
- **FR-017**: Em cada etapa, o teste deve verificar o resultado visível ao usuário:
  - plano Basic ativo e cobrança paga no histórico;
  - marca listada;
  - campanha publicada;
  - 15 participantes no painel da campanha;
  - ganhadores iguais à quantidade de prêmios, todos participantes;
  - campanha "Encerrada", com a página pública mostrando os ganhadores e sem aceitar novas participações.
- **FR-018**: Ao terminar, com sucesso ou falha, o teste deve gerar um relatório com o status e a duração de cada
  etapa, e capturas de tela das falhas. Números de cartão, CVV, chaves e tokens não podem aparecer no relatório nem
  no log.
- **FR-019**: O teste deve respeitar os limites de requisições existentes, sem exigir que eles sejam afrouxados.
- **FR-020**: Deve existir um disparo manual do teste no pipeline contra o cluster de homologação, que guarda o
  relatório na execução. O deploy de produção não depende dele.
- **FR-021**: A documentação deve explicar como rodar o teste localmente e contra o cluster, quais variáveis ele
  usa, o que muda na promoção a produção e como encontrar os dados de uma execução.

### Key Entities

- **Ambiente**: o tipo (`desenvolvimento`, `homologação` ou `produção`) e o modo de pagamentos (sandbox, desligado
  ou real). Define se o atalho de confirmação e o teste E2E são permitidos.
- **Chave de testes**: segredo que só existe em homologação e desenvolvimento e libera o atalho de confirmação.
- **Execução E2E**: o identificador da execução, o alvo, as etapas com status e duração, as capturas de falhas e os
  dados criados (conta, marca, campanha, participantes, ganhadores).
- **Domínio reservado de testes**: o domínio de e-mail usado por todas as contas e participantes de teste, para o
  qual não sai e-mail real fora de produção.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: O fluxo completo (7 etapas) passa contra o ambiente local e contra o cluster de homologação, sem
  nenhum passo manual.
- **SC-002**: Uma execução completa termina em até 15 minutos.
- **SC-003**: 3 execuções seguidas contra o mesmo ambiente passam todas, sem limpeza manual entre elas.
- **SC-004**: Em ambiente declarado como produção, o atalho de confirmação responde "não encontrado" em 100% das
  tentativas, e o teste E2E termina na verificação inicial sem criar nenhum dado.
- **SC-005**: Quando uma etapa falha, quem lê o relatório identifica a etapa e o motivo sem rodar o teste de novo.
- **SC-006**: Nenhum número de cartão, CVV, chave de testes ou token aparece no relatório, nos logs do teste ou nos
  logs da API.
- **SC-007**: Nenhum e-mail real é enviado para o domínio de testes durante as execuções.

## Assumptions

- **"E2E" percorre as telas:** o teste age pelo navegador, no painel e na página pública, como um usuário faria. A
  confirmação de e-mail é a única etapa feita fora da tela, pelo recurso de homologação.
- **Pagamento sem dinheiro real:** o cluster usa a chave do sandbox do provedor e os cartões de teste documentados
  por ele. A promoção a produção troca essa chave pela real e desliga o teste.
- **"Rodar no docker local ou direto no k8s"** quer dizer escolher o alvo: os containers locais ou o cluster
  publicado. O teste roda da máquina do desenvolvedor (ou do pipeline, US4), não como um processo dentro do cluster.
- **"Finalizar a campanha"** é encerrá-la no painel, com o status "Encerrada", depois do sorteio, na ordem pedida.
  Não existe hoje uma ação separada de "finalizar". O encerramento usa o status já existente.
- **O sorteio usa o método padrão do painel.** A quantidade de ganhadores é igual à quantidade de prêmios (1 a 3).
- **Os dados do teste ficam no ambiente.** As contas, marcas, campanhas e assinaturas de teste não são apagadas no
  fim, e o identificador da execução permite achá-las. A assinatura de teste no sandbox não gera cobrança real.
- **Uploads de teste usam o S3 real** (logo da marca e imagens da campanha), como todos os ambientes do projeto.
  Nunca um S3 falso.
- **Isto revisa uma regra anterior:** antes, o projeto tratava o cluster como "só produção, sem homologação". O
  dono do projeto decidiu que `viralt.site` é homologação até ser promovido, e esta feature torna essa condição
  explícita e verificável.
