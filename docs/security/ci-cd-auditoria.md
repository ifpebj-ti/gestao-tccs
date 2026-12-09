# CI/CD e preparação para a auditoria cruzada

## Escopo e situação real

Esta implementação atende à parte de esteira do Documento de Entregas do Projeto Integrador do 7º Período (seções 10, 14.2, 14.3 e 15) e à atividade de Auditoria de Processo e de Qualidade de Desenvolvimento de Software. Os documentos são referências de critérios; sua presença não comprova conformidade.

**Ambiente OCI em uso, segundo a equipe.** Cada nova implantação exige evidência da versão ativa, HTTPS, observabilidade e rollback. O CI e o ambiente temporário de testes são independentes da OCI.

A integração preserva os testes da equipe e acrescenta cenários de segurança e integração. A esteira exige **95% de cobertura global de sequências do backend**, sem arredondar resultados para cima e sem excluir componentes para aumentar artificialmente o percentual. Isso não representa cobertura de frontend, 95% de cada módulo ou, isoladamente, qualidade dos testes.

## Fluxo implementado

```mermaid
flowchart TD
  PR[PR ou push em develop/main] --> CI[CI reutilizável]
  CI --> T[Lint, build, testes e cobertura]
  CI --> S[Semgrep e Opengrep, Trivy, NuGet, npm e histórico de segredos]
  CI --> D[DAST em contêineres temporários]
  T --> G[Quality gate]
  S --> G
  D --> G
  M[PR mergeada em main ou execução manual em main] --> R[Reexecutar CI no commit da release]
  R --> B[Build e smoke AMD64/ARM64]
  B --> I[Scan das imagens]
  I --> P[Publicação e release]
  P --> O{Execução manual com deploy=true?}
  O -->|sim| E[Environment production e revisores configurados no GitHub]
  E --> W[Webhooks HTTPS do Portainer]
```

PRs não recebem segredos de produção. O checkout não persiste credenciais; o token tem leitura por padrão. Escrita de pacotes e releases permanece restrita aos respectivos jobs. A release só começa após o CI do próprio commit passar. O disparo manual fora de `main` não publica nem implanta.

## Política de bloqueio

| Controle | Bloqueio | Evidência |
| --- | --- | --- |
| Validação da esteira | Falha dos testes dos scripts, Actionlint ou ShellCheck | Logs de Pipeline validation |
| Backend | Build/testes falhando; cobertura inferior a 95%; relatório ausente | TRX e OpenCover em backend-evidence |
| Integração PostgreSQL | Falha dos testes com banco descartável | TRX; variável de conexão definida pelo CI |
| Frontend | Lint, testes existentes, build ou TypeScript falhando | Logs do job |
| npm | Vulnerabilidade alta/crítica ou erro de auditoria | frontend-evidence/npm-audit.json |
| NuGet | Vulnerabilidade alta/crítica, inclusive transitiva; erro de relatório | backend-evidence/nuget-audit.json |
| Semgrep e Opengrep | Qualquer finding das regras selecionadas; erro de scanner | sast-evidence/frontend-sast.sarif e backend-sast.sarif |
| Trivy, repositório e imagens | Qualquer vulnerabilidade alta/crítica, inclusive sem correção disponível | JSON de SCA e de imagens |
| Histórico de segredos | Detecção no histórico completo das refs obtidas pelo checkout | sca-secrets-evidence/gitleaks.sarif, com valores redigidos |
| DAST | Alerta alto; falha operacional; relatório ausente | dast-evidence, JSON e HTML por serviço |
| Gate agregado | Qualquer job obrigatório falhando, cancelado ou ignorado | Check Quality gate |

Achados médios/baixos continuam nos relatórios e precisam de triagem e PAC. Não equivalem a riscos aceitos automaticamente. Vulnerabilidades altas/críticas sem correção disponível também bloqueiam: avaliar troca da dependência ou imagem base. A política adota o critério mais estrito da segunda unidade (zero altas/críticas), sem baseline que esconda achados antigos.

Trivy e Gitleaks usam versões explícitas e validação dos checksums publicados na release. Opengrep 1.33.1 usa executável oficial com SHA-256 fixado; as Actions estão fixadas por SHA, com comentários das versões. O ZAP usa versão explícita. As regras remotas e bases de vulnerabilidade podem mudar entre execuções; pinagem das imagens por digest permanece uma melhoria possível.

## DAST e seus limites

