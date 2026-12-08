# Quickstart: validar os métodos de Instagram

Ambiente: Docker local (WSL2), com `docker compose up -d --build` e o `.env` do projeto. O S3 é o
**bucket real** (nyc3, pasta `viralt/`). Para enviar prints, as chaves `VIRALT_S3_*` precisam estar
no `.env`. Sem elas, o roteiro usa só o comprovante por link.

## 1. Regras de configuração (painel)

1. Entre com `demo@viralt.local` / `Demo1234!` e crie uma campanha.
2. Adicione as 7 ações de Instagram. Confira:
   - Seguir, Curtir, Comentar e Marcar amigos sem a opção "diária";
   - Visitar sem seletor de modo;
   - Publicar post só com Comprovante.
3. Pela API, tente `daily: true` no tipo 2. Deve dar 400 "Esta ação só pode ser feita uma vez".
4. No perfil, informe `@Marca`, `marca` e `https://instagram.com/marca/?hl=pt`. Os três devem salvar
   como `https://www.instagram.com/marca/`. `https://exemplo.com/marca` deve ser recusado.
5. Em Marcar amigos, `minMentions: 0` e `6` devem ser recusados, e `2` aceito.
6. Em Publicar post sem hashtag e sem perfil, a gravação deve ser recusada.

## 2. Modo Confiança (página pública)

1. Publique a campanha e inscreva-se como participante.
2. Em "Seguir @marca":
   - "Abrir no Instagram" deve abrir uma nova aba;
   - "Já fiz" deve somar os pontos na hora;
   - um segundo `complete-entry` deve responder `already_completed`.
3. Em "Visitar perfil" diária, a tarefa deve estar concluída hoje. Para testar o dia seguinte, ajuste
   o fuso da campanha ou a data da conclusão no banco.

## 3. Modo Comprovante

1. "Marcar amigos" (mínimo 2) em Comprovante: o `complete-entry` deve responder `PROOF_REQUIRED`.
2. Testes de envio pelo `submit-entry`:
   - sem link e sem arquivo → `PROOF_REQUIRED`;
   - com link `https://exemplo.com` → `INVALID_PROOF_URL`;
   - com @ `ana souza` → `INVALID_INSTAGRAM_HANDLE`;
   - com @ `@Ana.Souza` e um link do Instagram → status 2 e 0 pontos;
   - de novo → `SUBMISSION_PENDING`.
3. Um segundo participante envia `ana.souza` → `INSTAGRAM_HANDLE_TAKEN`.
4. No painel, a moderação deve mostrar o @, o link, "Mínimo 2 amigos" e a publicação.
   - Recusar com motivo: o participante vê o motivo e pode reenviar.
   - Aprovar: os pontos entram.
5. Depois da aprovação, o participante tenta trocar o @ em outra tarefa → `INSTAGRAM_HANDLE_LOCKED`.
6. Com as chaves do S3 no `.env`, envie um print:
   - a miniatura deve abrir pelo proxy só para o dono;
   - a URL pública do objeto deve responder 403 (ACL privada).
7. Em `GET api/CampaignEntry/list/{id}`, os `stats` devem bater: 1 aprovado, 0 pendentes, 1 recusado.

## 4. Migração

1. Antes de subir a feature, crie no `main` uma tarefa tipo 2 diária e conclua-a com um participante.
2. Suba a feature com a migration. A tarefa deve virar "Seguir perfil" sem a opção "diária", e os
   pontos devem continuar iguais.

## 5. Acessibilidade

Rode o axe (A/AA) no formulário do construtor, nos cartões (Confiança, Comprovante, pendente,
recusado) e na moderação, a 375 px e a 1280 px, nos tons claro e escuro. O resultado esperado é 0
violações.
