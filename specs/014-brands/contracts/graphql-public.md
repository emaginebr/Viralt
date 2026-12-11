# Contract: GraphQL público e admin

## Público (`CampaignPublicType`)

```graphql
type Campaign {
  # … campos atuais …
  logoImageUrl: String      # campaign.logo_image (legado) ?? brand.logo
  brand: BrandPublic        # null só em dados legados sem marca
}

type BrandPublic {
  name: String!
  logoImageUrl: String
  websiteUrl: String
  contactEmail: String      # só quando show_contact_email = true
  profiles: [BrandProfilePublic!]!
}

type BrandProfilePublic { network: Int!  url: String!  label: String }

type CampaignEntry {
  # … campos atuais …
  targetUrl: String         # resolvido: perfil/site da marca quando useBrandProfile
}
```

Ignorados explicitamente na marca pública: `userId`, `slug`, `customDomain`, `primaryColor`,
`createdAt`, `updatedAt`, `campaigns`. Hoje a navegação `Brand` vaza pelo tipo da campanha — corrigir.

## Admin

Consulta de campanhas do dono ganha `brandId` e `brand { brandId name logoImageUrl }` (lista de
campanhas no painel e `campaign_get` do MCP).