`scripts/dast.sh` constrói as imagens do código em análise e cria uma rede e três contêineres exclusivos: PostgreSQL, API e frontend. Não publica portas no host, não recebe dados ou credenciais da OCI e remove os contêineres e volumes ao terminar.

O ZAP Baseline faz crawling e análise passiva das páginas públicas. O API Scan usa o OpenAPI da API em `Development` e executa análise ativa no banco descartável. O gate considera a severidade do JSON; o código de aviso do ZAP não é tratado como falha operacional, mas relatório ausente sempre bloqueia. Logs e relatórios são preservados inclusive quando há falha.

Limitações: não há sessão autenticada por perfil, serviço de armazenamento real ou e-mail funcional nesse ambiente. O scan não comprova segurança dos uploads, fluxos autenticados, IDOR, isolamento de instituições, recuperação de senha ou proteção de documentos. Testar esses controles com contas fictícias por perfil, sem dados reais, faz parte da auditoria complementar. Swagger em Development não representa sua exposição em produção. HTTPS e proxy deverão ser validados depois do provisionamento.

## Configurações que precisam existir no GitHub

Arquivos de workflow não ativam Branch Protection. Antes de classificar a maturidade como nível 4 ou 5, configurar e comprovar:

1. Rulesets em `main` e `develop`: PR obrigatória, pelo menos uma aprovação de outra pessoa, invalidar aprovações após novos commits, resolver conversas, exigir branch atualizada e checks obrigatórios; impedir force push e exclusão. Revisar bypass de administradores e apps.
2. Após a primeira execução, selecionar o check **Quality gate** emitido pelo CI normal como obrigatório. Confirmar seu nome exato na interface. A release reutilizável terá contexto próprio.
3. Environment `production`: permitir somente `main`, exigir revisores, impedir autoaprovação quando disponível e cadastrar os dois `PORTAINER_WEBHOOK_*` como segredos do environment. A disponibilidade dessas opções depende do plano/visibilidade do repositório.
4. Ativar Dependency Graph, alertas Dependabot e, quando disponíveis, secret scanning e push protection. O arquivo dependabot.yml agenda atualizações de npm, NuGet, Actions e Docker; não ativa essas configurações por si só.
5. Conceder leitura do repositório e do Projects aos auditores. Disponibilizar ambiente de teste separado quando houver OCI.

Revisão técnica precisa ter discussão e verificação de critérios de aceite. Aprovação obrigatória não mede a qualidade da revisão. Registrar comentário técnico, resultado dos testes e decisão do revisor.

## Publicação e implantação na OCI

O Release Please propõe a próxima versão na `main`. Quando o PR de versão é integrado, o pipeline valida o commit, constrói as imagens e publica a tag e a release. Se o pipeline falhar, distinguir versão registrada no manifesto de release efetivamente publicada: a versão no manifesto não prova que a tag ou as imagens existem.

Antes de optar por deploy: configurar VM, firewall, domínio, certificado válido e proxy; armazenamento privado; segredos externos ao Git; banco persistente com backup e restauração testada; serviços no Portainer; observabilidade e verificação de saúde. Os dois webhooks devem existir e usar HTTPS válido. Certificado inválido falha: não recolocar `curl -k`.

Se a falha for temporária, reexecutar os jobs que falharam na execução original. Isso conserva o SHA e não inclui correções feitas depois. Se o gate continuar bloqueando a versão, revisar a evidência e planejar a recuperação em PR; não criar uma tag manual nem publicar uma imagem de SHA diferente com o mesmo número de versão. O pipeline do CI deve permanecer obrigatório.

O opt-in manual `deploy` de `production.yml` usa a última release publicada e validada antes de chamar os webhooks do Portainer; não cria uma nova release. Os dois POSTs não são atômicos: se o segundo falhar, o primeiro pode já ter atualizado. Registrar os digests anteriores e os novos, verificar os dois serviços após a atualização e testar a recuperação em staging. Um webhook que respondeu não prova que a implantação funcionou.

## Evidências para entregar aos auditores

### Proxy, hosts e portas administrativas

Configure `TRUSTED_API_PROXIES` com os IPs exatos dos proxies que fazem a última conexão com a API, separados por `;`. Reserve endereços estáveis para esses proxies e confirme os endereços no ambiente antes de aplicar o Compose. O Compose de produção recusa iniciar se essa variável estiver ausente ou vazia. A API aceita `X-Forwarded-For` e `X-Forwarded-Proto` somente quando a conexão imediata vem de um IP listado; o limite de requisições usa o IP resultante dessa validação. O recurso aceita apenas um salto e não substitui o `Host`.

