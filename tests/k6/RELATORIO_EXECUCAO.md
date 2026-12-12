# Relatório de execução dos testes K6

**Data:** 11/12/2026  
**Código:** branch `chore/publica-testes-k6-e-estrategia`, commit local `f3cbeea`  
**Ambiente:** Docker Desktop local; API compilada do checkout atual; PostgreSQL 15 descartável; K6 0.54.0; contas sintéticas. O Compose usado foi `gradus-k6-test-clean`, com redes e volumes separados da stack de produção. Nenhuma URL, dado ou credencial da VM foi usada.

## Resultados

| Cenário | Carga | Requisições HTTP | Checks | Falhas HTTP | Latência p95 | Resultado |
|---|---:|---:|---:|---:|---:|---|
| Smoke | 3 VUs por 30 s | 187 | 281/281 (100%) | 0/187 (0%) | 488 ms | Aprovado |
| Load | rampa até 30 VUs; 1min45s | 3.408 | 5.127/5.127 (100%) | 0/3.408 (0%) | 66 ms | Aprovado |
| Stress diagnóstico | rampa até 100 VUs; 2 min | 6.214 | 9.407/9.418 (99,88%) | 10/6.214 (0,16%) | 3,48 s | Limite de latência excedido |

O load completou 563 iterações, com 10,22 requisições/s. O stress chegou a 100 VUs e completou 991 iterações; outras 54 foram interrompidas no encerramento gracioso, enquanto havia requisições lentas em andamento. O setup autenticou 30 contas para o load e 100 para o stress. A espera de 7 segundos entre logins respeita o limitador da API; por isso a preparação do stress levou cerca de 12 minutos, fora da janela de carga.

## Execução no staging isolado da VM (12/12/2026)

Smoke e carga foram executados pelo container K6 da stack `gradus-k6-vm-staging`, contra o backend isolado pela rede Docker. O backend candidato usou a imagem `gradus-k6-test-clean-backend:k6-branch-otel121`; o arquivo de ambiente permaneceu na VM e não foi incluído neste repositório. Os resumos completos foram copiados para `smoke.log` e `load.log` na pasta local de evidências.

| Cenário | Carga | Requisições HTTP | Checks | Falhas HTTP | Latência p95 | Resultado |
|---|---:|---:|---:|---:|---:|---|
| Smoke em staging VM | 3 VUs por 30 s | 273 | 411/411 (100%) | 0/273 (0%) | 39,38 ms | Aprovado |
| Load em staging VM | até 30 VUs por 1min45s | 3.534 | 5.316/5.316 (100%) | 0/3.534 (0%) | 19,6 ms | Aprovado |

No smoke, a média foi 13,76 ms e o máximo 314,98 ms. No load, foram 584 iterações, 11,08 requisições/s, média de 11,48 ms, p90 de 16,77 ms e máximo de 498,2 ms; nenhuma iteração foi interrompida. O processo de load foi executado em segundo plano para sobreviver à desconexão SSH.

Esta medição cobre o backend acessado pela rede interna Docker da VM, não o caminho público via Nginx/HTTPS. Não estabelece capacidade máxima nem constitui SLA de produção. Staging e produção usam projetos e bancos separados, mas compartilham recursos físicos da VM; cargas de stress maiores podem afetar a produção e não foram executadas nesta rodada.

### Observabilidade durante as execuções na VM (12/12/2026)

Na primeira verificação, a Prometheus de staging alcançava `/metrics`, mas recebia zero amostras. A atualização do exporter Prometheus do backend para `1.21.0-beta.1`, junto da configuração do branch que habilita o scrape anônimo somente no ambiente de teste, corrigiu a coleta. O candidato foi compilado e aplicado apenas ao backend isolado de staging; a produção permaneceu na imagem publicada `2.17.0`.

Depois da correção, a Prometheus reportou `up{job="backend"}=1` e séries do histograma de duração HTTP. Após o K6, `sum(rate(http_server_request_duration_seconds_count{job="backend",http_route!="/metrics"}[5m]))` retornou 11,91 requisições/s e o p95 agregado do histograma foi 0,0236 s (23,6 ms). `increase(...[6m])` estimou aproximadamente 3.563 requisições nessa janela. Não houve série de respostas 5xx na consulta da mesma janela. A contagem Prometheus é agregada e pode incluir tráfego do ambiente além do K6; ela não precisa coincidir com o total do gerador.

O gráfico Prometheus do p95 mostrou elevação durante a carga, com pico visual próximo de 0,38 s (380 ms), e retorno para aproximadamente 0,023 s (23 ms) após o término. Essa curva, junto dos resumos K6, demonstra coleta de métricas durante a execução e recuperação após a carga. Os valores de taxa e p95 são janelas móveis, não um SLA.

