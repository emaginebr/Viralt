# Contratos de interface: Métodos de pontuar do Instagram

## 1. Construtor: passo "Métodos de pontuar"

- **Catálogo**: categoria nova **Instagram**, a primeira, com as 7 ações, todas disponíveis.
- **Formulário por ação**, sem as opções que não se aplicam:

| Ação | Campos | "Diária" | Seletor de modo |
|---|---|---|---|
| Seguir perfil | Perfil (@ ou link) | oculta | Confiança / Comprovante |
| Visitar perfil | Perfil | visível | oculto: Confiança |
| Curtir publicação | Link da publicação | oculta | Confiança / Comprovante |
| Comentar em publicação | Link da publicação; Palavra exigida (opcional) | oculta | Confiança / Comprovante |
| Marcar amigos | Link da publicação; Mínimo de amigos (1–5) | oculta | Confiança / Comprovante |
| Compartilhar publicação | Link da publicação | visível | Confiança / Comprovante |
| Publicar post | Hashtags; Perfil a mencionar (opcional); Instruções | visível | oculto: Comprovante |

- **Seletor de modo**: grupo de rádio com uma explicação curta de cada opção (FR-011).
  - Confiança: "Os pontos entram assim que a pessoa confirmar. O Viralt não confere se ela realmente
    fez a ação."
  - Comprovante: "A pessoa envia o link ou um print e o seu @. Você aprova ou recusa na moderação, e
    os pontos só entram na aprovação."
  - Nas ações sem seletor, aparece uma linha fixa que explica o modo.
- **Validação**: o perfil e o link são validados ao sair do campo, com mensagem específica. Ao salvar,
  o perfil aparece normalizado (`@marca`).
- **Lista de tarefas**: as tarefas de Instagram mostram o alvo (`@marca` ou "Publicação") e, quando
  houver conclusões, as contagens "12 concluídos · 3 pendentes · 1 recusado".

## 2. Página pública: cartão da tarefa

- **Texto e botão por ação**:
  - "Seguir @marca"
  - "Visitar @marca"
  - "Curtir a publicação"
  - "Comentar na publicação" (com "Use a palavra: …" quando houver palavra exigida)
  - "Comentar marcando 2 amigos"
  - "Compartilhar a publicação"
  - "Publicar com #marca" (mostra as hashtags e o @ a mencionar)
- **Confiança**:
  1. "Abrir no Instagram" abre o alvo numa nova aba (`target=_blank`, `rel=noopener noreferrer`).
  2. "Já fiz" conclui a tarefa e mostra os pontos.
- **Comprovante** (`InstagramProofForm`):
  1. "Abrir no Instagram".
  2. Campo "Seu @ no Instagram", preenchido quando o participante já informou.
  3. "Link do seu comentário ou post" **ou** "Enviar print". O print usa o seletor de arquivo do
     `UploadForm` (feature 009), e pelo menos um dos dois é obrigatório.
  4. "Enviar comprovante".
- **Estados**:
  - Pendente: "Em análise. Os pontos entram quando o organizador aprovar."
  - Recusado: mostra o motivo e permite enviar de novo.
  - Aprovado: concluído.
  - Diária aprovada hoje: "Volte amanhã".
- **Erros**: cada `code` do contrato da API tem uma mensagem em pt, en e es, anunciada em
  `role="alert"` e com o foco no campo com problema. `INSTAGRAM_HANDLE_TAKEN` diz: "Este @ já está
  sendo usado por outra pessoa nesta campanha".

## 3. Painel: moderação de envios

- Os itens de Instagram aparecem na lista existente com:
  - ícone e nome da ação;
  - `@usuario`;
  - "Abrir comprovante" (link, nova aba) e/ou a miniatura do print (abre no proxy);
  - bloco "O que foi pedido": link da publicação, palavra, quantidade de amigos ou hashtags.
- Aprovar e Recusar (com motivo) funcionam como hoje.

## 4. Acessibilidade e i18n

- WCAG 2.1 AA. O rádio de modo usa `fieldset` e `legend`. Links externos são anunciados como "abre
  em nova aba".
- Os textos ficam em `public/locales/{pt,en,es}/translation.json`: `entryActions.instagram*`,
  `instagram.verification.*`, `instagram.proof.*` e `errors.*`.