Em produção, `NEXT_PUBLIC_API_URL` fornece o host público para a filtragem da API. Use `ALLOWED_API_HOSTS` para listar explicitamente outros hosts legítimos, como domínios internos de monitoração. Após configurar o proxy, verifique o HTTPS, o login Google e o rate limit com duas origens autorizadas. As interfaces administrativas são acessíveis pela rede interna ou via túnel SSH. As portas públicas 80 e 443 continuam no proxy.

O Compose de produção não publica as portas do frontend e da API no host. Antes de atualizar a stack na OCI, confirme que o Nginx Proxy Manager está na rede Docker compartilhada `management-net` e usa `frontend:3000` para `/` e `backend:8080` somente para `/api/`, preservando o prefixo. Não aponte o proxy para as portas antigas da VM. O Prometheus deve usar `backend:8080` pela `observability-net`; inclua `backend` se usar uma lista explícita de hosts na API. Não publique rotas de métricas, Swagger, Hangfire ou saúde no proxy.

### Cabeçalhos no frontend, na API e na borda

O frontend emite HSTS com `max-age=63072000`, remove `X-Powered-By` e produz CSP por resposta com nonce aleatório. A API usa o mesmo HSTS somente quando o esquema efetivo é HTTPS, determinado após validar `X-Forwarded-Proto` de um proxy confiável; a política não inclui subdomínios. Kestrel não envia o cabeçalho `Server`. A CSP da API é restritiva e a CSP do Swagger só permite inline scripts em Development.

A CSP do frontend deve continuar sendo gerada pelo Next: a política contém o nonce correspondente aos scripts inline daquela resposta. Não configure uma CSP estática geral na borda, pois políticas CSP simultâneas são cumulativas e uma política sem o nonce pode bloquear scripts legítimos. Para páginas de erro geradas pelo próprio proxy, use uma política separada e restritiva aplicada somente a essas respostas.

O Compose versionado não administra o Nginx Proxy Manager da OCI. Na configuração ativa do proxy, mantenha o redirecionamento HTTP para HTTPS; configure a borda para não divulgar a versão do Nginx (`server_tokens off`); e confira se ela não acrescenta `X-Powered-By` nem uma segunda CSP. O HSTS dos serviços já usa a mesma política; se a borda também o emitir, remova o HSTS dos upstreams ou configure o proxy para não duplicá-lo. A validação do CI cobre respostas do Next (200, redirecionamento e 404), não as respostas de erro nem os cabeçalhos que o Nginx Proxy Manager acrescenta na OCI.

Não habilite `includeSubDomains` nem preload até confirmar HTTPS válido em todos os subdomínios cobertos e aprovar a mudança com a equipe. O navegador ignora HSTS recebido por HTTP. Após configurar o proxy, valide por HTTPS as respostas do frontend, API e erros gerados na borda, confira que há exatamente um HSTS e registre a versão e os digests implantados. O build e os testes locais não comprovam a configuração ativa do proxy nem o runtime que está na OCI.

### Sessão do navegador

O login local e o retorno do Google emitem uma credencial opaca em cookie `HttpOnly`, `Secure` em produção e restrito à API. A API persiste o hash da credencial no PostgreSQL, exige atividade a cada 30 minutos e encerra a sessão após oito horas. O logout revoga a credencial no banco. Alterações de senha, papel, campus/curso ou status invalidam a sessão. Os dados lidos pelo JavaScript orientam a navegação e a API não os aceita como credencial. O fluxo próprio de convite da banca e os clientes explícitos de JWT mantêm seus contratos.

Na homologação, configure frontend e API no mesmo site e a origem exata no CORS. O navegador envia um cabeçalho próprio junto com o cookie. A allowlist do CORS precisa autorizar somente a origem do Gradus Flow. Valide login local e Google, expiração, logout, uploads e downloads na mesma release. Para o rate limit, confira os endereços confiáveis do proxy na OCI e o comportamento por IP e por conta. O limite em memória é aplicado por instância.

### Assinatura de documentos pelo Gov.br

O Gradus Flow gera o PDF pelo modelo oficial e limita o preenchimento aos campos desse modelo. O download emite uma prova temporária, vinculada ao documento e ao usuário. Ao receber o PDF do Gov.br, a API verifica a versão original, a integridade da nova assinatura, o CPF cadastrado e a cadeia de confiança, inclusive a situação de revogação. Uma alteração na versão já armazenada exige baixar novamente a versão atual.

