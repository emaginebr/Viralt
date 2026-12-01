# Contrato: entrega do design (`ux-designer` → `react-developer`)

Esta é a lista do que o `ux-designer` entrega em `docs/design/`. O `react-developer` só começa
quando todos os itens existirem e forem aprovados pela sessão principal.

| # | Artefato | Conteúdo obrigatório |
|---|---|---|
| D1 | `tokens.md` (reescrito) | direção visual "Viralt"; paleta derivada da logo; papéis; gradiente; tipografia (com o pacote `@fontsource-variable` exato); raios, sombras e foco; **tabela de contraste** de todos os pares, com ratio ≥ 4,5 / 3; conjuntos neutros claro e escuro da campanha (data-model §3) |
| D2 | `theme.css` | `@theme` completo do Tailwind 4 com os mesmos nomes de token, os tokens novos, `color-scheme: dark` e os utilitários atualizados (`focus-ring`; `ticket`/`perforation` revistos ou removidos) |
| D3 | `brand/` + script | variantes da logo (data-model §1), favicons, o script Node de geração (reproduzível) e as regras de uso |
| D4 | `components.md` | revisão dos componentes base no tema escuro: Button (variantes), Input/Select/Textarea, Checkbox/Radio, Card, Badge, Alert, Table, Tabs, Modal, DropdownMenu, Toaster, Skeleton, Pagination e editor rico. Também o **stepper horizontal** do construtor e o `BrandLogo` |
| D5 | `builder-layout.md` | as três faixas por container query (data-model §4), a largura mínima do formulário e como os grids internos de cada um dos 7 passos se reorganizam |
| D6 | `mockups/` | home, login, painel/lista, construtor (1366 px `medium`, 1600 px `wide` e 375 px `narrow`), página pública (375 e 1280 px, padrão da marca e com fundo claro do organizador) e widget |
| D7 | `README.md` | índice atualizado e o "Bilhete Premiado" marcado como substituído (arquivos movidos para `archive/bilhete-premiado/`) |

**Restrições:**

- Nenhum `.tsx` (constitution, `ux-designer`).
- Os mockups carregam o `@theme` igual ao de `theme.css`.
- A logo não é redesenhada.
