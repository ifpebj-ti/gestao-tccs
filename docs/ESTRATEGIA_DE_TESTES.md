# Estratégia de Testes — Gestão de TCCs (GradusFlow)

Este documento descreve a **Estratégia de Testes** adotada pelo projeto **Gestão de TCCs**, atendendo aos requisitos de qualidade, segurança e infraestrutura da 2ª Unidade do Projeto Integrador.

---

## 1. 🎯 O que será testado

O escopo de testes cobre as funcionalidades e regras de negócio de maior criticidade para a integridade acadêmica e operacional do sistema:

1. **Gestão de Bancas e Defesas:**
   - Agendamento de bancas com validação de datas, locais e links;
   - Lançamento de notas individuais e pareceres (Aprovado, Aprovado com Ressalvas, Reprovado);
   - Cálculo automático de médias ponderadas/finais e transição de estado da apresentação;
   - Acesso de avaliadores externos via código de acesso temporário.

2. **Assinaturas Digitais e Documentos Oficiais:**
   - Coleta de assinaturas eletrônicas de alunos, orientadores e coordenação;
   - Carimbo de data/hora, geração e armazenamento dos PDFs assinados (Atas, Fichas de Avaliação e Termos);
   - Notificações de pendências por e-mail e listagem por perfil logado.

3. **Workflow e Máquina de Estados do TCC:**
   - Transição sequencial entre etapas: _Proposta_ ➔ _Organização_ ➔ _Desenvolvimento_ ➔ _Apresentação/Banca_ ➔ _Finalização e Biblioteca_;
   - Bloqueio de avanço quando houver pendências de documentação ou assinaturas.

4. **Usuários, Perfis e Autenticação:**
   - Auto-cadastro com validação de e-mails institucionais `@ifpe.edu.br` e unicidade de CPF/matrícula;
   - Controle de acesso baseado em papéis (_Role-Based Access Control - RBAC_);
   - Busca de orientadores disponíveis.

5. **Performance e Concorrência:**
   - Capacidade de resposta da API sob carga de múltiplos usuários simultâneos (cenários de _smoke_ e _load_).

---

## 2. 🧱 Quais tipos de testes serão usados

Adotamos o modelo da **Pirâmide de Testes**, combinando três níveis complementares:

```text
       / \
      /   \      Testes de Carga / Performance (k6)
     /     \     -> Concorrência até 30 VUs, resiliência e medição de latência
    /-------\
   /         \   Testes de Integração (xUnit + Kestrel / PostgreSQL)
  /           \  -> Endpoints HTTP reais, binding, EF Core e migrações no banco
 /-------------\
/               \ Testes Unitários (xUnit + NSubstitute)
----------------- -> Lógica de UseCases, regras de negócio e validações isoladas
```

### A. Testes Unitários

- **Localização:** `backend/gestaotcc.Test/UseCases/` e `Factories/`
- **Ferramentas:** `xUnit`, `NSubstitute` (para isolamento com _Mocks_), `FluentAssertions`.
- **Padrão:** AAA (_Arrange, Act, Assert_).
- **Características:** Rápidos, determinísticos, sem efeito colateral em banco de dados ou rede externa.

### B. Testes de Integração

- **Localização:** `backend/gestaotcc.Test/Integration/`
- **Banco de Dados Real:** `ProposalPostgresTests.cs` executa migrações reais do Entity Framework no PostgreSQL, criando esquemas dinâmicos para validação de integridade referencial e persistência.
- **Endpoints Web API:** `MyProfileEndpointTests.cs`, `ProposalParticipantsEndpointTests.cs` e `TccFilesEndpointTests.cs` sobem instâncias do servidor Kestrel com `HttpClient` real para validar _pipeline HTTP_, _model binding_, autorização por _claims_ e serialização JSON.

### C. Testes de Carga e Performance

- **Localização:** `tests/k6/`
- **Ferramentas:** Grafana `k6` executado via container Docker ou CLI local.
- **Cenários:**
  - `smoke.js`: 3 VUs por 30s para validar rapidamente os fluxos principais.
  - `load.js`: ramp-up até 30 VUs, com duração total de 1min45s, usando uma conta sintética por VU.
  - `stress.js`: ramp-up até 100 VUs para diagnóstico do ponto de ruptura, também com contas distintas; não representa aprovação sob carga normal.
