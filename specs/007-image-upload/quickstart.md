# Quickstart: validar a feature 007

## 1. Ambiente

- Stack Docker (WSL2): `docker compose up -d --build`. O banco pode estar na porta 5433
  (`DB_PORT=5433`) se a 5432 estiver ocupada.
- **S3 de teste**: o envio real precisa de um bucket, com estas variáveis no `.env` local:
  - `VIRALT_S3_ACCESS_KEY` e `VIRALT_S3_SECRET_KEY`;
  - `S3_REGION`, `S3_SERVICE_URL` e `S3_PUBLIC_BASE_URL`.
  - **Opção sem custo**: um MinIO local (`minio/minio`, `ForcePathStyle`). Esse serviço extra fica
    num `docker-compose.override.yml` no scratchpad, nunca no repositório.
- Conta demo: `demo@viralt.local` / `Demo1234!`.

## 2. Envio (US1)

| Passo | Esperado |
|---|---|
| Aparência → logo → escolher um PNG de 300 KB | progresso, depois miniatura e logo no preview |
| Prêmios → arrastar um JPG | miniatura no prêmio e imagem no preview |
| Enviar um PDF ou um JPG de 6 MB | mensagem com o motivo; o valor anterior é mantido |
| Clicar em Salvar durante o envio | o botão fica desabilitado, com uma dica |
| Trocar o logo e salvar | a chave antiga some do bucket |
| Campanha com logo legado `https://…` | a miniatura aparece, com as ações Trocar e Remover, sem campo de texto |
| `curl` PUT de campanha com `logoImage` de outro usuário ou com um link novo | 400 |

## 3. Fundo e capa (US2 e US3)

- Enviar um fundo e combinar os modos Cover, Tile e Fixed com as camadas None e Strong:
  - preview e `/c/<slug>` iguais;
  - sem rolagem horizontal de 320 a 1920 px;
  - textos legíveis.
- Enviar uma capa: ela aparece no topo da página pública e do widget, e o `og:image` usa a URL dela.

## 4. Acessibilidade

O harness axe (`run6.cjs`) roda sobre o construtor (passo Aparência com imagens) e sobre `/c/demo`
com fundo (Cover/Strong e Tile/None), a 375 e a 1280 px. O resultado esperado é 0 violações.

## 5. Automatizados

- `cd backend && dotnet test Viralt.Tests`.
- `cd frontend && npm test && npm run build`.
- Grep: `grep -rn 'type="url"' frontend/src/Pages/CampaignBuilderPage/steps` não retorna nenhum
  campo de imagem.
