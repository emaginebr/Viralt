# Quickstart: validar a feature 009

Ambiente: Docker no WSL2 (`DB_PORT=5433`, `API_PORT=5001`, `VITE_API_URL=http://localhost:5001`,
`DB_MIGRATE_ON_STARTUP=true`), conta `demo@viralt.local` / `Demo1234!`. O MinIO local (`s3`, porta
9090) faz o papel do S3.

1. **Catálogo**: no construtor, "Escolher ação" mostra 47 disponíveis e 2 "Em breve" (Shopify e
   WooCommerce).
2. **Indicar amigos**: campanha com a tarefa (3 pontos, limite 2). Inscrever A; inscrever B, C e D
   com `?ref=` de A → A tem 6 pontos, `referrals` tem 3 linhas (2 com `entry_id`). Inscrever A de
   novo pelo próprio link → nenhuma indicação. Segunda tarefa tipo 3 → `400`.
   Campanha **sem** a tarefa: indicação registrada, 0 pontos.
3. **Enviar arquivo**: enviar JPG de 2 MB → "Em análise", total inalterado; `complete-entry` no
   tipo 5 → `FILE_REQUIRED`; reenviar → `SUBMISSION_PENDING`; `.exe` renomeado para `.jpg` →
   `INVALID_FILE_TYPE`; 11 MB → `FILE_TOO_LARGE`. Como dono: listar, abrir o arquivo (200, tipo
   certo), aprovar → +pontos; aprovar de novo → `409`. Outro envio recusado com motivo → participante
   vê o motivo e reenvia. Outro dono → `404` em lista, arquivo e decisão. Acesso direto à URL do
   objeto no MinIO → negado.
4. **Compra manual**: enviar PDF + número do pedido → moderação mostra o número.
5. **Pesquisa**: 3 perguntas (texto obrigatória, única, múltipla). Sem a obrigatória →
   `INVALID_SURVEY`; opção inexistente → `INVALID_SURVEY`; completa → pontos e respostas no modal.
   Alterar o texto de uma pergunta → resposta antiga mostra o texto antigo.
6. **Newsletter**: `consent: false` → `CONSENT_REQUIRED`; participante sem e-mail →
   `EMAIL_REQUIRED`; dois aceites → CSV com 2 linhas; nome `=HYPERLINK(...)` sai com `'`.
7. **Fidelidade**: campanha A (inscrição de X) e campanha B do mesmo dono com bônus (mínimo 1). X em
   B → pontos; Y novo → `LOYALTY_NOT_ELIGIBLE`; Z inscrito só em campanha de outro dono → recusado.
8. **Rate limit**: 6º envio de arquivo no mesmo minuto → `429`.
9. **Regressão**: fluxo da feature 008 (`flow8.cjs`) continua passando.
10. **axe**: página pública com os 6 cartões (tons claro e escuro), editor de pesquisa, seção de
    envios e modal "Respostas", a 375 e 1280 px → 0 violações.
11. **Testes**: `dotnet test`, `npm test`, `npm run build`.
