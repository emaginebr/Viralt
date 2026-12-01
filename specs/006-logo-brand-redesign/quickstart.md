# Quickstart: validar a feature 006

## 1. Ambiente

- Use a stack Docker da 005 (WSL2): `docker compose up -d --build viralt-app` depois das mudanças no
  frontend.
- Outra opção é `cd frontend && npm run dev`, apontando para a API em `:5000`.
- Conta demo: `demo@viralt.local` / `Demo1234!`.

## 2. Marca e tema (US1)

| Tela | Esperado |
|---|---|
| `/`, `/login`, recuperação | logo (variante fundo escuro) no topo, fundo escuro, sem trecho claro herdado |
| painel `/campaigns` | logo na sidebar e símbolo quando a sidebar está estreita; foco visível em todos os controles |
| aba do navegador | favicon com o símbolo "V" |
| `/c/demo` (campanha sem cor de fundo, ou com `#ffffff` legado) | tema escuro da marca |
| campanha com fundo claro escolhido (ex.: `#f5f0e6`) | área da campanha clara, texto escuro e "feito com" com a logo de escrita escura |
| campanha com cor principal de baixo contraste | a cor do organizador é ignorada e o CTA fica legível |
| controles nativos (data, rolagem) | escuros (`color-scheme`) |

`grep -rnE "#[0-9a-fA-F]{6}" frontend/src --include=*.tsx` não retorna nada fora de
`campaignTheme`, do `ColorInput` e dos testes (SC-002).

## 3. Construtor com preview (US2)

O script `ovf6.cjs` da sessão (puppeteer) vira `layout6.cjs` e mede, para `/campaigns/new` e
`/campaigns/{demo}/edit`, cada um dos 7 passos, nas larguras 320, 375, 1024, 1280, 1366, 1440,
1536, 1600 e 1920:

- `scrollWidth ≤ clientWidth` do documento (sem rolagem horizontal);
- nenhum elemento dentro do formulário ou do preview com `right` maior que o do seu contêiner;
- a 1366: rótulos dos passos com altura ≤ 2 linhas e formulário com largura ≥ 560 px;
- zoom 200% simulado (viewport 683 px a 1366 com DPR 2): sem rolagem horizontal.

## 4. Acessibilidade

O harness axe da 005 (`run5.cjs`) roda sobre home, login, `/campaigns`, o construtor (passos e
preview modal), `/c/demo` (inscrito e não inscrito) e o widget, a 375 e a 1280 px. O resultado
esperado é 0 violações A/AA (SC-003).

## 5. Automatizados

- `cd frontend && npm test && npm run build` passam.
- `dotnet test` não muda, porque não há backend.