O smoke também foi seguido por busca no Tempo de staging, que retornou traces do serviço `gestaotcc-api`. O Loki está pronto e contém logs desse serviço no histórico de 24 horas, mas não houve novas entradas nos 15 minutos consultados após o smoke. Como a consulta do Tempo não foi limitada ao horário exato da execução e os GETs normais não necessariamente geram logs de aplicação, não afirmamos correlação individual entre cada requisição K6, log e trace.

Durante essa validação foi encontrado um limite de 128 MiB no container Tempo da cópia de staging, que causou encerramento por OOM. O limite foi elevado temporariamente para 512 MiB e o Tempo passou em `/ready`. A suíte local foi atualizada para declarar 512 MiB explicitamente. O container de Grafana de staging falhou ao reiniciar com o arquivo de provisionamento experimental do dashboard; sua configuração anterior foi restaurada e a API de saúde voltou a responder. Portanto, o dashboard novo ainda não está validado e não deve ser apresentado como instalado. Grafana, Prometheus, Loki e Tempo de produção não foram alterados.

Esses resultados comprovam coleta funcional de métricas no staging e traces presentes no Tempo; os logs estão disponíveis, mas ainda falta uma demonstração reproduzível que correlacione a mesma requisição K6 individualmente nos três sinais. O staging compartilha os recursos físicos da VM com produção, embora use projeto Docker e banco separados. Os resultados não medem o caminho público via Nginx/HTTPS, não estabelecem capacidade máxima e não constituem SLA de produção.

## Critérios e interpretação

- **Smoke:** checks acima de 99%, falhas HTTP abaixo de 1% e p95 abaixo de 1 s. Todos passaram.
- **Load:** checks acima de 99%, falhas HTTP abaixo de 2%, p90 abaixo de 500 ms, p95 abaixo de 1 s e p99 abaixo de 2 s. Todos passaram.
- **Stress:** cenário diagnóstico, com checks acima de 99%, falhas abaixo de 5% e p95 abaixo de 3 s. Checks e falhas HTTP passaram; o p95 de 3,48 s excedeu o limite de 3 s. Portanto, o stress **não passou todos os thresholds** e indica degradação sob essa carga.

Os thresholds são critérios desta suíte, não um SLA de produção. Os resultados locais e de staging não estabelecem capacidade máxima da VM nem da produção; o teste de staging mediu o backend pela rede interna Docker, não pelo caminho público.

## Análise de latência e gargalos

Entre load (30 VUs) e stress (100 VUs), o p95 aumentou de 66 ms para 3,48 s. No stress, `http_req_waiting` p95 foi 3,46 s e o tempo de conexão permaneceu praticamente zero; isso localiza a demora no tempo de processamento/espera da API, sem identificar qual componente a causou. Houve 11 checks funcionais reprovados, 10 respostas HTTP falhas e 54 iterações interrompidas no encerramento.

**Causa ainda não atribuída:** o ambiente local não coletou métricas de CPU, memória, conexões ou duração de consultas do PostgreSQL durante o stress de 100 VUs. A carga normal de até 30 VUs no staging confirmou as séries de duração HTTP, mas não foi executado stress de 100 VUs na VM nem foram coletadas métricas suficientes para atribuir gargalos a um componente específico. Uma nova medição de stress deve ocorrer somente após instrumentar esses componentes e aprovar janela e recursos da VM.

## Reprodutibilidade e segurança

Os testes usaram a API e o PostgreSQL descartáveis do Compose, com contas sintéticas e segredos aleatórios no arquivo local ignorado `.env.k6.local`. O projeto Compose foi nomeado `gradus-k6-test-clean` porque havia um volume de teste anterior com senha incompatível; esse volume antigo foi preservado. O K6 roda como container temporário; a stack local de API e observabilidade permaneceu ativa após a execução.

Com o ambiente preparado, os comandos usados foram:

```powershell
$compose = @('--env-file', '.env.k6.local', '-p', 'gradus-k6-test-clean', '-f', 'tests/k6/docker-compose.k6.yml')
docker compose @compose run --rm k6 run /scripts/scenarios/smoke.js
docker compose @compose run --rm -e K6_USER_COUNT=30 k6 run /scripts/scenarios/load.js
docker compose @compose --profile tools run --build --rm migrate
docker compose @compose run --rm -e K6_USER_COUNT=100 k6 run /scripts/scenarios/stress.js
```

O stress é diagnóstico e deve ser executado somente em ambiente local ou de teste autorizado, nunca contra produção sem planejamento e autorização do responsável. Consulte o [README da suíte](README.md) para preparar a API e o banco isolados.
