# Deploy da aplicação na VM OCI

Este guia descreve o fluxo de produção e as verificações operacionais para a VM OCI. Ele não contém valores de credenciais. Os nomes de variáveis e segredos citados abaixo são referências de configuração; seus valores devem permanecer nos arquivos e cofres já protegidos.

## Modelo de deploy

As imagens de backend e frontend são publicadas no GHCR e identificadas por uma versão imutável `X.Y.Z`. O Compose de produção usa `APP_VERSION` para selecionar as duas imagens. O backend e o frontend são publicados apenas em interfaces loopback da VM (`PORT_MACHINE_BACKEND` e `PORT_MACHINE_FRONTEND`); o Nginx da VM encaminha o tráfego público para essas portas locais.

O workflow [deploy.yml](../../.github/workflows/deploy.yml) é **manual**, não é disparado automaticamente ao fazer merge ou publicar uma release. Ele só prossegue quando executado a partir de `main`, recebe uma versão `X.Y.Z`, usa o ambiente protegido `production` e conecta via SSH como `opc`. A conexão exige verificação estrita de host. Os segredos necessários são `DEPLOY_SSH_KEY`, `DEPLOY_KNOWN_HOSTS` e `DEPLOY_HOST`.

O workflow chama no servidor a versão como argumento SSH. O comando remoto/forced command é configuração do servidor e não está definido neste repositório; confirme que ele está instalado e corresponde ao runbook da VM antes de depender do workflow para uma publicação. Não trate o deploy como concluído até que a execução do workflow, a versão ativa e as sondas pós-deploy tenham sido verificadas.

## Publicação pelo GitHub Actions

1. Confirme que a versão foi publicada no GHCR para backend e frontend e que a mudança correspondente foi aprovada e está em `main`.
2. No GitHub, abra **Actions → Manual production deployment (SSH) → Run workflow**.
3. Selecione a branch `main` e informe somente o número da versão, no formato `X.Y.Z`.
4. Inicie o workflow. Se o ambiente `production` pedir revisão, a pessoa revisora autorizada deve aprovar o deployment.
5. Acompanhe o job até concluir. Se falhar, pare e consulte os logs do job e o estado dos serviços antes de repetir; não dispare execuções concorrentes.
6. Na VM, confirme imagens, estado e saúde dos containers. Valide também o site via Nginx/HTTPS e uma rota protegida da API. Registre a versão, o SHA do workflow, horário e resultado sem copiar tokens, conteúdo de `.env`, dados pessoais ou dumps.

## Deploy manual com Docker Compose

Use este procedimento operacional quando a equipe fizer a atualização manual na VM. Execute a partir do diretório do checkout de produção, usando o arquivo de ambiente já existente. Não cole nem envie seu conteúdo.

1. Confirme que não há outra publicação em andamento e registre a versão atualmente ativa para permitir rollback.
2. Antes de qualquer migração, faça o backup do PostgreSQL pelo procedimento aprovado da equipe e confira que o arquivo foi criado e tem tamanho não nulo. Não armazene o backup no Git ou em diretório público.
3. Atualize o checkout somente para o commit aprovado de `main`. Não faça `git pull` de `develop` na VM de produção.
4. Atualize `APP_VERSION` no arquivo de ambiente para a versão publicada e aprovada. Preserve as demais configurações existentes.
5. Valide a configuração renderizada sem exibi-la:

   ```bash
   docker compose --env-file .env -f docker-compose-prod.yml config --quiet
   ```

6. Baixe as imagens e aplique a stack:

   ```bash
   docker compose --env-file .env -f docker-compose-prod.yml pull
   docker compose --env-file .env -f docker-compose-prod.yml up -d --remove-orphans
   ```

   O Compose define `backend-migrations` para concluir com sucesso antes do backend iniciar. Se a migração falhar, interrompa a publicação e investigue; não remova dados nem tente uma migração reversa improvisada.

7. Verifique containers e logs de inicialização:

   ```bash
   docker compose --env-file .env -f docker-compose-prod.yml ps
   ```

8. Faça sondas pela URL pública: frontend deve responder HTTP 200; uma rota da API que exige autenticação deve responder HTTP 401 sem credenciais. Não use credenciais reais em comandos de terminal ou capturas de tela.
9. Confirme a versão efetiva do backend e frontend, registre os resultados e mantenha o backup segundo a política da equipe.

## Registro operacional: release 2.17.0

Este registro descreve a atualização de produção da versão `2.16.0` para `2.17.0` na VM OCI. A execução foi manual, por SSH e Docker Compose; o workflow de deploy do GitHub Actions não foi usado nesta atualização.

- **Versão implantada:** `2.17.0` para backend e frontend, com imagens versionadas do GHCR.
- **Banco de dados:** antes das migrações, foi feito e validado um backup do PostgreSQL. Uma duplicidade que impedia a criação de um índice único foi corrigida em transação controlada, preservando o registro mais antigo e removendo o duplicado. Não são registrados aqui identificadores de usuários ou documentos.
- **Migração:** `20261208181307_AddBearerTokenVersion` aplicada com sucesso.
- **Verificações pós-deploy:** frontend e Nginx responderam HTTP `200`; `/metrics` respondeu HTTP `401` sem autenticação, conforme esperado para uma rota protegida.
- **K6:** não fez parte deste deploy. Os testes de carga documentados em [evidências de K6 e observabilidade](evidencias-vm-k6-observabilidade.md) foram executados separadamente em staging.

O backup permanece fora do repositório e deve ser mantido conforme a política operacional da equipe. Este registro não inclui conteúdo de backup, dados pessoais, credenciais ou valores de configuração.

## Rollback

1. Identifique a última versão conhecida como boa e confirme que as imagens correspondentes ainda estão disponíveis no GHCR.
2. Avalie a compatibilidade da migração aplicada com a versão anterior. Um rollback de imagem não reverte automaticamente o esquema do banco.
3. Se o esquema for compatível, altere somente `APP_VERSION` para a versão anterior e repita validação de configuração, `pull` e `up -d`.
4. Se a migração não for compatível ou houver corrupção, suspenda novas tentativas e siga o procedimento de recuperação do banco aprovado pela equipe, usando o backup verificado.
5. Repita as verificações HTTP, containers e versão. Registre o motivo e o resultado do rollback.

## Variáveis e segredos

O Compose exige variáveis de configuração de runtime, entre elas `APP_VERSION`, `PORT_MACHINE_BACKEND`, `PORT_MACHINE_FRONTEND`, `PORT_MACHINE_POSTGRES`, `TRUSTED_API_PROXIES` e configurações do armazenamento. A autenticação do SSH pelo GitHub Actions usa os três segredos listados acima. Não registre valores, não compartilhe `.env` e não inclua tokens, chaves, senhas, dados pessoais ou backups em issues, PRs, relatórios e capturas.

## Estado e limites conhecidos

- O workflow automatiza a chamada SSH após acionamento manual, mas não é um deploy automático por merge.
- A execução remota depende de configuração da VM que não está versionada no repositório.
- A mudança de imagem e a migração de banco são operações distintas; a migração requer backup verificado e plano compatível de rollback.
- As portas dos serviços de aplicação devem permanecer ligadas ao loopback para que o Nginx continue como entrada pública.
- O deploy e as verificações da VM são independentes dos testes K6 de staging. Não execute carga contra produção como etapa rotineira de deploy.
