# Feature Specification: Upload de imagens em todos os campos de imagem e fundo da campanha

**Feature Branch**: `007-image-upload`
**Created**: 2026-12-06
**Status**: Draft
**Input**: User description: "Melhorias no upload de imagens: implemente o upload de imagens em todos os lugares onde tem o link de imagens; inclua upload de uma imagem de background para a página da campanha; use a skill /dotnet-s3"

## Clarifications

### Session 2026-12-06

- Q: O campo continua aceitando colar um link de imagem externa, além do envio de arquivo? → A: Não. Os campos de imagem passam a aceitar **só envio de arquivo**; links já salvos continuam exibidos e só podem ser trocados por um arquivo enviado ou removidos.
- Q: Como a imagem de fundo é exibida? → A: O organizador escolhe o **modo** (cobrir, repetir em mosaico, fixa ao rolar) e a **intensidade da camada** sobre a imagem.
- Q: A imagem de capa entra no escopo? → A: Sim, com envio de arquivo no passo Aparência.

## Contexto

Hoje o organizador só consegue informar imagens da campanha colando um link (URL) de uma imagem
hospedada em outro lugar:

- **logo da campanha**, no passo Aparência do construtor;
- **imagem de cada prêmio**, no passo Prêmios.

O modelo da campanha também tem uma **imagem de capa** (exibida no topo da página pública e do
widget) e uma **imagem de fundo**, mas nenhuma das duas pode ser editada no construtor, e a imagem
de fundo não aparece em lugar nenhum. O envio de arquivo já existe para a foto do perfil do
organizador e para os envios de participantes em concursos.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Enviar imagens do computador em vez de colar links (Priority: P1)

O organizador, ao montar ou editar uma campanha, escolhe uma imagem do próprio computador (ou
arrasta o arquivo) para o logo e para a imagem de cada prêmio. A imagem é enviada, aparece na
hora no campo e no preview, e fica salva com a campanha.

**Why this priority**: é o pedido central. Exigir que o organizador hospede a imagem em outro
lugar e cole o link é a maior fricção atual para personalizar a campanha.

**Independent Test**: criar uma campanha, enviar um logo e a imagem de um prêmio a partir de
arquivos locais, publicar e abrir a página pública: as duas imagens aparecem.

**Acceptance Scenarios**:

1. **Given** o passo Aparência aberto, **When** o organizador seleciona um arquivo PNG de 300 KB
   para o logo, **Then** o envio mostra progresso, termina com uma miniatura da imagem no campo e o
   preview passa a exibir o logo.
2. **Given** um prêmio na lista, **When** o organizador arrasta um JPG para a área de imagem do
   prêmio, **Then** a imagem é enviada e aparece no cartão do prêmio no preview.
3. **Given** um campo com imagem enviada, **When** o organizador clica em "Remover", **Then** o
   campo volta a ficar vazio e o preview deixa de exibir a imagem.
4. **Given** um campo com imagem enviada, **When** o organizador escolhe outro arquivo, **Then** a
   nova imagem substitui a anterior.
5. **Given** uma campanha salva com imagens enviadas, **When** o organizador reabre a edição,
   **Then** as miniaturas das imagens salvas aparecem nos campos.
6. **Given** um arquivo inválido (PDF, ou imagem acima do limite), **When** o organizador tenta
   enviá-lo, **Then** o envio é recusado com uma mensagem clara do motivo e o valor anterior do
   campo é mantido.
7. **Given** qualquer campo de imagem do construtor, **When** o organizador procura onde colar um
   link, **Then** não há campo de link: a imagem só pode ser definida por envio de arquivo.
8. **Given** uma campanha antiga cujo logo é um link externo, **When** o organizador abre a edição,
   **Then** o campo mostra a miniatura da imagem atual com as ações "Trocar" (envio de arquivo) e
   "Remover".

---

### User Story 2 - Imagem de fundo da página da campanha (Priority: P1)

O organizador envia uma imagem de fundo para a campanha no passo Aparência. A página pública e o
preview passam a exibir essa imagem atrás do conteúdo, sem prejudicar a leitura dos textos, botões
e cartões.

**Why this priority**: foi pedida explicitamente e hoje não existe de forma nenhuma (o campo
existe no modelo, mas não é editável nem exibido).

**Independent Test**: enviar uma imagem de fundo, publicar e abrir `/c/<slug>` em celular e
desktop: o fundo aparece, os textos continuam legíveis e não há rolagem horizontal.

**Acceptance Scenarios**:

1. **Given** o passo Aparência, **When** o organizador envia uma imagem de fundo, **Then** o
   preview passa a mostrar a imagem atrás do conteúdo da campanha.
2. **Given** uma campanha publicada com imagem de fundo, **When** um participante abre a página
   pública no celular (375 px) ou no desktop (1280 px), **Then** a imagem cobre a área da campanha
   sem distorcer e todos os textos e controles mantêm contraste de leitura (AA).