Configure `GOVBR_ROOT_CERTIFICATE_BASE64` com o certificado público da AC Raiz Gov.br em DER codificado em Base64. Use a cadeia publicada pelo [Governo Digital](https://www.gov.br/governodigital/pt-br/identidade/assinatura-eletronica/saiba-como-importar-os-certificados-do-gov-br-no-adobe-acrobat-reader). Confirme no ambiente de homologação a saída de rede para a consulta de revogação e o acesso ao chaveiro de Data Protection para os comprovantes temporários. Teste o arquivo efetivamente devolvido pelo portal Gov.br com um signatário, com assinaturas sucessivas e com examinadores externos. O CPF cadastrado precisa corresponder ao do certificado.

Para cada evidência registrar commit SHA, URL do workflow/run e artifact, data, ferramenta/versão e conclusão. Os artifacts expiram em 14 dias; exportar para o dossiê de auditoria antes disso, com acesso restrito. Relatórios podem conter caminhos, detalhes de falhas e dados sintéticos; mesmo com segredos redigidos, revisar o conteúdo antes de compartilhá-lo.

| Requisito | Evidência a obter | Situação |
| --- | --- | --- |
| Testes e segurança bloqueiam release | Run positivo e run negativo de demonstração em branch de teste | Configurado; execução no GitHub pendente |
| Cobertura mínima de 95% | OpenCover do commit avaliado | Medir no commit integrado; não presumir percentual |
| PR e revisão obrigatórias | Captura/export do ruleset + PR real revisada | Configuração e comprovação pendentes |
| SAST/SCA/segredos | SARIF/JSON + triagem dos achados | Scanners configurados; resultado real precisa ser avaliado |
| DAST automatizado temporário | Relatórios por serviço e logs de criação/limpeza | Configurado; escopo autenticado pendente |
| Rastreabilidade | Issue → branch → PR → execução → release/demo | Exige uso real pela equipe |
| Publicação multiarch | Run da release + digests e arquitetura de cada imagem | Fluxo existente preservado; nova execução pendente |
| Deploy e HTTPS | URL OCI, certificado, logs, smoke e rollback | Ambiente informado pela equipe. Anexar evidências operacionais às issues de implantação. |
| Qualidade, Wiki e Projects | Painel da ferramenta de qualidade, links e histórico | Fora da validação apenas local; verificar no GitHub |

Não atribuir automaticamente score 5. O documento exige governança efetiva e evidências de funcionamento, além do YAML.

## Plano de ação corretiva inicial

As descobertas desta seção registram a primeira inspeção e o primeiro DAST. O endurecimento posterior da aplicação, com controles implementados, validação e pendências, está nas [tasks de segurança para 11/11/2026](tasks-seguranca-2026-11-11.md). Relatórios antigos não comprovam o resultado do código posterior às correções.

| ID | Descoberta inicial | Ação | Responsável sugerido | Aceite |
| --- | --- | --- | --- | --- |
| CI-01 | npm audit, SCA e DAST permitiam falhas | Gates e relatórios sem neutralizar erro | DevSecOps | Run com achado bloqueia release |
| CI-02 | Produção não dependia do CI de segurança | Reutilizar CI antes da release | DevSecOps | Mesmo SHA em testes e release |
| CI-03 | DAST apontava para domínio público presumido | Ambiente temporário do próprio commit | DevSecOps | Scan sem acesso à produção |
| CI-04 | Webhooks ignoravam certificado TLS | Exigir HTTPS e certificado válido | DevSecOps/Infra | Certificado inválido bloqueia POST |
| GOV-01 | Proteções/revisores não comprovados localmente | Configurar e exportar rulesets | Administrador do repositório | Merge sem aprovação/check rejeitado |
| SEC-01 | Resultado do histórico de segredos desconhecido | Rodar Gitleaks, triar e rotacionar credenciais reais se detectadas | DevSecOps e donos das credenciais | Credenciais expostas revogadas; nova evidência |
| SEC-02 | Backend e imagens usam .NET 8, cujo suporte termina em 10/11/2026 | Planejar migração para LTS suportada, incluindo SDK, runtime, EF, pacotes, imagens e testes | Backend + DevSecOps | Build, testes e scans aprovados na versão suportada |
| SEC-03 | ZAP local detectou ausência de CSP e proteção contra clickjacking no frontend (risco médio) | Definir CSP compatível com Next.js e documentos, aplicar frame-ancestors/X-Frame-Options e revalidar | Frontend + DevSecOps | Testes dos fluxos e novo scan sem esses achados |
| SEC-04 | ZAP local apontou ausência de nosniff/Permissions-Policy e exposição de X-Powered-By no frontend (risco baixo) | Aplicar cabeçalhos e remover identificação desnecessária do servidor | Frontend + DevSecOps | Respostas HTTP e novo scan comprovam correção |
| SEC-05 | ZAP local recebeu HTTP 500 e indicou detalhes de erro em /api/Tcc/code/send e /api/Tcc/code/verify (risco baixo) | Reproduzir com serviços de teste completos; conferir validação, tratamento de exceções e ausência de dados sensíveis | Backend + DevSecOps | Falhas esperadas têm respostas controladas; origem confirmada e novo scan registrado |
| TEST-01 | Manter cobertura após alterações | Preservar testes existentes e ampliar cenários dos fluxos críticos | Equipe | Relatório global real ≥95% |
| OPS-01 | Validação da versão e do proxy na OCI | Anexar evidências da versão ativa, do HTTPS e do rollback às issues de infraestrutura | Responsável OCI | Ambiente e checklist operacional validados |

Criar issues reais para os itens e preencher responsáveis, sprint e links. Esta tabela não cria issues nem comprova correções em execução. Não remover histórico nem adicionar suppressions amplas para fazer um scanner passar. Falso positivo precisa de justificativa específica, revisão e prazo.

O encerramento de suporte do .NET 8 em 10/11/2026 consta na [política oficial da Microsoft](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core). A migração do framework da aplicação não foi incluída nesta mudança de esteira e precisa ser coordenada com a frente de testes. Um scan sem CVEs não comprova suporte do runtime.

## Validação local da mudança — 10/11/2026

| Verificação | Resultado observado |
| --- | --- |
| Scripts de publicação e bloqueios de segurança, Node test runner | 39 testes aprovados |
| Scripts Python de cobertura, unittest em Python 3.12 | 6 testes aprovados |
| Actionlint e ShellCheck em contêineres locais | Sem erros na validação dos workflows e scripts modificados |
| Testes existentes do frontend | 107 aprovados; lint sem erros |
| Build Linux do frontend | Build Next.js e verificação TypeScript aprovados |
| Build e testes existentes do backend, .NET 8 em contêiner | Build aprovado; 345 testes aprovados; 11 testes PostgreSQL ignorados nesta execução sem conexão de integração |
| Inicialização do ambiente DAST | API com Swagger e frontend responderam; três contêineres sem portas publicadas no host |
| ZAP Baseline do frontend e API Scan do OpenAPI | Concluídos; sem alertas altos no escopo executado; achados médios/baixos registrados no PAC |
| Falha operacional do DAST | Montagem de relatórios incompatível com Git Bash foi detectada e reprovou a etapa; após ajuste, relatórios gerados e gate executado |
| Limpeza do DAST | Os três contêineres temporários foram removidos ao terminar |

Os relatórios locais estão em `reports/dast/web.html`, `web.json`, `api.html`, `api.json` e nos logs ao lado. Essa pasta está no gitignore: contém saídas de execução, não configurações. Preservar os arquivos necessários antes de limpar o ambiente.

A validação local de DAST utilizou ZAP 2.16.1 e reaproveitou, na etapa de scan após corrigir os caminhos do Windows, as imagens construídas do mesmo código de frontend/backend. O alerta de versão desatualizada foi confirmado: a configuração final foi atualizada para ZAP 2.17.0, cuja execução no GitHub ainda está pendente. A espera do PostgreSQL também foi endurecida para exigir conexão TCP. Não confundir o resultado local com uma execução completa da configuração final no GitHub.

A execução #127 do PR #753 aprovou testes PostgreSQL, cobertura, NuGet/npm, SCA/histórico, DAST e validação da esteira. O SAST apontou zero vulnerabilidades bloqueantes, mas falhou por incompatibilidade do parser com C# 12; a troca do motor e as evidências estão em [triagem do PR](triagem-ci-pr-753.md). O DAST sem sessão autenticada não comprova ausência de falhas nos fluxos protegidos. Nenhuma imagem foi publicada e nenhum deploy OCI foi acionado nessa validação.

## Referências das ferramentas

- [Opengrep e suporte de linguagens](https://github.com/opengrep/opengrep)
- [ZAP Baseline: análise passiva e códigos de saída](https://www.zaproxy.org/docs/docker/baseline-scan/)
- [Gitleaks: varredura do Git e redação dos resultados](https://github.com/gitleaks/gitleaks)
- [Trivy: relatórios e formatos](https://trivy.dev/docs/dev/guide/configuration/reporting/)
