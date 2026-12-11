# Data Model: Marcas (014-brands)

Convenções da constitution: snake_case, PK `{entidade}_id` bigint identity, FKs `fk_{pai}_{filho}`
com `ClientSetNull`, `timestamp without time zone`, varchar com tamanho.

## brands (existente — ampliada)

| Coluna | Tipo | Regra |
|---|---|---|
| `brand_id` | bigint identity PK `brands_pkey` | existente |
| `user_id` | bigint NOT NULL, FK `fk_user_brand` | dono; sempre `User.GetUserId()` |
| `name` | varchar(260) NOT NULL | 1–120 caracteres após trim (validador) |
| `slug` | varchar(260) NOT NULL | gerado do nome; **novo** índice único `ux_brands_user_slug (user_id, slug)` |
| `logo_image` | varchar(80) NULL | chave S3 `campaigns/{userId}/{guid}.{ext}` (regra `CampaignImageRules`) |
| `website_url` | varchar(500) NULL | **nova**; http(s) absoluto |
| `contact_email` | varchar(260) NULL | **nova**; e-mail válido |
| `show_contact_email` | boolean NOT NULL DEFAULT false | **nova**; expõe o e-mail na página pública |
| `primary_color`, `custom_domain` | existentes | fora do escopo; não expostas |
| `created_at` | timestamp | existente |
| `updated_at` | timestamp NULL | **nova** |

Limite: `count(brands where user_id = X) < Brands:MaxPerUser` (padrão 10) para inserir.

## brand_profiles (nova)

| Coluna | Tipo | Regra |
|---|---|---|
| `brand_profile_id` | bigint identity PK `brand_profiles_pkey` | |
| `brand_id` | bigint NOT NULL, FK `fk_brand_profile` | |
| `network` | integer NOT NULL | `BrandNetwork` (1–27 redes; 99 = Link extra) |
| `url` | varchar(500) NOT NULL | http(s); host deve ser da rede (R2); Instagram normalizado por `InstagramUrl.TryNormalizeProfile` |
| `label` | varchar(80) NULL | obrigatório para `Link` (99) |
| `created_at` | timestamp NOT NULL | |

- Índice único parcial `ux_brand_profiles_brand_network (brand_id, network) WHERE network <> 99`.
- Até 10 linhas `network = 99` por marca.
- A marca é salva com a lista completa de perfis (substitui a lista; diff no serviço).

## campaigns (existente)

| Coluna | Mudança |
|---|---|
| `brand_id` | continua nullable no banco; obrigatório em `Insert` (`BRAND_REQUIRED`); troca só se nunca publicada e sem participantes |
| `logo_image` | legado: não é mais editado pelo construtor; leitura pública = este (legado) ?? logo da marca; migration não altera |

## campaign_entries (existente)

| Coluna | Mudança |
|---|---|
| `use_brand_profile` | **nova** boolean NOT NULL DEFAULT false |
| `target_url` | NULL quando `use_brand_profile`; resolvido na leitura (rede do tipo → perfil da marca; tipo 1 → `website_url`) |

## Enums / constantes (Viralt.DTO)

- `BrandNetwork` (tabela em research R2) + `Link = 99`.
- `BrandNetworks`: mapa rede → tipos de tarefa, domínios aceitos, `ContentUrlHasProfile`; tipo de
  tarefa → rede (ou nenhuma).
- `BrandCodes`: `BRAND_REQUIRED`, `BRAND_NOT_FOUND` (já existe em `CampaignService`), `BRAND_LIMIT_REACHED`,
  `BRAND_HAS_CAMPAIGNS`, `BRAND_CHANGE_NOT_ALLOWED`, `BRAND_PROFILE_MISSING`, `BRAND_PROFILE_IN_USE`,
  `URL_NOT_FROM_BRAND`, `INVALID_BRAND_PROFILE`.
- `BrandSettings` (`SECTION = "Brands"`, `MaxPerUser = 10`).

## Relações

```text
users 1 ── N brands 1 ── N brand_profiles
             brands 1 ── N campaigns 1 ── N campaign_entries (use_brand_profile → perfil da marca)
```

## Estados

- Campanha: `brand_id` mutável enquanto `is_published` nunca foi true e não há `clients`; depois, fixo.
- Marca: excluível só com 0 campanhas; perfil removível só se nenhuma tarefa o usa.