3. **Given** uma campanha com imagem de fundo e uma cor de fundo escolhida, **When** a página é
   exibida, **Then** a cor de fundo aparece enquanto a imagem carrega ou se ela falhar.
4. **Given** uma campanha com imagem de fundo, **When** o organizador remove a imagem, **Then** a
   página volta ao fundo padrão (cor escolhida ou padrão da marca).
5. **Given** uma imagem de fundo enviada, **When** o organizador escolhe o modo "Cobrir", "Repetir em
   mosaico" ou "Fixa ao rolar", **Then** o preview e a página pública exibem o fundo nesse modo.
6. **Given** uma imagem de fundo enviada, **When** o organizador escolhe a intensidade da camada
   ("Nenhuma", "Leve", "Média", "Forte"), **Then** o preview e a página exibem a camada (escura ou
   clara, conforme o tom da campanha) com essa intensidade, e os textos continuam legíveis em
   qualquer escolha.
7. **Given** uma imagem de fundo enviada pela primeira vez, **When** o organizador não altera as
   opções, **Then** valem o modo "Cobrir" e a camada "Média".

---

### User Story 3 - Imagem de capa editável (Priority: P2)

O organizador envia a imagem de capa da campanha, exibida no topo da página pública e do widget e
usada como imagem ao compartilhar o link.

**Why this priority**: completa "todos os lugares com imagem" (confirmado na clarificação), mas a
capa hoje não é editável, então é uma extensão do pedido, não a correção de um campo de link
existente.

**Independent Test**: enviar uma capa, publicar e abrir a página pública e o widget: a capa aparece
no topo; o link compartilhado mostra a capa como imagem.

**Acceptance Scenarios**:

1. **Given** o passo Aparência, **When** o organizador envia uma imagem de capa, **Then** o preview
   exibe a capa no topo da campanha.
2. **Given** uma campanha com capa, **When** a página pública ou o widget é aberto, **Then** a capa
   aparece no topo e a página informa essa imagem para pré-visualização ao compartilhar.

---

### Edge Cases

- Arquivo maior que o limite ou em formato não suportado: recusado antes de concluir o envio, com
  mensagem; o campo mantém o valor anterior.
- Falha de rede ou do armazenamento durante o envio: mensagem de erro com opção de tentar de novo;
  o formulário não perde os demais dados.
- O organizador sai do passo ou tenta salvar enquanto um envio está em andamento: salvar fica
  bloqueado (ou aguarda) até o envio terminar; não se salva um campo "meio enviado".
- Envio concluído e campanha descartada sem salvar: a imagem órfã não aparece em lugar nenhum.
- Imagem muito grande em dimensões (ex.: 8000 × 6000 px) dentro do limite de tamanho: aceita e
  exibida redimensionada pelo navegador, sem estourar o layout.
- Imagem com transparência (PNG/WEBP) usada como logo: exibida sem fundo branco artificial.
- Imagem de fundo muito clara ou muito escura em relação aos textos: a legibilidade é garantida
  pela regra de exibição do fundo (US2).
- Campanhas antigas com links externos já salvos: continuam exibindo as imagens normalmente; o
  link só sai quando o organizador troca por um arquivo enviado ou remove a imagem.
- Modo "Repetir em mosaico" com imagem grande, ou "Fixa ao rolar" em celular: a página continua sem
  rolagem horizontal; onde o navegador não suporta fundo fixo, o fundo rola com a página.
- Sessão expirada no meio do envio: o organizador é levado ao login, como nas demais ações.
- Leitor de tela e teclado: o campo de envio é operável só por teclado e anuncia início, sucesso e
  erro do envio.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: Todo campo de imagem do construtor de campanhas (logo, imagem de cada prêmio, imagem
  de fundo e imagem de capa) MUST permitir escolher um arquivo de imagem do dispositivo, por
  seletor ou arrastando e soltando. Os campos MUST NOT oferecer digitação ou colagem de link de
  imagem.
- **FR-002**: O sistema MUST aceitar imagens JPG, PNG, GIF e WEBP de até 5 MB e recusar outros
  formatos ou tamanhos com mensagem que diga o motivo e o limite.
- **FR-003**: Durante o envio, o campo MUST indicar progresso; ao concluir, MUST exibir uma
  miniatura da imagem, o nome do arquivo e as ações "Trocar" e "Remover".
- **FR-004**: O preview do construtor MUST refletir a imagem enviada (ou removida) imediatamente,
  como já faz para os demais campos.
- **FR-005**: As imagens enviadas MUST ficar guardadas no armazenamento de arquivos da plataforma,
  numa área própria do projeto, com nomes únicos que não colidam entre organizadores, e serem
  servidas por um endereço público estável.
- **FR-006**: Só organizadores autenticados MUST poder enviar imagens de campanha; o envio MUST
  ficar associado ao organizador que o fez.
- **FR-007**: Ao trocar ou remover uma imagem enviada pela plataforma e salvar a campanha, o arquivo
  anterior SHOULD ser apagado do armazenamento; links externos nunca são apagados.
