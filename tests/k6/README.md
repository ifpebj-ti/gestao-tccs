# Suíte de Testes de Carga e Performance com k6

Esta pasta contém a suíte de testes de carga e performance da API do **Gestão de TCCs**, desenvolvida utilizando o [Grafana k6](https://k6.io/). A estratégia geral está em [`docs/ESTRATEGIA_DE_TESTES.md`](../../docs/ESTRATEGIA_DE_TESTES.md).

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
Certifique-se de que o backend esteja em execução (via Docker Compose ou localmente) e use somente contas sintéticas locais.

Execute apenas contra ambiente local/de teste, com contas sintéticas descartáveis. Não use credenciais reais nem direcione smoke, load ou stress para produção. O compose isolado gera senhas locais aleatórias em `.env.k6.local`, ignorado pelo Git.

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

# Informe credenciais locais sem colocá-las no comando/histórico do terminal.
$env:K6_AUTH_EMAIL = 'dev-test@ifpe.edu.br'
$securePassword = Read-Host 'Senha da conta sintética local' -AsSecureString
$passwordPointer = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($securePassword)
try { $env:K6_AUTH_PASSWORD = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($passwordPointer) }
finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($passwordPointer) }
.\tests\k6\scripts\run-k6.ps1 -Scenario smoke
```

---

### Opção 2: Via Docker Diretamente

Sem necessidade de instalar qualquer dependência no seu sistema operacional:

```bash
read -r -p 'E-mail da conta sintética: ' K6_AUTH_EMAIL
read -r -s -p 'Senha da conta sintética: ' K6_AUTH_PASSWORD; printf '\n'
docker run --rm -i \
  --network gestao-tccs_back_net \
  -v "${PWD}/tests/k6:/scripts" \
  -e BASE_URL="http://gestao-backend:8080" \
  -e AUTH_EMAIL="$K6_AUTH_EMAIL" \
  -e AUTH_PASSWORD="$K6_AUTH_PASSWORD" \
  grafana/k6 run /scripts/scenarios/smoke.js
```

---

### Opção 3: Via CLI Local do k6

Caso tenha o `k6` instalado localmente (`winget install k6` ou `choco install k6`):

```bash
cd tests/k6

# Defina a URL e as credenciais sintéticas fora do repositório.
$env:BASE_URL="http://localhost:8080"
$env:AUTH_EMAIL="dev-test@ifpe.edu.br"
$securePassword = Read-Host 'Senha da conta sintética local' -AsSecureString
$passwordPointer = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($securePassword)
try { $env:AUTH_PASSWORD = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($passwordPointer) }
finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($passwordPointer) }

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

> Não use estes cenários contra produção. As senhas são geradas localmente e o banco é descartável. Não coloque dados reais nesse banco.

Na raiz do repositório, em PowerShell, gere primeiro um arquivo local ignorado pelo Git. Ele guarda valores aleatórios para banco, JWT, storage de teste, Grafana e senha do seed. Não copie esse arquivo para o repositório. Confira que o Docker Desktop local está selecionado (`docker context show`, normalmente `desktop-linux`) e depois execute:

```powershell
.\tests\k6\scripts\prepare-k6-env.ps1
$compose = @('--env-file', '.env.k6.local', '-p', 'gradus-k6-test', '-f', 'tests/k6/docker-compose.k6.yml')

# Inicia somente dependências e observabilidade isoladas.
docker compose @compose up -d postgres mailpit loki tempo prometheus grafana

# Cria o esquema e os usuários sintéticos no banco isolado.
docker compose @compose --profile tools run --build --rm migrate

# Compila e inicia a API isolada.
docker compose @compose up -d --build backend

# Executa primeiro o smoke (3 VUs por 30 segundos).
docker compose @compose run --rm k6 run /scripts/scenarios/smoke.js
```

Se já existir um banco do compose anterior, apague somente o volume `gradus-k6-test_postgres_test_data` antes de recriá-lo para que o seed aplique a senha aleatória nova. Não use `down -v`: isso também apaga os dados locais do Prometheus, Grafana e Tempo.

Abra `http://localhost:13001` e entre com usuário `admin`. A senha aleatória está no arquivo local ignorado `.env.k6.local` como `K6_GRAFANA_ADMIN_PASSWORD`. A fonte Prometheus já vem cadastrada; em **Explore**, consulte `up{job="backend"}`. O Prometheus também fica disponível em `http://localhost:19090/targets`.


Se o smoke passar, execute a carga moderada:

```powershell
docker compose @compose run --rm k6 run /scripts/scenarios/load.js
```

O teste stress de 100 VUs é diagnóstico e pode consumir bastante recurso. Antes dele, altere `K6_USER_COUNT=30` para `K6_USER_COUNT=100` em `.env.k6.local`, rode `migrate` para criar as contas adicionais e só então execute:

```powershell
docker compose @compose run --rm k6 run /scripts/scenarios/stress.js
```

O cenário `load` usa 30 contas sintéticas distintas (uma por VU); `stress` exige 100. O `setup()` espaça cada login em 7 segundos para respeitar o limite da API de 10 autenticações por IP/minuto. Isso leva cerca de 3,5 minutos no `load` e 12 minutos no `stress`, antes do período de carga. O `setupTimeout` foi ajustado para esses tempos. Um teste de carga de autenticação deve ser separado e usar uma estratégia própria.

Para parar os contêineres sem apagar os dados de teste:

```powershell
docker compose @compose down
```

Não acrescente `-v` a esse comando a menos que queira apagar os volumes exclusivos deste projeto de teste.