- **Autenticação do teste:** o compose isolado gera senhas locais aleatórias em `.env.k6.local`, ignorado pelo Git. O seed aceita uma senha de desenvolvimento configurável; nenhuma credencial de produção ou valor fixo de acesso é necessário nos arquivos do k6.
- **Limitação de taxa:** como a API permite até 10 logins por IP a cada minuto, o `setup()` espaça as autenticações. A preparação das identidades leva cerca de 3,5 minutos no load e 12 minutos no stress, antes da janela de carga.
- **Interpretação:** thresholds são critérios de aceitação da execução, não um SLA de produção. Smoke aprovado não demonstra capacidade máxima; essa conclusão exige carga sustentada e análise dos resultados.
- **Evidência de execução:** resultados locais de smoke, load e stress diagnóstico, além de smoke/load no staging isolado da VM com métricas do backend, estão registrados em [`tests/k6/RELATORIO_EXECUCAO.md`](../tests/k6/RELATORIO_EXECUCAO.md). O relatório descreve a limitação da análise de gargalos e não declara correlação individual entre métricas, logs e traces.

---

## 3. 🚦 Quais testes são obrigatórios antes de PR

Para que qualquer Pull Request (PR) seja aceito e incorporado à branch principal (`main` ou `develop`), os seguintes critérios de aceite (_Definition of Done_) são mandatários:

1. **Execução Local Prévia:** O desenvolvedor deve rodar `dotnet test` localmente com 100% de sucesso antes de abrir a PR.
2. **Esteira de CI/CD (GitHub Actions):**
   - O workflow de CI é acionado automaticamente em cada abertura ou atualização de PR;
   - Executa `dotnet build` e `dotnet test`;
   - Se qualquer teste falhar, o merge é **automaticamente bloqueado**.
3. **Não Regressão:** Nenhuma funcionalidade ou teste existente pode ser quebrado ou desativado.
4. **Desempenho:** Executar `smoke` antes de PRs que alterem endpoints críticos. Executar `load` antes de release ou mudança relevante de capacidade; `stress` é diagnóstico e pode falhar seus thresholds ao encontrar o ponto de ruptura.

---

## 4. 📈 Meta de Cobertura

Em conformidade com a **Seção 14.2.5** do documento do Projeto Integrador:

- **Meta estabelecida pelo edital:** **> 90%** de cobertura nos componentes e fluxos críticos.
- **Critério de Avaliação:** A cobertura não é tratada apenas como um índice quantitativo, mas sim pela proteção efetiva das regras de negócio de alta criticidade (bancas, notas, assinaturas e autorização).
- **Ferramenta de Aferição:** `coverlet.collector` integrado ao runtime do .NET Core.

---

## 5. 💻 Como executar os testes

### 5.1 Testes Unitários e de Integração

Execução de toda a suíte de testes do backend:

```powershell
# Executar todos os testes
dotnet test backend/gestaotcc.Test/gestaotcc.Test.csproj

# Executar com relatório de cobertura detalhado
dotnet test backend/gestaotcc.Test/gestaotcc.Test.csproj --collect:"XPlat Code Coverage"
```

Execução de um módulo específico (exemplo: Bancas):

```powershell
dotnet test backend/gestaotcc.Test/gestaotcc.Test.csproj --filter "FullyQualifiedName~EvaluateTcc"
```

### 5.2 Testes de Carga com k6

Com o ambiente em execução (via Docker Compose ou local):

```powershell
# Executar Smoke Test (validação rápida)
.\tests\k6\scripts\run-k6.ps1

# Executar Load Test (concorrência gradual até 30 usuários)
.\tests\k6\scripts\run-k6.ps1 -Scenario load
```

---

## 6. 📊 Como ler os resultados

### 6.1 Resultados do `dotnet test`

Ao término da execução no console:

```text
Passed!  - Failed:     0, Passed:   142, Skipped:    0, Total:   142, Duration: 2.4 s
```

- **Passed:** Quantidade de asserções atendidas com sucesso.
- **Failed:** Deve ser impreterivelmente **0**. Qualquer falha indica regressão ou quebra de contrato.
- **Code Coverage Report:** O arquivo `coverage.cobertura.xml` gerado na pasta `TestResults/` detalha a porcentagem de linhas (_line rate_) e ramificações (_branch rate_) cobertas.

### 6.2 Resultados do `k6`

O relatório do k6 apresenta o quadro consolidado:

- **`checks_succeeded`:** Percentual de validações funcionais aceitas (threshold: **acima de 99%** em smoke e load; stress registra a degradação no ponto de ruptura).
- **`http_req_failed`:** Taxa de erros HTTP 4xx/5xx (meta: **< 1%** no smoke e **< 2%** no load).
- **`http_req_duration`:** Smoke: `p(95) < 1000ms`. Load: `p(90) < 500ms`, `p(95) < 1000ms` e `p(99) < 2000ms`.
  - `p(95)`: percentil 95; 95% das requisições devem concluir em até esse tempo.

Os limites executáveis estão centralizados em `tests/k6/config/thresholds.js`. Se qualquer threshold falhar, a execução reprova; uma taxa baixa de erros HTTP não compensa latência acima do SLO.
