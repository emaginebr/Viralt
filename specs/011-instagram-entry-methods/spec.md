# Feature Specification: Métodos de pontuar do Instagram

**Feature Branch**: `011-instagram-entry-methods`
**Created**: 2026-12-07
**Status**: Draft
**Input**: User description: "Atualize os Entry do instagram, segue abaixo os existentes: Visit Profile, Follow Profile, Like Post, Comment On A Post, Share Post, Submit Post, Tag a Friend. Alguns q já estão criados não fazem sentido. Ex: Seguir perfil tem a opção de fazer diariamente, mas só dá pra seguir uma vez. Deve pensar em formas de verificar ser esses entries foram executados"

## Contexto

Hoje o Viralt tem um único método de Instagram, **Seguir no Instagram**. É um link: o participante
clica, abre o perfil e ganha os pontos na confiança, sem nenhuma conferência. O organizador também
pode marcá-lo como **diário**, o que não faz sentido, porque só dá para seguir um perfil uma vez.

Esta feature troca esse método único por **sete ações de Instagram**, cada uma com:

- frequência coerente com o que a ação é de verdade;
- dados próprios para o organizador configurar;
- conclusão na confiança: o participante abre o Instagram, volta e toca em "Já fiz".

### As sete ações

| Ação | O organizador informa | Frequência permitida |
|---|---|---|
| Visitar perfil | perfil (@ ou link) | uma vez ou diária |
| Seguir perfil | perfil | **só uma vez** |
| Curtir publicação | link da publicação | **só uma vez** |
| Comentar em publicação | link da publicação; palavra ou texto exigido (opcional) | **só uma vez** |
| Marcar amigos | link da publicação; quantidade mínima de amigos marcados (1 a 5) | **só uma vez** |
| Compartilhar publicação | link da publicação | uma vez ou diária |
| Publicar post | hashtag e/ou menção exigida; instruções | uma vez ou diária |

### Verificação

Todas as ações são concluídas **na confiança**: o participante abre o link, volta e confirma, e os
pontos entram na hora. A interface não fala de verificação nem oferece outra opção.

A verificação **automática** fica para uma feature futura. Ela depende de o organizador conectar a
conta profissional de Instagram e de a Meta aprovar as permissões do app. Mesmo com ela, só seria
possível conferir comentários, amigos marcados e posts com menção ou hashtag, porque o Instagram não
informa quem segue, quem curtiu nem quem compartilhou.

## Clarifications

### Session 2026-12-07

- Q: A verificação automática (conectar a conta profissional do Instagram do organizador, sujeita à
  revisão da Meta) entra nesta feature? → A: **Não, fica para uma feature seguinte.** Esta entrega
  as sete ações com os modos Confiança e Comprovante.
- Q: "Compartilhar publicação" não pode ser conferido pelo Instagram; mantém ou sai? → A: **Mantém**,
  com Comprovante (print do story) ou Confiança.
- Q: (revisão após a implementação) O seletor "Como conferir" (Confiança ou Comprovante) fica? → A:
  **Não.** Sai o modo Comprovante, o envio de prova e o @ do participante. Todas as sete ações, inclusive
  Publicar post, ficam na confiança, sem nenhum texto sobre verificação. A forma de conferir será
  definida numa feature futura. **Esta decisão prevalece sobre a User Story 2, a User Story 3 e os
  requisitos de comprovante e de @ abaixo.**

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Ações de Instagram com regras coerentes (Priority: P1)

O organizador adiciona, no passo "Métodos de pontuar", qualquer uma das sete ações de Instagram. Para
cada uma, o formulário pede só os dados que fazem sentido para ela e esconde as opções que não se
aplicam. Seguir, curtir, comentar e marcar amigos não oferecem "diária". Visitar, compartilhar e
publicar oferecem. O participante vê cada tarefa com um texto e um botão próprios: "Seguir @marca",
"Curtir a publicação", "Comentar e marcar 2 amigos" e assim por diante.

**Why this priority**: corrige o problema relatado, como seguir todo dia, e entrega as sete ações.
Seis delas funcionam no modo Confiança sem nenhuma moderação.

**Independent Test**: criar uma campanha com as seis ações que aceitam Confiança, conferir que as
opções proibidas não aparecem nem são aceitas, publicar e concluir cada tarefa como participante.

**Acceptance Scenarios**:

1. **Given** o organizador adiciona "Seguir perfil", **When** abre o formulário, **Then** a opção
   "diária" não aparece. Se alguém tentar salvar "diária" por outro meio, a gravação é recusada com uma
   mensagem clara.
2. **Given** "Visitar perfil" diária, **When** o participante conclui hoje e volta amanhã, **Then** a
   tarefa está disponível de novo e dá pontos de novo.
3. **Given** "Marcar amigos" com mínimo de 2, **When** o participante vê a tarefa, **Then** o texto
   diz quantos amigos marcar e em qual publicação.
