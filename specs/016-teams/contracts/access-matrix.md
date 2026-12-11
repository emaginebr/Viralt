# Matriz de acesso

Níveis: **R** = leitura (qualquer membro), **W** = gravação na marca (dono ou membro com
permissão), **P** = dados pessoais (= W), **O** = só o dono. Sem acesso → 404; R sem W em ação W/P →
403 `ACCESS_WRITE_REQUIRED`; não dono em ação O → 403 `ACCESS_OWNER_REQUIRED` (membro) / 404 (sem
acesso).

| Recurso / ação | Nível |
|---|---|
| Marca: list, get, networks | R |
| Marca: update (nome, logo, site, e-mail, perfis) | W |
| Marca: insert, delete | O (insert só na própria conta) |
| Campanha: GraphQL `campaigns`, `campaignById`, `campaignBySlug`, `GET api/Campaign/get/{id}`, desempenho, `campaignAnalytics` | R |
| Campanha: insert (na marca), update, duplicate, delete, publicar/despublicar, trocar marca (origem e destino W) | W |
| Tarefas: `GET api/CampaignEntry/list/{campaignId}` (código secreto e estatísticas) | W |
| Tarefas: GraphQL `campaignEntries` (sem código secreto) | R |
| Tarefas: insert, update, delete, reorder | W |
| Prêmios: GraphQL `prizesByCampaign`, `GET api/Prize/get/{id}` | R |
| Prêmios: insert, update, delete | W |
| Campos de cadastro: insert, update, delete | W |
| Participantes: GraphQL `clientsByCampaign`, `clientById` (sem dados pessoais), leaderboard | R |
| Participantes: export CSV/JSON, desqualificar, excluir | P |
| Respostas (`answers`), newsletter CSV | P |
| Envios moderados: list, file, approve, reject | P |
| Galeria: list, moderate | P |
| Ganhadores: GraphQL `winnersByCampaign` | R |
| Ganhadores: sortear, notificar, notificar todos | P |
| Imagem: upload com `brandId` | W |
| Dashboard (`dashboardAnalytics`) | soma só o que o usuário lê |
| Time: `api/Team` (gestão), convites, permissões | O (do próprio time) |
| Time: memberships, leave | o próprio membro |
| Tokens de acesso, conta | o próprio usuário |
