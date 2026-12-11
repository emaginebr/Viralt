# Contract: API de marcas (REST, organizador)

`[Authorize]` (JWT ou personal access token), dono = `User.GetUserId()`. Marca de outro dono → 404
`BRAND_NOT_FOUND`. Erros no formato `{ sucesso:false, mensagem, erros:[], code? }` (`CodedStatusResult`).

## Tipos

```jsonc
// BrandInfo (resposta)
{
  "brandId": 1,
  "name": "Pontua",
  "slug": "pontua",
  "logoImage": "campaigns/1/abc….png",   // chave
  "logoImageUrl": "https://…/viralt/campaigns/1/abc….png",
  "websiteUrl": "https://pontua.app",
  "contactEmail": "contato@pontua.app",
  "showContactEmail": false,
  "profiles": [
    { "network": 1, "url": "https://www.instagram.com/pontua/", "label": null },
    { "network": 99, "url": "https://apps.apple.com/app/id123", "label": "App Store" }
  ],
  "campaignCount": 3,
  "createdAt": "2026-12-10T12:00:00",
  "updatedAt": null
}

// BrandSaveInfo (entrada de insert/update; update inclui brandId)
{ "brandId": 1, "name": "…", "logoImage": "…", "websiteUrl": "…", "contactEmail": "…",
  "showContactEmail": false, "profiles": [ { "network": 1, "url": "…", "label": null } ] }
```

## Endpoints

| Método | Rota | Resposta | Erros |
|---|---|---|---|
| GET | `api/Brand/list` | `{ sucesso, brands: BrandInfo[], count, max }` | — |
| GET | `api/Brand/get/{id}` | `{ sucesso, brand: BrandInfo }` | 404 |
| POST | `api/Brand/insert` | `{ sucesso, brand }` | 400 `BRAND_LIMIT_REACHED` / validação / `INVALID_BRAND_PROFILE`; 403 `EMAIL_NOT_CONFIRMED` |
| POST | `api/Brand/update` | `{ sucesso, brand }` | 400 validação; 404; 409 `BRAND_PROFILE_IN_USE` (`campaigns: [{campaignId,title}]`) |
| DELETE | `api/Brand/delete/{id}` | `{ sucesso }` | 404; 409 `BRAND_HAS_CAMPAIGNS` |
| GET | `api/Brand/networks` | `{ sucesso, networks: [{ network, name, domains[], entryTypes[], contentUrlHasProfile }] }` | — |

Validação (`BrandValidator`): nome 1–120; `websiteUrl` http(s) ≤ 500; `contactEmail` válido ≤ 260;
perfis: rede conhecida, URL http(s) do domínio da rede, no máximo um por rede (exceto 99), até 10
links 99 com `label` 1–80; `logoImage` pela regra de `CampaignImageRules.ValidateIncoming`.

## Mudanças em endpoints existentes

| Endpoint | Mudança |
|---|---|
| `POST api/Campaign/insert` | `brandId` obrigatório → 400 `BRAND_REQUIRED`; marca alheia → 404 `BRAND_NOT_FOUND` |
| `POST api/Campaign/update` | trocar `brandId` em campanha já publicada ou com participantes → 409 `BRAND_CHANGE_NOT_ALLOWED`; `logoImage` ignorado (legado) |
| `POST api/Campaign/duplicate/{id}` | mantém a marca |
| `GET api/Campaign/get/{id}` | inclui `brand` (BrandInfo resumido: id, name, logoImageUrl) |
| `POST api/CampaignEntry/insert` / `update` | novo `useBrandProfile` (bool). Perfil ausente → 400 `BRAND_PROFILE_MISSING` (`network`); link de conteúdo fora da marca → 400 `URL_NOT_FROM_BRAND`; tipos 2 e 52 forçam `useBrandProfile = true` |
| `GET api/CampaignEntry/list/{campaignId}` | `targetUrl` resolvido + `useBrandProfile` |