4. **Given** "Comentar em publicação" com a palavra exigida "eu quero", **When** o participante vê a
   tarefa, **Then** o texto mostra a palavra a usar no comentário.
5. **Given** uma campanha antiga com "Seguir no Instagram" marcada como diária, **When** a feature é
   publicada, **Then** a tarefa vira "Seguir perfil" só uma vez. Os pontos já ganhos são mantidos, e
   quem já concluiu não recebe de novo.
6. **Given** um perfil informado como `@marca`, `marca` ou `https://instagram.com/marca/`, **When** o
   organizador salva, **Then** o Viralt guarda o mesmo perfil e monta o link certo. Links que não são
   do Instagram são recusados.
7. **Given** "Publicar post", **When** o organizador abre o formulário, **Then** o único modo
   oferecido é Comprovante, e ele precisa informar pelo menos uma hashtag ou menção.

---

### User Story 2 - Verificação por comprovante (Priority: P2) — REMOVIDA (ver Clarifications)

Em seguir, curtir, comentar, marcar amigos, compartilhar e publicar, o organizador pode escolher o
modo Comprovante (em publicar post é o único). O participante faz a ação no Instagram e volta à
campanha. Lá, envia o link do comentário ou do post, ou um print, e informa o seu @ do Instagram. A
tarefa fica "em análise". O organizador vê a lista de comprovantes da campanha e aprova ou recusa
cada um. Os pontos só entram na aprovação.

**Why this priority**: é a forma de conferir a ação sem depender de integração com o Instagram e
aproveita a moderação que já existe.

**Independent Test**: com "Compartilhar publicação" em Comprovante, um participante envia um print; a
tarefa fica pendente; o organizador aprova e os pontos aparecem; outro comprovante recusado não dá
pontos.

**Acceptance Scenarios**:

1. **Given** uma tarefa em Comprovante, **When** o participante envia o print e o @, **Then** a
   tarefa mostra "em análise" e o total de pontos não muda.
2. **Given** um comprovante pendente, **When** o organizador aprova, **Then** o participante recebe
   os pontos. **When** recusa, **Then** a tarefa volta a ficar disponível para um novo envio.
3. **Given** um link enviado como comprovante, **When** ele não é do Instagram, **Then** o envio é
   recusado na hora com uma mensagem clara.
4. **Given** a lista de comprovantes, **When** o organizador abre um item, **Then** vê o @, o link ou
   a imagem, a ação, o que foi pedido (publicação, palavra, quantidade de amigos, hashtag) e a data.
   Imagens só ficam visíveis para o dono da campanha.
5. **Given** "Publicar post" diária em Comprovante, **When** o participante tem um comprovante
   aprovado hoje, **Then** só pode enviar outro amanhã. **When** tem um pendente, **Then** não pode
   enviar outro até a decisão.

---

### User Story 3 - O @ do participante (Priority: P3) — REMOVIDA (ver Clarifications)

Toda tarefa em Comprovante pede o @ do Instagram do participante. O @ é informado uma vez e
reaproveitado nas outras tarefas de Instagram da mesma campanha. Um mesmo @ não pode ser usado por
dois participantes na mesma campanha.

**Why this priority**: o organizador precisa do @ para conferir o comprovante. A regra de @ único
também impede que a mesma conta seja usada por várias inscrições.

**Independent Test**: o participante A informa `@ana`; o participante B tenta usar `@ana` na mesma
campanha e é recusado. Em outra campanha, `@ana` é aceito.

**Acceptance Scenarios**:

1. **Given** um participante que já informou o @, **When** abre outra tarefa de Instagram, **Then**
   o @ já vem preenchido.
2. **Given** `@Ana` e `ana` informados por participantes diferentes, **When** o segundo envia,
   **Then** é recusado, porque o @ é comparado sem diferenciar maiúsculas e sem o "@".
3. **Given** um @ com caracteres que o Instagram não aceita, **When** o participante envia, **Then**
   é recusado com uma mensagem clara.

### Edge Cases

- O participante apaga o comentário ou o post depois de ter o comprovante aprovado. Os pontos ficam,
  e não há reconferência nesta versão.
- O organizador troca o modo de uma tarefa de Comprovante para Confiança com comprovantes pendentes.
  Os pendentes continuam na moderação, e só os novos envios usam o modo novo.
- O organizador muda o perfil ou a publicação alvo depois de a campanha receber conclusões. As
  conclusões antigas são mantidas.
- Um participante sem e-mail confirmado numa campanha que exige confirmação segue a regra da feature
  010: a tarefa fica travada.
- O organizador marca uma tarefa de Instagram em Comprovante como obrigatória. Um comprovante
  pendente conta como cumprido para liberar as outras tarefas, como já acontece nos métodos moderados.
