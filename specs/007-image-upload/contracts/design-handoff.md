# Contrato: entrega do `ux-designer`

O `ux-designer` atualiza o design system em `docs/design/` e entrega os itens abaixo. Ele não
escreve `.tsx`.

| # | Entrega | Arquivo |
|---|---|---|
| D1 | Especificação do componente **ImageUpload** | `components.md`, seção nova |
| D2 | **Fundo da campanha** | `components.md` (seção da área da campanha) e `tokens.md` |
| D3 | **Passo Aparência** com logo, capa, fundo, modo e camada | mockup `mockups/builder.html` (passo Aparência) |
| D4 | **Página pública com fundo** | mockup `mockups/public-campaign.html` |
| D5 | Textos (pt) de rótulos, dicas e erros, para o `react-developer` traduzir em en e es | `components.md` |

**D1 — ImageUpload:**
- estados: vazio, arrastando, enviando com progresso, com imagem, erro e desabilitado;
- proporções da miniatura por uso: logo, capa 16:9 ou 3:1, fundo e prêmio quadrado;
- alvos de pelo menos 44 px e foco visível;
- textos e anúncios.

**D2 — fundo da campanha:**
- opacidades das camadas None, Light, Medium e Strong, nos tons claro e escuro;
- comportamento dos modos Cover, Tile e Fixed, incluindo a queda no toque;
- regra de que o conteúdo fica sempre em superfície sólida, com a tabela de contraste AA de pior
  caso.

**D3 — passo Aparência:**
- mostrar o passo nas larguras 1366 e 375 px;
- o modo e a camada só aparecem quando há fundo definido.

**D4 — página pública com fundo:**
- mostrar os modos Cover e Tile e as camadas None e Strong;
- mostrar os tons claro e escuro.

O `theme.css` só muda se for preciso um token novo (por exemplo, `--overlay-*`). Nesse caso, o
`react-developer` copia o arquivo para `frontend/src/styles/theme.css`.

**Gate da sessão principal:** revisar o contraste de pior caso e os mockups antes de liberar o
`react-developer`.
