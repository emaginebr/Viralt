# Quickstart: validar marcas (014-brands)

Ambiente local (Docker no WSL2, `docker compose up -d --build`) com S3 real. Conta confirmada
(`demo@viralt.local` via `--seed`) e uma conta nova não confirmada.

1. **Migração**: com o banco de antes da feature (campanhas sem marca), subir a API
   (`MigrateOnStartup`). Conferir: cada conta com campanhas tem 1 marca; `campaigns.brand_id` sem nulos
   dessas contas; página pública `/c/demo` igual a antes (logo e links).
2. **Menu e lista**: painel → menu lateral "Marcas" → lista mostra a marca migrada, nº de campanhas e
   "1 de 10 marcas".
3. **Cadastro**: criar marca com nome, logo (upload), site, e-mail de contato e Instagram + TikTok.
   Conta não confirmada → recusa `EMAIL_NOT_CONFIRMED`.
4. **Limite**: com `Brands__MaxPerUser=2`, criar a 3ª marca → `BRAND_LIMIT_REACHED`; excluir uma sem
   campanhas libera a vaga.
5. **Campanha**: "Nova campanha" sem marcas → aviso com atalho para criar marca; com marcas → seletor
   obrigatório. API sem `brandId` → 400 `BRAND_REQUIRED`; `brandId` de outra conta → 404.
6. **Herança**: mudar o logo/Instagram da marca → página pública e pré-visualização refletem sem
   editar a campanha.
7. **Tarefas**: "Seguir no Instagram" sem URL usa o perfil da marca; tarefa TikTok em marca sem TikTok
   → `BRAND_PROFILE_MISSING`; link de conteúdo `https://www.tiktok.com/@outra/video/1` →
   `URL_NOT_FROM_BRAND`; `https://www.tiktok.com/@marca/video/1` → aceito; post do Instagram
   `https://www.instagram.com/p/C1a2B3c4D5e/` → aceito (marca tem Instagram).
8. **Proteções**: excluir marca com campanha → `BRAND_HAS_CAMPAIGNS`; remover perfil usado →
   `BRAND_PROFILE_IN_USE` com a lista; trocar marca de campanha publicada → `BRAND_CHANGE_NOT_ALLOWED`.
9. **E-mails**: inscrição na campanha → e-mail com remetente "{marca} via Viralt" e reply-to do
   contato da marca (preview `GET api/dev/email-preview/participant-welcome`).
10. **GraphQL público**: consulta da campanha traz `brand { name logoImageUrl websiteUrl profiles }`
    sem `userId`/`customDomain`; `contactEmail` só com `showContactEmail`.
11. **MCP**: `brand_list`, `brand_create`, `campaign_create` com `brandId`, `brand_delete`
    (destrutiva) e limite pelo MCP; `RouteCoverageTests` verde com 47 tools.
12. **Testes**: `dotnet test` (Viralt.Tests, Viralt.Mcp.Tests) e `npm test` / `npm run build`.