- Envios repetidos ou em massa estão sujeitos ao mesmo limite de envios por minuto dos métodos
  moderados.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: O catálogo de métodos MUST ter as sete ações de Instagram da tabela do Contexto, no
  grupo "Instagram", com nome, texto padrão e botão nos três idiomas (pt, en, es).
- **FR-002**: Seguir perfil, Curtir publicação, Comentar em publicação e Marcar amigos MUST ser
  sempre "uma vez por campanha". A opção "diária" não aparece e é recusada na gravação.
- **FR-003**: Visitar perfil, Compartilhar publicação e Publicar post MUST permitir "diária", seguindo
  a regra de dia de calendário no fuso da campanha que já existe.
- **FR-004**: O perfil MUST ser aceito como `@usuario`, `usuario` ou link do Instagram, e guardado de
  um jeito só. Links de publicação MUST ser do Instagram (post ou reel). Qualquer outro endereço é
  recusado.
- **FR-005**: Cada tarefa de Instagram MUST ter um modo de verificação entre os permitidos para a ação
  e começa no padrão indicado na tabela do Contexto.
- **FR-006**: Marcar amigos MUST exigir uma quantidade mínima de 1 a 5. Publicar post MUST exigir
  pelo menos uma hashtag ou menção. Em Comentar em publicação, a palavra exigida é opcional.
- **FR-007**: O método antigo "Seguir no Instagram" MUST virar "Seguir perfil" (modo Confiança, só
  uma vez). Tarefas antigas marcadas como diárias deixam de ser diárias. Os pontos já registrados
  MUST ser preservados e nunca duplicados.
- **FR-008**: No modo Comprovante, o participante MUST enviar o @ e uma prova: um link do Instagram ou
  uma imagem com os mesmos limites de tipo e tamanho do envio de arquivos da feature 009. Os pontos
  ficam pendentes até a aprovação do organizador. Uma recusa libera um novo envio.
- **FR-009**: O organizador MUST ver e moderar os comprovantes de Instagram na mesma lista de
  moderação dos métodos moderados, com o @, a prova e o que a tarefa pedia. Imagens são privadas e só
  o dono da campanha as vê.
- **FR-010**: O @ do participante MUST ser único por campanha. A comparação ignora maiúsculas e o
  "@". Uma vez informado, o @ é reaproveitado nas outras tarefas de Instagram da campanha.
- **FR-011**: O formulário do organizador MUST explicar, em cada ação, o que o modo escolhido confere
  e o que não confere. Por exemplo, Confiança não confere se a pessoa realmente seguiu.
- **FR-012**: O organizador MUST ver, por tarefa, quantos participantes concluíram, quantos estão
  pendentes e quantos foram recusados.
- **FR-013**: A página pública MUST mostrar, em cada tarefa de Instagram, o alvo: o @ do perfil ou um
  link para a publicação, que abre o Instagram numa nova aba.

### Key Entities

- **Ação de Instagram**: uma das sete ações. Define a frequência permitida, os dados exigidos e os
  modos de verificação aceitos.
- **Tarefa de Instagram**: método de pontuar de uma campanha com uma ação de Instagram. Guarda o
  perfil ou a publicação alvo, a hashtag, a menção ou a palavra exigida, a quantidade mínima de
  amigos, o modo de verificação e os pontos.
- **Identidade de Instagram do participante**: o @ informado pelo participante numa campanha, único
  por campanha.
- **Comprovante**: a prova enviada para uma tarefa (link ou imagem) com o @, em estado pendente,
  aprovado ou recusado.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Nenhuma campanha consegue salvar Seguir, Curtir, Comentar ou Marcar amigos como
  diária (0 casos aceitos nos testes).
- **SC-002**: 100% das tarefas "Seguir no Instagram" existentes continuam funcionando depois da
  mudança, sem perda nem duplicação de pontos.
- **SC-003**: O organizador configura qualquer uma das sete ações em menos de 1 minuto.
- **SC-004**: O participante envia um comprovante, com o @ e o print ou o link, em menos de 1 minuto
  depois de voltar do Instagram.
- **SC-005**: O organizador decide cada comprovante (aprovar ou recusar) em menos de 15 segundos, com
  todas as informações necessárias numa só tela.
- **SC-006**: Um mesmo @ nunca é usado por dois participantes na mesma campanha.

## Assumptions

- Não há integração com o Instagram nesta feature: o Viralt não consulta perfis, publicações nem
  comentários. A conferência é feita pelo organizador, a partir do comprovante.
- A moderação, o armazenamento privado de imagens e o limite de envios reaproveitam o que a feature
  009 já tem para Enviar arquivo e Compra manual.
- O @ informado não é validado junto ao Instagram, ou seja, o Viralt não sabe se a conta existe. Só
  o formato é conferido.
- Os outros métodos de redes sociais (Facebook, TikTok, X etc.) continuam como estão. Esta feature
  cobre só o Instagram.
- A verificação automática com a conta conectada fica para uma feature futura.
