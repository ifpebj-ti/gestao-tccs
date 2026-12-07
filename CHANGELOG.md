# Changelog

O Release Please atualiza este arquivo nas PRs de release. As entradas históricas preservam as notas e as datas em UTC do GitHub. O [registro manual anterior](docs/releases/changelog-legado.md) também está disponível.

## [2.17.0](https://github.com/ifpebj-ti/gestao-tccs/compare/2.16.0...2.17.0) (2026-12-01)

### Correções incorporadas na recuperação da publicação

* Reforça a autenticação e a sessão, valida convites de cadastro e restringe consultas ao escopo do usuário.
* Vincula a assinatura Gov.br ao PDF oficial e reforça a integridade dos documentos e das assinaturas.
* Valida a abertura da avaliação da defesa, a evolução das propostas e as alterações de campus, curso e semestre.
* Atualiza as dependências do frontend, do backend e da automação, incluindo `cross-spawn` e `minimatch`.
* Atualiza os pacotes OpenSSL nas imagens de publicação e mantém o deploy na OCI como operação separada.

### Features

* automatiza as releases e o changelog ([7434393](https://github.com/ifpebj-ti/gestao-tccs/commit/74343935a92dd26dac9c119c1a389d8113af0d01))
* destaca o login com google ([ab9c135](https://github.com/ifpebj-ti/gestao-tccs/commit/ab9c1358aa7e462105420cf94dfba8b3890dc24d))


### Bug Fixes

* adapta o garage para o sdk s3 v4 ([7d5a77a](https://github.com/ifpebj-ti/gestao-tccs/commit/7d5a77a4ceba908df7dee5b831d05e088fd2e491))
* ajusta a leitura do script pelo semgrep ([0a2822a](https://github.com/ifpebj-ti/gestao-tccs/commit/0a2822a2426048f49659462cef9fee40e364e280))
* atualiza o cross-spawn pra corrigir o alerta do npm ([5594be2](https://github.com/ifpebj-ti/gestao-tccs/commit/5594be26736be83fc00ccbc3a88dbaa094553994))
* atualiza o next e protege a configuracao dos containers ([22462de](https://github.com/ifpebj-ti/gestao-tccs/commit/22462dea7611537a99fefad9a2d28f45c83fb2d3))
* coloca hsts no frontend e reforca a checagem da csp ([b01020b](https://github.com/ifpebj-ti/gestao-tccs/commit/b01020ba5387b2708e79e5dca83757ed8e9b46f5))
* corrige os apontamentos do codeql ([d7a2ad0](https://github.com/ifpebj-ti/gestao-tccs/commit/d7a2ad01b95f310b843dc429c3c2e8411c290b48))
* corrige os apontamentos do codeql ([de0affb](https://github.com/ifpebj-ti/gestao-tccs/commit/de0affbb9e9810ed9b1d4432d0de55c19dd48139))
* deixa as portas do frontend e da api so na rede interna ([a015e73](https://github.com/ifpebj-ti/gestao-tccs/commit/a015e73132bda23080f462046b71d871f77e7299))
* fixa a action do app do github pelo sha ([097ec13](https://github.com/ifpebj-ti/gestao-tccs/commit/097ec13003ff7cd2402ef2193af953190e366a44))
* limita paginacao da listagem de usuarios ([d78b3b0](https://github.com/ifpebj-ti/gestao-tccs/commit/d78b3b0c1ee0b6bb29098c1711796e365bb38e58))
* limita paginacao da listagem de usuarios ([9b16cb9](https://github.com/ifpebj-ti/gestao-tccs/commit/9b16cb99cf228f5e4b65795b6caf37f5875f0ddc))
* persiste auditoria das operacoes administrativas ([806bfd0](https://github.com/ifpebj-ti/gestao-tccs/commit/806bfd05ace0817e36753a85ecab6889cde85850))
* persiste auditoria das operacoes administrativas ([274152e](https://github.com/ifpebj-ti/gestao-tccs/commit/274152e7bd3ef86e354100a82afced53382138e2))
* protege assinaturas e acesso aos dados do tcc ([ffec5a0](https://github.com/ifpebj-ti/gestao-tccs/commit/ffec5a0d655b760b1b8d9e9625808f48e60efb6f))
* publica as correções da auditoria e do next.js ([38de8f5](https://github.com/ifpebj-ti/gestao-tccs/commit/38de8f549be7c02f7ce12959f68b2a6aa19ca13b))
* reforça a segurança do frontend e da infraestrutura ([5513bb5](https://github.com/ifpebj-ti/gestao-tccs/commit/5513bb51586d14b978a0aeb5f72abe0d8b66a10b))
* resolve pendencias tecnicas da auditoria ([fc1f5b2](https://github.com/ifpebj-ti/gestao-tccs/commit/fc1f5b21d63443698a1515d0a6ca603894181745))
* restringe alteracao de perfil e status de usuario ([407a33e](https://github.com/ifpebj-ti/gestao-tccs/commit/407a33ec43b693b7a00168fb710b3e84bb30f4ab))
* restringe alteracao de perfil e status de usuario ([c4b02b6](https://github.com/ifpebj-ti/gestao-tccs/commit/c4b02b60ac0c3fe0ea6f674a3181454ba34da6cf))
* usa o app do github pra automatizar as releases ([4f08875](https://github.com/ifpebj-ti/gestao-tccs/commit/4f0887583afe05fbca69a9f582ef777aaa14e7ec))
* vincula consulta de assinaturas pendentes ao usuario autenticado ([3d53d82](https://github.com/ifpebj-ti/gestao-tccs/commit/3d53d82ebec7c85ba324c4888506029fc14a4249))
* vincula consulta de assinaturas pendentes ao usuario autenticado ([2e3677d](https://github.com/ifpebj-ti/gestao-tccs/commit/2e3677d0463b0cb5090f7b4677ce86cc6639a078))

## [2.16.0](https://github.com/ifpebj-ti/gestao-tccs/releases/tag/2.16.0) - 2026-11-23

Release automatically generated from the request #865
Type of change: nova-feature-refactor

Images published:
- ghcr.io/ifpebj-ti/gestaotccs-backend:2.16.0
- ghcr.io/ifpebj-ti/gestaotccs-frontend:2.16.0


### What's Changed
* docs: reorganiza documentação geral de segurança da aplicação by @alexiaduartt in https://github.com/ifpebj-ti/gestao-tccs/pull/854
* docs: atualiza e reorganiza o README do projeto by @alexiaduartt in https://github.com/ifpebj-ti/gestao-tccs/pull/855
* feat: destaca o login com google by @alexiaduartt in https://github.com/ifpebj-ti/gestao-tccs/pull/865


**Full Changelog**: https://github.com/ifpebj-ti/gestao-tccs/compare/2.15.1...2.16.0

---

## [2.15.1](https://github.com/ifpebj-ti/gestao-tccs/releases/tag/2.15.1) - 2026-11-18

Release automatically generated from the request #853
Type of change: bug-fix

Images published:
- ghcr.io/ifpebj-ti/gestaotccs-backend:2.15.1
- ghcr.io/ifpebj-ti/gestaotccs-frontend:2.15.1


### What's Changed
* feat: implementa responsividade mobile-first nos layouts base e autenticacao by @Vih007 in https://github.com/ifpebj-ti/gestao-tccs/pull/837
* Develop by @Vih007 in https://github.com/ifpebj-ti/gestao-tccs/pull/849
* fix(frontend): exclude dev dependencies from runtime image by @Vih007 in https://github.com/ifpebj-ti/gestao-tccs/pull/850
* Develop by @Vih007 in https://github.com/ifpebj-ti/gestao-tccs/pull/851
* Fix/frontend runtime prod deps by @Vih007 in https://github.com/ifpebj-ti/gestao-tccs/pull/852
* fix(frontend): inclui dependências de produção no runtime multiarquitetura by @Vih007 in https://github.com/ifpebj-ti/gestao-tccs/pull/853


**Full Changelog**: https://github.com/ifpebj-ti/gestao-tccs/compare/2.15.0...2.15.1

---

## [2.15.0](https://github.com/ifpebj-ti/gestao-tccs/releases/tag/2.15.0) - 2026-11-16

Release automatically generated from the request #835
Type of change: nova-feature-refactor

Images published:
- ghcr.io/ifpebj-ti/gestaotccs-backend:2.15.0
- ghcr.io/ifpebj-ti/gestaotccs-frontend:2.15.0


### What's Changed
* chore: configura autenticacao Google por ambiente by @Vih007 in https://github.com/ifpebj-ti/gestao-tccs/pull/828
* feat: restringe login Google a contas locais elegiveis by @Vih007 in https://github.com/ifpebj-ti/gestao-tccs/pull/829
* feat: implementa fluxo de autenticacao Google no backend by @Vih007 in https://github.com/ifpebj-ti/gestao-tccs/pull/830
* feat: adiciona botao entrar com Google na tela de login by @Vih007 in https://github.com/ifpebj-ti/gestao-tccs/pull/831
* fix: preserva fluxos de primeiro acesso e criacao de senha no login Google by @Vih007 in https://github.com/ifpebj-ti/gestao-tccs/pull/832
* feat: integra retorno do login Google a sessao do frontend by @Vih007 in https://github.com/ifpebj-ti/gestao-tccs/pull/833
* test: adiciona testes para o fluxo de autenticacao Google by @Vih007 in https://github.com/ifpebj-ti/gestao-tccs/pull/834
* feat: entrega fluxo completo de autenticacao via Google OAuth/OIDC by @Vih007 in https://github.com/ifpebj-ti/gestao-tccs/pull/835


**Full Changelog**: https://github.com/ifpebj-ti/gestao-tccs/compare/2.14.0...2.15.0

---

## [2.14.0](https://github.com/ifpebj-ti/gestao-tccs/releases/tag/2.14.0) - 2026-11-15

Release automatically generated from the request #824
Type of change: nova-feature-refactor

Images published:
- ghcr.io/ifpebj-ti/gestaotccs-backend:2.14.0
- ghcr.io/ifpebj-ti/gestaotccs-frontend:2.14.0


### What's Changed
* docs: sincroniza changelog com as releases publicadas by @alexiaduartt in https://github.com/ifpebj-ti/gestao-tccs/pull/822
* chore(deps): migra backend para .NET 10 e consolida atualizações compatíveis by @alexiaduartt in https://github.com/ifpebj-ti/gestao-tccs/pull/823
* chore(deps): publica migração para .NET 10 e atualizações compatíveis do frontend by @alexiaduartt in https://github.com/ifpebj-ti/gestao-tccs/pull/824


**Full Changelog**: https://github.com/ifpebj-ti/gestao-tccs/compare/2.13.5...2.14.0

---

## [2.13.5](https://github.com/ifpebj-ti/gestao-tccs/releases/tag/2.13.5) - 2026-11-15

Release automatically generated from the request #821
Type of change: bug-fix

Images published:
- ghcr.io/ifpebj-ti/gestaotccs-backend:2.13.5
- ghcr.io/ifpebj-ti/gestaotccs-frontend:2.13.5


### What's Changed
* docs: atualiza changelog com a release 2.13.4 by @alexiaduartt in https://github.com/ifpebj-ti/gestao-tccs/pull/819
* fix(ci): corrige artefatos dos testes ARM64 e prepara changelog para PR manual by @alexiaduartt in https://github.com/ifpebj-ti/gestao-tccs/pull/820
* fix(ci): publica correção dos artefatos ARM64 e atualização manual do changelog by @alexiaduartt in https://github.com/ifpebj-ti/gestao-tccs/pull/821


**Full Changelog**: https://github.com/ifpebj-ti/gestao-tccs/compare/2.13.4...2.13.5

---

## [2.13.4](https://github.com/ifpebj-ti/gestao-tccs/releases/tag/2.13.4) - 2026-11-15

Release automatically generated from the request #818
Type of change: bug-fix

Images published:
- ghcr.io/ifpebj-ti/gestaotccs-backend:2.13.4
- ghcr.io/ifpebj-ti/gestaotccs-frontend:2.13.4


### What's Changed
* fix(ci): sincroniza changelog e reforça segurança das imagens candidatas by @alexiaduartt in https://github.com/ifpebj-ti/gestao-tccs/pull/811
* fix(ci): publica sincronização do changelog e reforça segurança das imagens candidatas by @alexiaduartt in https://github.com/ifpebj-ti/gestao-tccs/pull/818


**Full Changelog**: https://github.com/ifpebj-ti/gestao-tccs/compare/2.13.3...2.13.4

---

## [2.13.3](https://github.com/ifpebj-ti/gestao-tccs/releases/tag/2.13.3) - 2026-11-14

Release automatically generated from the request #799
Type of change: bug-fix

Images published:
- ghcr.io/ifpebj-ti/gestaotccs-backend:2.13.3
- ghcr.io/ifpebj-ti/gestaotccs-frontend:2.13.3


### What's Changed
* chore(deps): organiza Dependabot e consolida atualizações do frontend by @alexiaduartt in https://github.com/ifpebj-ti/gestao-tccs/pull/797
* chore(deps): consolida atualizações das GitHub Actions by @alexiaduartt in https://github.com/ifpebj-ti/gestao-tccs/pull/798
* fix(deps): integra atualizações do frontend e das GitHub Actions by @alexiaduartt in https://github.com/ifpebj-ti/gestao-tccs/pull/799


**Full Changelog**: https://github.com/ifpebj-ti/gestao-tccs/compare/2.13.2...2.13.3

---

## [2.13.2](https://github.com/ifpebj-ti/gestao-tccs/releases/tag/2.13.2) - 2026-11-13

Release automatically generated from the request #796
Type of change: bug-fix

Images published:
- ghcr.io/ifpebj-ti/gestaotccs-backend:2.13.2
- ghcr.io/ifpebj-ti/gestaotccs-frontend:2.13.2


### What's Changed
* fix(ci): atualiza badge por PR para respeitar branches protegidas by @alexiaduartt in https://github.com/ifpebj-ti/gestao-tccs/pull/795
* fix(ci): adapta atualização do badge à proteção da main by @alexiaduartt in https://github.com/ifpebj-ti/gestao-tccs/pull/796


**Full Changelog**: https://github.com/ifpebj-ti/gestao-tccs/compare/2.13.1...2.13.2

---

## [2.13.1](https://github.com/ifpebj-ti/gestao-tccs/releases/tag/2.13.1) - 2026-11-13

Release automatically generated from the request #789
Type of change: bug-fix

Images published:
- ghcr.io/ifpebj-ti/gestaotccs-backend:2.13.1
- ghcr.io/ifpebj-ti/gestaotccs-frontend:2.13.1


### What's Changed
* fix(ci): usa cobertura aprovada no CI para atualizar o badge by @alexiaduartt in https://github.com/ifpebj-ti/gestao-tccs/pull/785
* docs: adiciona política de segurança e guia de contribuição by @alexiaduartt in https://github.com/ifpebj-ti/gestao-tccs/pull/788
* fix(ci): corrige badge de cobertura e integra documentação de segurança by @alexiaduartt in https://github.com/ifpebj-ti/gestao-tccs/pull/789


**Full Changelog**: https://github.com/ifpebj-ti/gestao-tccs/compare/2.13.0...2.13.1

---

## [2.13.0](https://github.com/ifpebj-ti/gestao-tccs/releases/tag/2.13.0) - 2026-11-13

Release automatically generated from the request #756
Type of change: nova-feature-refactor

Images published:
- ghcr.io/ifpebj-ti/gestaotccs-backend:2.13.0
- ghcr.io/ifpebj-ti/gestaotccs-frontend:2.13.0


### What's Changed
* feat(infra): prepara publicacao multiplataforma controlada by @alexiaduartt in https://github.com/ifpebj-ti/gestao-tccs/pull/698
* chore: integra preparacao multiplataforma para OCI by @alexiaduartt in https://github.com/ifpebj-ti/gestao-tccs/pull/699
* feat: implementa modal de agendamento de banca com examinadores internos e externos (#678) by @Vih007 in https://github.com/ifpebj-ti/gestao-tccs/pull/706
* feat: organiza avisos e avaliações pendentes na área da banca (#679) by @Vih007 in https://github.com/ifpebj-ti/gestao-tccs/pull/708
* fix: corrige bloqueio de TCCs por anexos opcionais de afastamento e substituição (#684) by @Vih007 in https://github.com/ifpebj-ti/gestao-tccs/pull/707
* feat: direciona convites e notificacoes conforme tipo de examinador (#681) by @Vih007 in https://github.com/ifpebj-ti/gestao-tccs/pull/709
* feat: aprimora fluxo de agendamento e gestao da banca pelo orientador by @Vih007 in https://github.com/ifpebj-ti/gestao-tccs/pull/711
* feat: aprimora interfaces da coordenação e padroniza e-mails do Gradus Flow by @alexiaduartt in https://github.com/ifpebj-ti/gestao-tccs/pull/719
* feat(email): adiciona convite de calendário iCal e atalhos de agenda nos e-mails de defesa  by @Vih007 in https://github.com/ifpebj-ti/gestao-tccs/pull/720
* chore: garante cobertura mínima de 90% em casos de uso críticos by @Vih007 in https://github.com/ifpebj-ti/gestao-tccs/pull/722
* chore: garante cobertura mínima de 90% no lote de assinaturas e documentos by @Vih007 in https://github.com/ifpebj-ti/gestao-tccs/pull/736
* chore: garante cobertura de 100% no modulo de Usuarios e Autenticacao by @Vih007 in https://github.com/ifpebj-ti/gestao-tccs/pull/750
* test(lote4): eleva cobertura de testes unitarios em bancas, workflow e cadastros by @Vih007 in https://github.com/ifpebj-ti/gestao-tccs/pull/752
* feat: reforça a segurança e a esteira de CI/CD by @alexiaduartt in https://github.com/ifpebj-ti/gestao-tccs/pull/753
* feat: integra melhorias de frontend, segurança e CI/CD à main by @alexiaduartt in https://github.com/ifpebj-ti/gestao-tccs/pull/756


**Full Changelog**: https://github.com/ifpebj-ti/gestao-tccs/compare/2.12.0...2.13.0

---

## [2.12.0](https://github.com/ifpebj-ti/gestao-tccs/releases/tag/2.12.0) - 2026-11-02

Release automatically generated from the request #688
Type of change: nova-feature-refactor

Images published:
- ghcr.io/ifpebj-ti/gestaotccs-backend:2.12.0
- ghcr.io/ifpebj-ti/gestaotccs-frontend:2.12.0


### What's Changed
* feat(infra): valida AMD64 e ARM64 para preparacao da OCI by @alexiaduartt in https://github.com/ifpebj-ti/gestao-tccs/pull/687
* feat(infra): prepara validacao AMD64 e ARM64 para OCI by @alexiaduartt in https://github.com/ifpebj-ti/gestao-tccs/pull/688


**Full Changelog**: https://github.com/ifpebj-ti/gestao-tccs/compare/2.11.1...2.12.0

---

## [2.11.1](https://github.com/ifpebj-ti/gestao-tccs/releases/tag/2.11.1) - 2026-11-01

Release automatically generated from the request #685
Type of change: bug-fix

Images published:
- ghcr.io/ifpebj-ti/gestaotccs-backend:2.11.1
- ghcr.io/ifpebj-ti/gestaotccs-frontend:2.11.1


### What's Changed
* feat: migra armazenamento de MinIO para Garage (S3-compatible) by @Vih007 in https://github.com/ifpebj-ti/gestao-tccs/pull/631
* feat: implementa CRUD hierárquico de Campus e Cursos com UI expansível by @Vih007 in https://github.com/ifpebj-ti/gestao-tccs/pull/632
* feat: implementa gerenciamento e vinculo de semestres letivos aos tccs by @Vih007 in https://github.com/ifpebj-ti/gestao-tccs/pull/634
* feat: vincula automaticamente novos tccs ao semestre letivo ativo by @Vih007 in https://github.com/ifpebj-ti/gestao-tccs/pull/638
* feat: reformula o fluxo de autenticacao (login, autocadastro e recuperacao de senha) by @alexiaduartt in https://github.com/ifpebj-ti/gestao-tccs/pull/645
* feat: reformula o cadastro de proposta de tcc e padroniza os botoes do sistema by @alexiaduartt in https://github.com/ifpebj-ti/gestao-tccs/pull/646
* feat: adiciona filtro por semestre letivo na listagem de tccs by @Vih007 in https://github.com/ifpebj-ti/gestao-tccs/pull/648
* feat: aprimora interface e fluxos de conta, propostas e assinaturas by @alexiaduartt in https://github.com/ifpebj-ti/gestao-tccs/pull/660
* feat: ativa etapa 6 de finalizacao e prazo de 30 dias pos-defesa by @Vih007 in https://github.com/ifpebj-ti/gestao-tccs/pull/664
* feat: implementa upload da versao final e confirmacao de capa dura by @Vih007 in https://github.com/ifpebj-ti/gestao-tccs/pull/665
* feat: implementa encaminhamento e homologacao da biblioteca para conclusao do tcc by @Vih007 in https://github.com/ifpebj-ti/gestao-tccs/pull/666
* feat: implementa fundacao, modelagem e templates dos anexos V e IX by @Vih007 in https://github.com/ifpebj-ti/gestao-tccs/pull/672
* feat: implementa solicitacao de substituicao de orientador pelo estudante by @Vih007 in https://github.com/ifpebj-ti/gestao-tccs/pull/673
* feat: implementa solicitacao de afastamento de orientacao pelo docente by @Vih007 in https://github.com/ifpebj-ti/gestao-tccs/pull/674
* feat: implementa coleta de assinaturas, ciencia e notificacao para coordenação by @Vih007 in https://github.com/ifpebj-ti/gestao-tccs/pull/675
* feat: implementa homologacao e efetivacao da substituicao pela coordenacao by @Vih007 in https://github.com/ifpebj-ti/gestao-tccs/pull/676
* feat: vincula examinadores internos a usuarios cadastrados by @Vih007 in https://github.com/ifpebj-ti/gestao-tccs/pull/682
* Develop by @alexiaduartt in https://github.com/ifpebj-ti/gestao-tccs/pull/683
* fix: corrige vulnerabilidades e prepara nova release by @alexiaduartt in https://github.com/ifpebj-ti/gestao-tccs/pull/685


**Full Changelog**: https://github.com/ifpebj-ti/gestao-tccs/compare/2.11.0...2.11.1

---

## [2.11.0](https://github.com/ifpebj-ti/gestao-tccs/releases/tag/2.11.0) - 2026-09-30

Release automatically generated from the request #
Type of change: nova-feature-refactor

Images published:
- ghcr.io/ifpebj-ti/gestaotccs-backend:2.11.0
- ghcr.io/ifpebj-ti/gestaotccs-frontend:2.11.0


### What's Changed
* docs: criação e estruturação do CHANGELOG.md do repositório by @alexiaduartt in https://github.com/ifpebj-ti/gestao-tccs/pull/612
* chore(governance): padronizar definicao de labels nos templates de issue by @alexiaduartt in https://github.com/ifpebj-ti/gestao-tccs/pull/613
* chore(governance): padronizar definicao de labels nos templates de issue by @alexiaduartt in https://github.com/ifpebj-ti/gestao-tccs/pull/614
* feat: implementa gerenciamento da fila de assinaturas e bloqueio de botoes (#582) by @Vih007 in https://github.com/ifpebj-ti/gestao-tccs/pull/615
* feat/fluxo-proposta-discente by @alexiaduartt in https://github.com/ifpebj-ti/gestao-tccs/pull/619
* feat: adiciona upload do TCC, envio de e-mail com anexo e templates de documentos by @Vih007 in https://github.com/ifpebj-ti/gestao-tccs/pull/620
* feat: adiciona selecao de campus no cadastro e anexa tcc no agendamento by @Vih007 in https://github.com/ifpebj-ti/gestao-tccs/pull/625
* fix: envio de emails para examinadores da banca e correcoes de compilacao by @Vih007 in https://github.com/ifpebj-ti/gestao-tccs/pull/626
* fix: corrige variaveis na ata de entrega e automatiza regras do parecer final by @Vih007 in https://github.com/ifpebj-ti/gestao-tccs/pull/627
* feat: reformula as interfaces finais de banca para alunos e examinadores by @Vih007 in https://github.com/ifpebj-ti/gestao-tccs/pull/628
* release: atualiza main com as alterações da branch develop by @Vih007 in https://github.com/ifpebj-ti/gestao-tccs/pull/629


**Full Changelog**: https://github.com/ifpebj-ti/gestao-tccs/compare/2.10.0...2.11.0

---

## [2.10.0](https://github.com/ifpebj-ti/gestao-tccs/releases/tag/2.10.0) - 2026-09-22

Release automatically generated from the request #609
Type of change: nova-feature-refactor

Images published:
- ghcr.io/ifpebj-ti/gestaotccs-backend:2.10.0
- ghcr.io/ifpebj-ti/gestaotccs-frontend:2.10.0


### What's Changed
* Feature/580 tela avaliacao by @Vih007 in https://github.com/ifpebj-ti/gestao-tccs/pull/607
* Feature/579 conclusao defesa by @Vih007 in https://github.com/ifpebj-ti/gestao-tccs/pull/606
* feat(#581): implementa fluxo integrado de avaliação, geração de PDFs e assinatura da banca by @Vih007 in https://github.com/ifpebj-ti/gestao-tccs/pull/608
* feat/unificação esteira release sistema by @alexiaduartt in https://github.com/ifpebj-ti/gestao-tccs/pull/609


**Full Changelog**: https://github.com/ifpebj-ti/gestao-tccs/compare/2.9.3...2.10.0

---

## [2.9.3](https://github.com/ifpebj-ti/gestao-tccs/releases/tag/2.9.3) - 2026-09-19

Release automatically generated from the request #604
Type of change: bug-fix

---

## [2.9.2](https://github.com/ifpebj-ti/gestao-tccs/releases/tag/2.9.2) - 2025-12-02

Release automatically generated from the request #541
Type of change: bug-fix


### What's Changed
* fix: erro reenvio convites tcc by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/541


**Full Changelog**: https://github.com/ifpebj-ti/gestao-tccs/compare/2.9.1...2.9.2

---

## [2.9.1](https://github.com/ifpebj-ti/gestao-tccs/releases/tag/2.9.1) - 2025-12-02

Release automatically generated from the request #540
Type of change: bug-fix


### What's Changed
* fix: erro unit test by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/540


**Full Changelog**: https://github.com/ifpebj-ti/gestao-tccs/compare/2.9.0...2.9.1

---

## [2.9.0](https://github.com/ifpebj-ti/gestao-tccs/releases/tag/2.9.0) - 2025-12-02

Release automatically generated from the request #539
Type of change: nova-feature-refactor


### What's Changed
* feat: adicionando edição tcc, correção auto preenchimento e criação … by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/536
* Feat/edit info tcc by @Marih935 in https://github.com/ifpebj-ti/gestao-tccs/pull/537
* feat: add studentId to document fetching and signature handling in pe… by @Marih935 in https://github.com/ifpebj-ti/gestao-tccs/pull/538
* feat edicao de tcc by @Marih935 in https://github.com/ifpebj-ti/gestao-tccs/pull/539


**Full Changelog**: https://github.com/ifpebj-ti/gestao-tccs/compare/2.8.11...2.9.0

---

## [2.8.11](https://github.com/ifpebj-ti/gestao-tccs/releases/tag/2.8.11) - 2025-11-21

Release automatically generated from the request #535
Type of change: bug-fix

---

## [2.8.10](https://github.com/ifpebj-ti/gestao-tccs/releases/tag/2.8.10) - 2025-11-20

Release automatically generated from the request #532
Type of change: bug-fix


### What's Changed
* fix: seeds para tipos de documentos by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/532


**Full Changelog**: https://github.com/ifpebj-ti/gestao-tccs/compare/2.8.9...2.8.10

---

## [2.8.9](https://github.com/ifpebj-ti/gestao-tccs/releases/tag/2.8.9) - 2025-11-20

Release automatically generated from the request #528
Type of change: bug-fix


### What's Changed
* feat: adicionando status inicial para dev-test by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/527
* feat: alterações docker compose by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/528


**Full Changelog**: https://github.com/ifpebj-ti/gestao-tccs/compare/2.8.8...2.8.9

---

## [2.8.8](https://github.com/ifpebj-ti/gestao-tccs/releases/tag/2.8.8) - 2025-11-20

Release automatically generated from the request #526
Type of change: bug-fix


### What's Changed
* fix: corrigindo problema da busca de documento by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/525
* Develop by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/526


**Full Changelog**: https://github.com/ifpebj-ti/gestao-tccs/compare/2.8.7...2.8.8

---

## [2.8.7](https://github.com/ifpebj-ti/gestao-tccs/releases/tag/2.8.7) - 2025-11-20

Release automatically generated from the request #523
Type of change: bug-fix


### What's Changed
* feat: adicionando ajustes para usuário tipo dev-test, ajustando busca… by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/520
* Develop by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/521
* fix: corrindo erro de build by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/522
* Develop by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/523


**Full Changelog**: https://github.com/ifpebj-ti/gestao-tccs/compare/2.8.6...2.8.7

---

## [2.8.6](https://github.com/ifpebj-ti/gestao-tccs/releases/tag/2.8.6) - 2025-11-20

Release automatically generated from the request #517
Type of change: bug-fix

---

## [2.8.5](https://github.com/ifpebj-ti/gestao-tccs/releases/tag/2.8.5) - 2025-11-19

Release automatically generated from the request #506
Type of change: bug-fix

---

## [2.8.4](https://github.com/ifpebj-ti/gestao-tccs/releases/tag/2.8.4) - 2025-11-19

Release automatically generated from the request #505
Type of change: bug-fix


### What's Changed
* fix: corrigindo erro minio by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/505


**Full Changelog**: https://github.com/ifpebj-ti/gestao-tccs/compare/2.8.3...2.8.4

---

## [2.8.3](https://github.com/ifpebj-ti/gestao-tccs/releases/tag/2.8.3) - 2025-11-19

Release automatically generated from the request #504
Type of change: bug-fix


### What's Changed
* fix: erro minio by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/503
* Develop by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/504


**Full Changelog**: https://github.com/ifpebj-ti/gestao-tccs/compare/2.8.2...2.8.3

---

## [2.8.2](https://github.com/ifpebj-ti/gestao-tccs/releases/tag/2.8.2) - 2025-11-19

Release automatically generated from the request #502
Type of change: bug-fix

---

## [2.8.1](https://github.com/ifpebj-ti/gestao-tccs/releases/tag/2.8.1) - 2025-11-19

Release automatically generated from the request #500
Type of change: bug-fix


### What's Changed
* fix: erro certificado minio by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/500


**Full Changelog**: https://github.com/ifpebj-ti/gestao-tccs/compare/2.8.0...2.8.1

---

## [2.8.0](https://github.com/ifpebj-ti/gestao-tccs/releases/tag/2.8.0) - 2025-11-19

Release automatically generated from the request #499
Type of change: nova-feature-refactor

---

## [2.7.0](https://github.com/ifpebj-ti/gestao-tccs/releases/tag/2.7.0) - 2025-11-05

Release automatically generated from the request #488
Type of change: nova-feature-refactor

---

## [2.6.0](https://github.com/ifpebj-ti/gestao-tccs/releases/tag/2.6.0) - 2025-11-05

Release automatically generated from the request #487
Type of change: nova-feature-refactor


### What's Changed
* Feat/test user by @Marih935 in https://github.com/ifpebj-ti/gestao-tccs/pull/485
* feat test user logic by @Marih935 in https://github.com/ifpebj-ti/gestao-tccs/pull/487


**Full Changelog**: https://github.com/ifpebj-ti/gestao-tccs/compare/2.5.1...2.6.0

---

## [2.5.1](https://github.com/ifpebj-ti/gestao-tccs/releases/tag/2.5.1) - 2025-11-04

Release automatically generated from the request #484
Type of change: bug-fix

---

## [2.5.0](https://github.com/ifpebj-ti/gestao-tccs/releases/tag/2.5.0) - 2025-10-15

Release automatically generated from the request #478
Type of change: nova-feature-refactor

---

## [2.4.2](https://github.com/ifpebj-ti/gestao-tccs/releases/tag/2.4.2) - 2025-10-08

Release automatically generated from the request #467
Type of change: bug-fix


### What's Changed
* fix: add Authorization header to user registration request by @Marih935 in https://github.com/ifpebj-ti/gestao-tccs/pull/466
* fix: add Authorization header to user registration request by @Marih935 in https://github.com/ifpebj-ti/gestao-tccs/pull/467


**Full Changelog**: https://github.com/ifpebj-ti/gestao-tccs/compare/2.4.1...2.4.2

---

## [2.4.1](https://github.com/ifpebj-ti/gestao-tccs/releases/tag/2.4.1) - 2025-10-03

Release automatically generated from the request #465
Type of change: bug-fix


### What's Changed
* feat: adicionando logs no console by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/465


**Full Changelog**: https://github.com/ifpebj-ti/gestao-tccs/compare/2.4.0...2.4.1

---

## [2.4.0](https://github.com/ifpebj-ti/gestao-tccs/releases/tag/2.4.0) - 2025-10-03

Release automatically generated from the request #464
Type of change: nova-feature-refactor


### What's Changed
* Refactor/logs by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/463
* Develop by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/464


**Full Changelog**: https://github.com/ifpebj-ti/gestao-tccs/compare/2.3.0...2.4.0

---

## [2.3.0](https://github.com/ifpebj-ti/gestao-tccs/releases/tag/2.3.0) - 2025-10-01

Release automatically generated from the request #462
Type of change: nova-feature-refactor


### What's Changed
* Feat/version component by @Marih935 in https://github.com/ifpebj-ti/gestao-tccs/pull/460
* fix: profile watch functionality and conditional rendering for SIAPE … by @Marih935 in https://github.com/ifpebj-ti/gestao-tccs/pull/461
* Feat Version Component by @Marih935 in https://github.com/ifpebj-ti/gestao-tccs/pull/462


**Full Changelog**: https://github.com/ifpebj-ti/gestao-tccs/compare/2.2.0...2.3.0

---

## [2.2.0](https://github.com/ifpebj-ti/gestao-tccs/releases/tag/2.2.0) - 2025-09-27

Release automatically generated from the request #456
Type of change: nova-feature-refactor


### What's Changed
* Feat/auto format CPF by @Marih935 in https://github.com/ifpebj-ti/gestao-tccs/pull/455
* Feat/ auto format CPF by @Marih935 in https://github.com/ifpebj-ti/gestao-tccs/pull/456


**Full Changelog**: https://github.com/ifpebj-ti/gestao-tccs/compare/2.1.10...2.2.0

---

## [2.1.10](https://github.com/ifpebj-ti/gestao-tccs/releases/tag/2.1.10) - 2025-09-26

Release automatically generated from the request #454
Type of change: bug-fix


### What's Changed
* feat: adicionando correção url front by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/454


**Full Changelog**: https://github.com/ifpebj-ti/gestao-tccs/compare/2.1.9...2.1.10

---

## [2.1.9](https://github.com/ifpebj-ti/gestao-tccs/releases/tag/2.1.9) - 2025-09-26

Release automatically generated from the request #453
Type of change: bug-fix


### What's Changed
* feat: add url front to templates links by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/453


**Full Changelog**: https://github.com/ifpebj-ti/gestao-tccs/compare/2.1.8...2.1.9

---

## [2.1.8](https://github.com/ifpebj-ti/gestao-tccs/releases/tag/2.1.8) - 2025-09-26

Release automatically generated from the request #452
Type of change: bug-fix


### What's Changed
* adicionando diretório templates no dockerfile by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/452


**Full Changelog**: https://github.com/ifpebj-ti/gestao-tccs/compare/2.1.7...2.1.8

---

## [2.1.7](https://github.com/ifpebj-ti/gestao-tccs/releases/tag/2.1.7) - 2025-09-26

Release automatically generated from the request #451
Type of change: bug-fix


### What's Changed
* explorando erros email part 3 by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/451


**Full Changelog**: https://github.com/ifpebj-ti/gestao-tccs/compare/2.1.6...2.1.7

---

## [2.1.6](https://github.com/ifpebj-ti/gestao-tccs/releases/tag/2.1.6) - 2025-09-26

Release automatically generated from the request #450
Type of change: bug-fix


### What's Changed
* explorando erros email part 2 by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/450


**Full Changelog**: https://github.com/ifpebj-ti/gestao-tccs/compare/2.1.5...2.1.6

---

## [2.1.5](https://github.com/ifpebj-ti/gestao-tccs/releases/tag/2.1.5) - 2025-09-26

Release automatically generated from the request #449
Type of change: bug-fix


**Full Changelog**: https://github.com/ifpebj-ti/gestao-tccs/compare/2.1.4...2.1.5

---

## [2.1.4](https://github.com/ifpebj-ti/gestao-tccs/releases/tag/2.1.4) - 2025-09-26

Release automatically generated from the request #449
Type of change: bug-fix


### What's Changed
* explore erro send email by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/449


**Full Changelog**: https://github.com/ifpebj-ti/gestao-tccs/compare/2.1.1...2.1.4

---

## [2.1.3](https://github.com/ifpebj-ti/gestao-tccs/releases/tag/2.1.3) - 2025-09-25

Release automatically generated from the request #448
Type of change: bug-fix


### What's Changed
* fix: update email validation to allow only IFPE domain by @Marih935 in https://github.com/ifpebj-ti/gestao-tccs/pull/447
* fix schema new user by @Marih935 in https://github.com/ifpebj-ti/gestao-tccs/pull/448


**Full Changelog**: https://github.com/ifpebj-ti/gestao-tccs/compare/2.1.0...2.1.3

---

## [2.1.2](https://github.com/ifpebj-ti/gestao-tccs/releases/tag/2.1.2) - 2025-09-25

Release automatically generated from the request #448
Type of change: bug-fix


### What's Changed
* fix: update email validation to allow only IFPE domain by @Marih935 in https://github.com/ifpebj-ti/gestao-tccs/pull/447
* fix schema new user by @Marih935 in https://github.com/ifpebj-ti/gestao-tccs/pull/448


**Full Changelog**: https://github.com/ifpebj-ti/gestao-tccs/compare/2.1.0...2.1.2

---

## [2.1.1](https://github.com/ifpebj-ti/gestao-tccs/releases/tag/2.1.1) - 2025-09-24

Release automatically generated from the request #448
Type of change: bug-fix


### What's Changed
* fix: update email validation to allow only IFPE domain by @Marih935 in https://github.com/ifpebj-ti/gestao-tccs/pull/447
* fix schema new user by @Marih935 in https://github.com/ifpebj-ti/gestao-tccs/pull/448


**Full Changelog**: https://github.com/ifpebj-ti/gestao-tccs/compare/2.1.0...2.1.1

---

## [2.1.0](https://github.com/ifpebj-ti/gestao-tccs/releases/tag/2.1.0) - 2025-09-17

Release automatically generated from the request #443
Type of change: nova-feature-refactor


### What's Changed
* Feat/fill pdf by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/442
* Develop by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/443


**Full Changelog**: https://github.com/ifpebj-ti/gestao-tccs/compare/2.0.1...2.1.0

---

## [2.0.1](https://github.com/ifpebj-ti/gestao-tccs/releases/tag/2.0.1) - 2025-08-30

Release automatically generated from the request #441
Type of change: bug-fix


### What's Changed
* corrigindo problemas back by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/441


**Full Changelog**: https://github.com/ifpebj-ti/gestao-tccs/compare/2.0.0...2.0.1

---

## [2.0.0](https://github.com/ifpebj-ti/gestao-tccs/releases/tag/2.0.0) - 2025-07-17

Release automatically generated from the request #440
Type of change: novo-marco

---

## [1.6.1](https://github.com/ifpebj-ti/gestao-tccs/releases/tag/1.6.1) - 2025-07-13

Release automatically generated from the request #438
Type of change: outros

---

## [1.6.0](https://github.com/ifpebj-ti/gestao-tccs/releases/tag/1.6.0) - 2025-07-13

Release automatically generated from the request #428
Type of change: nova-feature-refactor


### What's Changed
* Fix/workflow by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/421
* Fix/banking register logic fixed by @Marih935 in https://github.com/ifpebj-ti/gestao-tccs/pull/422
* Fix/workflow by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/423
* Feat/add schedule tcc presentation by @Marih935 in https://github.com/ifpebj-ti/gestao-tccs/pull/424
* Chore/ajustes by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/425
* Feat/pending signatures list by @Marih935 in https://github.com/ifpebj-ti/gestao-tccs/pull/426
* feat: add next-runtime-env by @Marih935 in https://github.com/ifpebj-ti/gestao-tccs/pull/427
* Adicionando sonarqube e badge de testes | ajustes back e integracao front by @davidalmd in https://github.com/ifpebj-ti/gestao-tccs/pull/428


**Full Changelog**: https://github.com/ifpebj-ti/gestao-tccs/compare/1.5.1...1.6.0

---

## [1.5.1](https://github.com/ifpebj-ti/gestao-tccs/releases/tag/1.5.1) - 2025-07-08

Release automatically generated from the request #420
Type of change: bug-fix


### What's Changed
* corrigindo problema dos testes na pipeline by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/412
* testando pipeline by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/413
* Atualizar o WeatherForecastController.cs by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/414
* Atualizar o Dockerfile by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/415
* feat: corrigindo criação de banca by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/416
* feat: corrigindo criação de banca by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/417
* Merge pull request #417 from ifpebj-ti/fix/create-banking by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/418
* feat: corrigindo testes by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/419
* Develop by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/420


**Full Changelog**: https://github.com/ifpebj-ti/gestao-tccs/compare/1.4.0...1.5.1

---

## [1.5.0](https://github.com/ifpebj-ti/gestao-tccs/releases/tag/1.5.0) - 2025-07-08

Release automatically generated from the request #411
Type of change: nova-feature-refactor


### What's Changed
* Feat/students tcc view by @Marih935 in https://github.com/ifpebj-ti/gestao-tccs/pull/383
* Feat/add tests by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/386
* feat: adicionando testes na pipeline by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/404
* Feat/tcc cancellation request and approve by @Marih935 in https://github.com/ifpebj-ti/gestao-tccs/pull/408
* Feat/register banking and details tcc refator by @Marih935 in https://github.com/ifpebj-ti/gestao-tccs/pull/409
* Fix/use tcc datails correct endoint name by @Marih935 in https://github.com/ifpebj-ti/gestao-tccs/pull/410
* Develop by @davidalmd in https://github.com/ifpebj-ti/gestao-tccs/pull/411


**Full Changelog**: https://github.com/ifpebj-ti/gestao-tccs/compare/1.3.0...1.5.0

---

## [1.4.0](https://github.com/ifpebj-ti/gestao-tccs/releases/tag/1.4.0) - 2025-07-08

Release automatically generated from the request #411
Type of change: nova-feature-refactor


### What's Changed
* Feat/students tcc view by @Marih935 in https://github.com/ifpebj-ti/gestao-tccs/pull/383
* Feat/add tests by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/386
* feat: adicionando testes na pipeline by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/404
* Feat/tcc cancellation request and approve by @Marih935 in https://github.com/ifpebj-ti/gestao-tccs/pull/408
* Feat/register banking and details tcc refator by @Marih935 in https://github.com/ifpebj-ti/gestao-tccs/pull/409
* Fix/use tcc datails correct endoint name by @Marih935 in https://github.com/ifpebj-ti/gestao-tccs/pull/410
* Develop by @davidalmd in https://github.com/ifpebj-ti/gestao-tccs/pull/411


**Full Changelog**: https://github.com/ifpebj-ti/gestao-tccs/compare/1.3.0...1.4.0

---

## [1.3.0](https://github.com/ifpebj-ti/gestao-tccs/releases/tag/1.3.0) - 2025-07-06

Release automatically generated from the request #385
Type of change: nova-feature-refactor

---

## [1.2.5](https://github.com/ifpebj-ti/gestao-tccs/releases/tag/1.2.5) - 2025-06-17

Release automatically generated from the request #343
Type of change: bug-fix


### What's Changed
* Feat/signatures page by @Marih935 in https://github.com/ifpebj-ti/gestao-tccs/pull/332
* Refactor/add button loading by @Marih935 in https://github.com/ifpebj-ti/gestao-tccs/pull/333
* feat: adicionando modificações lógicas no workflow, assinaturas pende… by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/334
* Develop by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/335
* Feature/tccs info by @davidalmd in https://github.com/ifpebj-ti/gestao-tccs/pull/337
* fix: update API URL paths by removing redundant '/api' segment by @Marih935 in https://github.com/ifpebj-ti/gestao-tccs/pull/338
* Develop by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/339
* refactor: restructure ongoing TCCs components and update routing logic by @Marih935 in https://github.com/ifpebj-ti/gestao-tccs/pull/340
* Develop by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/341
* fix: wrap TccTabs component in Suspense for better loading handling by @Marih935 in https://github.com/ifpebj-ti/gestao-tccs/pull/342
* Develop by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/343


**Full Changelog**: https://github.com/ifpebj-ti/gestao-tccs/compare/1.2.3...1.2.5

---

## [1.2.4](https://github.com/ifpebj-ti/gestao-tccs/releases/tag/1.2.4) - 2025-06-17

Release automatically generated from the request #343
Type of change: bug-fix


### What's Changed
* Feat/signatures page by @Marih935 in https://github.com/ifpebj-ti/gestao-tccs/pull/332
* Refactor/add button loading by @Marih935 in https://github.com/ifpebj-ti/gestao-tccs/pull/333
* feat: adicionando modificações lógicas no workflow, assinaturas pende… by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/334
* Develop by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/335
* Feature/tccs info by @davidalmd in https://github.com/ifpebj-ti/gestao-tccs/pull/337
* fix: update API URL paths by removing redundant '/api' segment by @Marih935 in https://github.com/ifpebj-ti/gestao-tccs/pull/338
* Develop by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/339
* refactor: restructure ongoing TCCs components and update routing logic by @Marih935 in https://github.com/ifpebj-ti/gestao-tccs/pull/340
* Develop by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/341
* fix: wrap TccTabs component in Suspense for better loading handling by @Marih935 in https://github.com/ifpebj-ti/gestao-tccs/pull/342
* Develop by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/343


**Full Changelog**: https://github.com/ifpebj-ti/gestao-tccs/compare/1.2.3...1.2.4

---

## [1.2.3](https://github.com/ifpebj-ti/gestao-tccs/releases/tag/1.2.3) - 2025-06-15

Release automatically generated from the request #331
Type of change: bug-fix


### What's Changed
* feat: adicionando cors com ip publico by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/331


**Full Changelog**: https://github.com/ifpebj-ti/gestao-tccs/compare/1.2.1...1.2.3

---

## [1.2.2](https://github.com/ifpebj-ti/gestao-tccs/releases/tag/1.2.2) - 2025-06-15

Release automatically generated from the request #330
Type of change: bug-fix


### What's Changed
* Develop by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/323
* Develop by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/324
* chore: alterando pipeline by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/325
* chore: alterando pipeline by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/326
* chore: alterando pipeline definitivo by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/327
* fix: alterando pipeline definitivo pt 2 by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/328
* fix: alterando pipeline definitivo pt 3 by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/329
* feat:adicionando cors e prefixo no controller by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/330


**Full Changelog**: https://github.com/ifpebj-ti/gestao-tccs/compare/1.2.0...1.2.2

---

## [1.2.1](https://github.com/ifpebj-ti/gestao-tccs/releases/tag/1.2.1) - 2025-06-15

Release automatically generated from the request #330
Type of change: bug-fix


### What's Changed
* Develop by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/323
* Develop by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/324
* chore: alterando pipeline by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/325
* chore: alterando pipeline by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/326
* chore: alterando pipeline definitivo by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/327
* fix: alterando pipeline definitivo pt 2 by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/328
* fix: alterando pipeline definitivo pt 3 by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/329
* feat:adicionando cors e prefixo no controller by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/330


**Full Changelog**: https://github.com/ifpebj-ti/gestao-tccs/compare/1.2.0...1.2.1

---

## [1.2.0](https://github.com/ifpebj-ti/gestao-tccs/releases/tag/1.2.0) - 2025-06-15

Release automatically generated from the request #322
Type of change: nova-feature-refactor


### What's Changed
* Feat/add observability by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/315
* Feat/add observability by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/319
* Feat/add observability by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/321
* Develop by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/322


**Full Changelog**: https://github.com/ifpebj-ti/gestao-tccs/compare/1.1.0...1.2.0

---

## [1.1.0](https://github.com/ifpebj-ti/gestao-tccs/releases/tag/1.1.0) - 2025-06-14

Release automatically generated from the request #317
Type of change: nova-feature-refactor


### What's Changed
* Develop by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/317


**Full Changelog**: https://github.com/ifpebj-ti/gestao-tccs/compare/1.0.2...1.1.0

---

## [1.0.2](https://github.com/ifpebj-ti/gestao-tccs/releases/tag/1.0.2) - 2025-06-11

Release automatically generated from the request #304
Type of change: bug-fix


### What's Changed
* Update Dockerfile by @davidalmd in https://github.com/ifpebj-ti/gestao-tccs/pull/300
* Update Dockerfile by @davidalmd in https://github.com/ifpebj-ti/gestao-tccs/pull/301
* pipeline: acaba pelo amor de Deus by @davidalmd in https://github.com/ifpebj-ti/gestao-tccs/pull/302
* pipeline: acaba pelo amor de Deus2 by @davidalmd in https://github.com/ifpebj-ti/gestao-tccs/pull/303
* pipeline: acaba pelo amor de Deus3 by @davidalmd in https://github.com/ifpebj-ti/gestao-tccs/pull/304


**Full Changelog**: https://github.com/ifpebj-ti/gestao-tccs/compare/1.0.1...1.0.2

---

## [1.0.1](https://github.com/ifpebj-ti/gestao-tccs/releases/tag/1.0.1) - 2025-06-11

Release automatically generated from the request #299
Type of change: bug-fix


### What's Changed
* pipeline: testando gatilho apenas para o backend by @davidalmd in https://github.com/ifpebj-ti/gestao-tccs/pull/297
* pipeline: testando gatilho apenas para o frontend by @davidalmd in https://github.com/ifpebj-ti/gestao-tccs/pull/298
* pipeline: testando ultimo gatilho by @davidalmd in https://github.com/ifpebj-ti/gestao-tccs/pull/299


**Full Changelog**: https://github.com/ifpebj-ti/gestao-tccs/compare/1.0.0...1.0.1

---

## [1.0.0](https://github.com/ifpebj-ti/gestao-tccs/releases/tag/1.0.0) - 2025-06-11

Release automatically generated from the request #296
Type of change: novo-marco


### What's Changed
* Feat/middleware protection for verify access code by @Marih935 in https://github.com/ifpebj-ti/gestao-tccs/pull/198
* Feat/header component by @Marih935 in https://github.com/ifpebj-ti/gestao-tccs/pull/202
* feat: implement dynamic breadcrumb component with navigation support by @Marih935 in https://github.com/ifpebj-ti/gestao-tccs/pull/204
* Fix/header component right file by @Marih935 in https://github.com/ifpebj-ti/gestao-tccs/pull/205
* feat: add CardHome component with customizable properties by @Marih935 in https://github.com/ifpebj-ti/gestao-tccs/pull/207
* Feat/home page by @Marih935 in https://github.com/ifpebj-ti/gestao-tccs/pull/208
* fix: update @radix-ui/react-slot to version 1.2.3 by @Marih935 in https://github.com/ifpebj-ti/gestao-tccs/pull/209
* Feat/add tcc by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/212
* Feat/new tcc page and integration by @Marih935 in https://github.com/ifpebj-ti/gestao-tccs/pull/223
* Feat/improve create user by @davidalmd in https://github.com/ifpebj-ti/gestao-tccs/pull/225
* Develop by @davidalmd in https://github.com/ifpebj-ti/gestao-tccs/pull/226
* feat: adicionando orientador ao tcc by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/238
* Feat/auto register integration by @Marih935 in https://github.com/ifpebj-ti/gestao-tccs/pull/263
* feat: implement TCC code verification functionality with form and val… by @Marih935 in https://github.com/ifpebj-ti/gestao-tccs/pull/264
* Feat/add tcc in progress by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/265
* Feature/devops improvements by @davidalmd in https://github.com/ifpebj-ti/gestao-tccs/pull/266
* feat: add new user registration form with validation and update schema by @Marih935 in https://github.com/ifpebj-ti/gestao-tccs/pull/278
* Feat/routes protection by @Marih935 in https://github.com/ifpebj-ti/gestao-tccs/pull/282
* Feat/send pending signature by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/283
* refactor: update user registration flow to use cookies for token stor… by @Marih935 in https://github.com/ifpebj-ti/gestao-tccs/pull/289
* Feat/tccs in progress scren and integration by @Marih935 in https://github.com/ifpebj-ti/gestao-tccs/pull/290
* Feat/not found and not allowed pages by @Marih935 in https://github.com/ifpebj-ti/gestao-tccs/pull/291
* Feature/tccs info by @davidalmd in https://github.com/ifpebj-ti/gestao-tccs/pull/292
* Develop by @davidalmd in https://github.com/ifpebj-ti/gestao-tccs/pull/293
* Update production.yml by @davidalmd in https://github.com/ifpebj-ti/gestao-tccs/pull/294
* pipeline: ativando gatilho para back e front by @davidalmd in https://github.com/ifpebj-ti/gestao-tccs/pull/296


**Full Changelog**: https://github.com/ifpebj-ti/gestao-tccs/compare/v0.1.0...1.0.0

---

## [v0.1.0](https://github.com/ifpebj-ti/gestao-tccs/releases/tag/v0.1.0) - 2025-05-20

### What's Changed
* feat: adicionando inicializacao dos projetos by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/53
* adicionando inicialização do projeto by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/54
* Merge pull request #54 from ifpebj-ti/develop by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/55
* Merge pull request #55 from ifpebj-ti/main by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/56
* feat: adicionando dockerfiles e docker-compose by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/57
* Develop by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/58
* choose: alterando docker compose by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/70
* Develop by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/71
* choose: alterando estrutura dockerfile e dockercompose by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/72
* atualizando branch develop e testando pipeline by @davidalmd in https://github.com/ifpebj-ti/gestao-tccs/pull/73
* Develop by @davidalmd in https://github.com/ifpebj-ti/gestao-tccs/pull/74
* Merge pull request #74 from ifpebj-ti/develop by @davidalmd in https://github.com/ifpebj-ti/gestao-tccs/pull/75
* Merge pull request #74 from ifpebj-ti/develop by @davidalmd in https://github.com/ifpebj-ti/gestao-tccs/pull/76
* testing development pipeline by @davidalmd in https://github.com/ifpebj-ti/gestao-tccs/pull/77
* Develop to main by @davidalmd in https://github.com/ifpebj-ti/gestao-tccs/pull/78
* Feat/login page by @Marih935 in https://github.com/ifpebj-ti/gestao-tccs/pull/135
* Feat/alert component by @Marih935 in https://github.com/ifpebj-ti/gestao-tccs/pull/136
* feat: add FirstAccess page and enhance Login page with redirection by @Marih935 in https://github.com/ifpebj-ti/gestao-tccs/pull/137
* feat: implement AutoRegister page with form inputs by @Marih935 in https://github.com/ifpebj-ti/gestao-tccs/pull/138
* Feat/new password page by @Marih935 in https://github.com/ifpebj-ti/gestao-tccs/pull/139
* Feat/forgot password page by @Marih935 in https://github.com/ifpebj-ti/gestao-tccs/pull/140
* feat: adicionando dominios, criando migrations, configurando extensions by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/141
* feat: adicionando novas configurações by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/142
* feat: adicionando integração com gmail by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/143
* Feat/add serilog integration by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/146
* Feat/user features by @davidalmd in https://github.com/ifpebj-ti/gestao-tccs/pull/153
* Feat/login integration by @Marih935 in https://github.com/ifpebj-ti/gestao-tccs/pull/154
* Feat/first access integration by @Marih935 in https://github.com/ifpebj-ti/gestao-tccs/pull/155
* fix: changed first access hooks and schema to verify access code for … by @Marih935 in https://github.com/ifpebj-ti/gestao-tccs/pull/156
* Feat/forgot password integration by @Marih935 in https://github.com/ifpebj-ti/gestao-tccs/pull/157
* Feat/new password integration by @Marih935 in https://github.com/ifpebj-ti/gestao-tccs/pull/158
* Develop by @Devzando in https://github.com/ifpebj-ti/gestao-tccs/pull/159

### New Contributors
* @Devzando made their first contribution in https://github.com/ifpebj-ti/gestao-tccs/pull/53
* @davidalmd made their first contribution in https://github.com/ifpebj-ti/gestao-tccs/pull/73
* @Marih935 made their first contribution in https://github.com/ifpebj-ti/gestao-tccs/pull/135

**Full Changelog**: https://github.com/ifpebj-ti/gestao-tccs/commits/v0.1.0
