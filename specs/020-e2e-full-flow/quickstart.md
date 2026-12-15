# Quickstart: teste E2E

## Local (docker compose no WSL)

1. Preencha no `.env`:
   - `VIRALT_TEST_API_KEY`, com um valor aleatório de pelo menos 32 caracteres;
   - as chaves do sandbox (`VIRALT_PAYMENT_API_KEY`);
   - as chaves do S3.
2. Suba o ambiente no WSL: `docker compose up -d --build`. O compose declara `Deployment__Stage=Homologation`.
3. Instale o navegador uma vez, no Windows:
   `pwsh backend/Viralt.E2ETests/bin/Debug/net8.0/playwright.ps1 install chromium`, depois de um
   `dotnet build`.
4. Rode:

```powershell
$env:E2E__BaseUrl = "http://localhost:3000"; $env:E2E__ApiUrl = "http://localhost:5000"
$env:E2E__TestKey = "<mesmo VIRALT_TEST_API_KEY>"
$env:E2E__CardNumber = "<cartão de teste do sandbox>"; $env:E2E__CardExpiry = "12/2030"; $env:E2E__CardCvv = "123"
$env:E2E__CardHolder = "E2E Teste"; $env:E2E__HolderDocument = "<CPF de teste>"
dotnet test backend/Viralt.E2ETests --logger "console;verbosity=normal"
```

5. Veja o relatório em `backend/Viralt.E2ETests/TestResults/e2e/{runId}/report.md`.

## Cluster (homologação)

- **Pelo GitHub:** Actions → "E2E (fluxo completo)" → Run workflow (`base_url` = `https://viralt.site`).
- **Da máquina:** as mesmas variáveis acima, com `E2E__BaseUrl=https://viralt.site` e sem `E2E__ApiUrl`.

## Verificações manuais

- `curl https://viralt.site/api/environment` → `{"stage":"homologation","payments":"sandbox"}`.
- Com `Deployment__Stage=Production`, `POST /api/testing/confirm-email` → `404` (com ou sem chave).

## Promoção a produção

No configmap, troque `Deployment__Stage: Production`. Troque a chave de pagamentos pela real e remova o secret
`VIRALT_TEST_API_KEY`. O atalho some e o E2E se recusa a rodar.