- **FR-008**: O passo Aparência MUST ter um campo de **imagem de fundo** da página da campanha, e a
  página pública, o widget e o preview MUST exibi-la atrás do conteúdo da campanha.
- **FR-009**: Com imagem de fundo, todos os textos e controles da área da campanha MUST manter
  contraste AA (WCAG 2.1) em qualquer combinação de imagem, modo e intensidade de camada: o conteúdo
  fica sobre superfícies sólidas da campanha, e a camada é um ajuste visual, não a garantia de
  leitura. A cor de fundo escolhida (ou a padrão) MUST aparecer enquanto a imagem carrega ou se ela
  não carregar.
- **FR-010**: O organizador MUST poder escolher o modo de exibição do fundo — "Cobrir" (padrão;
  cobre a área sem distorcer), "Repetir em mosaico" e "Fixa ao rolar" — e a intensidade da camada
  sobre a imagem — "Nenhuma", "Leve", "Média" (padrão) e "Forte"; a camada é escura ou clara
  conforme o tom da campanha. Em nenhum modo pode haver rolagem horizontal entre 320 px e 1920 px.
- **FR-015**: O passo Aparência MUST ter um campo de **imagem de capa**; a capa MUST aparecer no
  topo da página pública, do widget e do preview, e ser informada como imagem de pré-visualização ao
  compartilhar o link da campanha.
- **FR-016**: Links de imagem externos já salvos MUST continuar exibidos (FR-013) e MUST poder ser
  trocados por envio de arquivo ou removidos, mas não editados como texto.
- **FR-011**: A tela de revisão do construtor MUST mostrar as imagens definidas (miniaturas) em vez
  de apenas o texto do link.
- **FR-012**: Os campos de envio MUST ser acessíveis por teclado e leitor de tela, com rótulo,
  instruções de formato/limite e anúncio de sucesso ou erro, nos idiomas pt, en e es.
- **FR-013**: Campanhas existentes com imagens por link MUST continuar funcionando sem migração
  manual.
- **FR-014**: A campanha MUST não poder ser salva enquanto houver envio de imagem em andamento.

### Key Entities

- **Imagem da campanha**: arquivo de imagem enviado pelo organizador, identificado por um endereço
  público; pertence a um organizador; tem tipo (logo, prêmio, fundo, capa), formato e tamanho.
- **Campanha**: passa a ter, editáveis, o logo, a imagem de fundo e a imagem de capa, cada um como
  endereço de imagem opcional, mais as opções do fundo: modo de exibição (cobrir, mosaico, fixa) e
  intensidade da camada (nenhuma, leve, média, forte).
- **Prêmio**: tem uma imagem opcional (endereço de imagem).

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Um organizador consegue definir logo, imagem de fundo e a imagem de um prêmio a partir
  de arquivos locais em menos de 1 minuto, sem sair do construtor.
- **SC-002**: 100% dos campos de imagem do construtor (logo, prêmios, fundo e capa) usam envio de
  arquivo, e nenhum deles aceita digitar ou colar link.
- **SC-003**: O envio de uma imagem de 2 MB conclui e aparece no preview em até 5 segundos numa
  conexão comum de banda larga.
- **SC-004**: 0 violações de acessibilidade A/AA nas telas do construtor com os campos de envio e
  na página pública com imagem de fundo, a 375 px e a 1280 px.
- **SC-005**: Página pública com imagem de fundo sem rolagem horizontal de 320 px a 1920 px.
- **SC-006**: Arquivos fora do formato ou do limite são recusados em 100% das tentativas, sem
  perder os dados já preenchidos.
- **SC-007**: Campanhas existentes com imagens por link continuam exibindo as imagens após a
  mudança (0 regressões).

## Assumptions

- O armazenamento segue o padrão de arquivos do projeto: bucket S3 compatível já configurado
  (bucket `emagine`, pasta `viralt/`), conforme a skill `dotnet-s3` pedida pelo usuário; as chaves
  de acesso continuam vindo só de variáveis de ambiente/secrets.
- Limite de 5 MB e formatos JPG, PNG, GIF e WEBP, iguais ao envio que já existe; não há
  redimensionamento nem compressão no servidor nesta feature.
- A foto de perfil do organizador e os envios de participantes em concursos já têm envio de arquivo
  e ficam fora do escopo, exceto se precisarem passar pelo mesmo serviço de armazenamento.
- Ícones das ações de pontuar são do catálogo fixo da plataforma (não são imagens do organizador) e
  ficam fora do escopo; links que não são imagem (termos, redirecionamento, URL alvo das tarefas,
  vídeo do YouTube) também ficam fora.
- Imagens órfãs (enviadas e não salvas na campanha) podem ficar no armazenamento; limpeza
  automática não faz parte desta feature.
- A identidade visual e as regras de contraste da área da campanha (feature 006) continuam valendo.
