# Suíte de Testes de Carga e Performance com k6

Esta pasta contém a suíte de testes de carga e performance da API do **Gestão de TCCs**, desenvolvida utilizando o [Grafana k6](https://k6.io/).

---

## 📁 Estrutura de Diretórios

```text
tests/k6/
├── config/
│   ├── environments.js     # Configurações de baseURL, timeouts e credenciais
│   └── thresholds.js       # Definição dos limites de aceitação (SLOs/SLAs)
├── flows/
│   ├── auth.flow.js        # Fluxo de login e geração de Bearer Token
│   ├── catalog.flow.js     # Consulta de semestres ativos e assinaturas pendentes
│   ├── home.flow.js        # Consulta à tela inicial e cards de resumo
│   └── tcc.flow.js         # Listagem de TCCs, workflow e avaliações pendentes
├── scenarios/
│   ├── smoke.js            # Teste de fumaça, 3 VUs por 30s
│   ├── load.js             # Teste de carga, ramp-up até 30 VUs por 1min45s
│   └── stress.js           # Teste diagnóstico, ramp-up até 100 VUs por 2min
├── scripts/
│   └── run-k6.ps1          # Script PowerShell para execução automatizada
└── README.md               # Esta documentação
```

---

## 🚀 Como Executar

### Pré-requisito
Certifique-se de que o backend esteja em execução (via Docker Compose ou localmente).

Execute apenas contra ambiente local/de teste, com contas sintéticas descartáveis. Não use credenciais reais nem direcione smoke, load ou stress para produção. Os cenários `load` e `stress` usam contas distintas criadas pelo seed de desenvolvimento.

---

### Opção 1: Via Script PowerShell Automatizado (Recomendado)

O script detecta se você possui o `k6` instalado no sistema. Se não possuir, ele utiliza a imagem oficial `grafana/k6` conectando diretamente à rede do Docker Compose (`gestao-tccs_back_net`):

```powershell
# Executar Smoke Test (~100 reqs)
.\tests\k6\scripts\run-k6.ps1

# Executar Load Test (~1.000 reqs)
.\tests\k6\scripts\run-k6.ps1 -Scenario load

# Executar Stress Test (até 100 VUs / estresse máximo)
.\tests\k6\scripts\run-k6.ps1 -Scenario stress

# Customizar a URL da API ou credenciais
.\tests\k6\scripts\run-k6.ps1 -Scenario smoke -Email "dev-test@ifpe.edu.br" -Password "Senha@123"
```

---

### Opção 2: Via Docker Diretamente

Sem necessidade de instalar qualquer dependência no seu sistema operacional:

```bash
docker run --rm -i \
  --network gestao-tccs_back_net \
  -v "${PWD}/tests/k6:/scripts" \
  -e BASE_URL="http://gestao-backend:8080" \
  -e AUTH_EMAIL="dev-test@ifpe.edu.br" \
  -e AUTH_PASSWORD="Senha@123" \
  grafana/k6 run /scripts/scenarios/smoke.js
```

---

### Opção 3: Via CLI Local do k6

Caso tenha o `k6` instalado localmente (`winget install k6` ou `choco install k6`):

```bash
cd tests/k6

# Definir variáveis de ambiente (opcional, utiliza valores padrão se omitido)
$env:BASE_URL="http://localhost:8080"

# Executar cenário de fumaça
k6 run scenarios/smoke.js

# Executar cenário de carga
k6 run scenarios/load.js

# Gerar resumo bruto para anexar ao relatório e facilitar a reprodução
k6 run --summary-export load-summary.json scenarios/load.js
```

---

## 🎯 Limiares de Aceite (*Thresholds*)

Os testes utilizam as seguintes métricas de sucesso configuradas em `config/thresholds.js`:

* **Taxa de erro (`http_req_failed`):**
  * Smoke: `< 1%`
  * Load: `< 2%`
* **Tempo de resposta (`http_req_duration`):**
  * `p(90) < 500ms`
  * `p(95) < 1000ms`
  * `p(99) < 2000ms`

* **Verificações funcionais (`checks`):** taxa acima de 99% em smoke e load.
* **Stress diagnóstico:** `http_req_failed < 5%`, `p(95) < 3000ms` e checks acima de 99%; ultrapassar esses limites significa que o cenário chegou a uma degradação que deve ser documentada.

O volume de requisições depende da duração das iterações e do tempo de resposta; volumes observados em execuções anteriores não são metas garantidas pelo número de VUs. O cenário stress é diagnóstico. A falha de seus thresholds indica degradação sob estresse e não deve ser apresentada como aprovação do SLO de carga normal.

---

## 🧩 Adicionando Novos Cenários

Para adicionar uma nova rota ou fluxo:
1. Adicione a função da requisição dentro da pasta `flows/`.
2. Importe-a no cenário desejado em `scenarios/`.
3. Ajuste os tempos de espera (`sleep`) para representar o comportamento real dos usuários.

---

## Execução isolada com métricas locais

Use este compose para executar o k6 contra um backend e um banco descartáveis. Ele cria uma rede e volumes próprios; os serviços publicados ficam limitados a `127.0.0.1`. O Grafana deste stack é independente do Grafana da VM e não monitora produção.

> Não use estes cenários contra produção. As credenciais do seed são públicas e exclusivas para desenvolvimento/teste. Não coloque dados reais nesse banco.

Na raiz do repositório, em PowerShell, confira primeiro que o Docker está usando o daemon local (`docker context show` deve retornar `default`) e que os serviços locais do projeto não estão ativos nas mesmas portas. Depois execute:

```powershell
$compose = @('-p', 'gradus-k6-test', '-f', 'tests/k6/docker-compose.k6.yml')

# Inicia somente dependências e observabilidade isoladas.
docker compose @compose up -d postgres mailpit loki tempo prometheus grafana

# Cria o esquema e os usuários sintéticos no banco isolado.
docker compose @compose --profile tools run --build --rm migrate

# Compila e inicia a API isolada.
docker compose @compose up -d --build backend

# Executa primeiro o smoke (3 VUs por 30 segundos).
docker compose @compose run --rm k6 run /scripts/scenarios/smoke.js
```

Abra `http://localhost:13001` e entre com `admin` / `k6_test_only_grafana_password`. A fonte Prometheus já vem cadastrada; em **Explore**, consulte `up{job="backend"}` e depois a latência p95 usada neste README. O Prometheus também fica disponível em `http://localhost:19090/targets`.

Se o smoke passar, execute a carga moderada:

```powershell
docker compose @compose run --rm k6 run /scripts/scenarios/load.js
```

O teste stress de 100 VUs é diagnóstico e pode consumir bastante recurso. Só o execute depois de avaliar a capacidade disponível:

```powershell
docker compose @compose run --rm k6 run /scripts/scenarios/stress.js
```

Os cenários `load` e `stress` autenticam contas sintéticas distintas no `setup()` e distribuem os tokens entre os VUs, para que o limite por usuário não seja concentrado numa única identidade. O `setup()` faz até 10 logins no início de cada execução; aguarde pelo menos um minuto entre execuções se o rate limit de autenticação bloquear novas tentativas. Um teste de carga de autenticação deve ser separado e usar uma estratégia própria.

Para parar os contêineres sem apagar os dados de teste:

```powershell
docker compose @compose down
```

Não acrescente `-v` a esse comando a menos que queira apagar os volumes exclusivos deste projeto de teste.
