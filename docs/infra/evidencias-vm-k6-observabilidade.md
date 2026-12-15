# Evidências de K6 e observabilidade na VM OCI

**Data das execuções:** 11 e 12/12/2026

**Escopo:** smoke e carga controlada no ambiente de staging isolado da VM OCI.

**Produção:** não recebeu tráfego de teste nem foi alterada durante estas execuções.

## Ambiente e isolamento

Os testes de 12/12 foram executados pelo container K6 no projeto Docker `gradus-k6-vm-staging`, contra um backend de staging acessado pela rede interna Docker. O backend candidato usou a imagem local `gradus-k6-test-clean-backend:k6-branch-otel121`. O ambiente usou configuração e banco separados da stack de produção. O arquivo de ambiente ficou na VM e não foi incluído no repositório.

Staging e produção compartilham os recursos físicos da VM. Por isso foram executados smoke e carga controlada, sem teste de stress de 100 usuários na VM. O teste não percorreu Nginx/HTTPS público e não representa um SLA nem determina capacidade máxima.

## Resultados K6

| Execução | Carga | Requisições HTTP | Checks | Falhas HTTP | Latência | Resultado |
|---|---:|---:|---:|---:|---|---|
| Smoke na VM | 3 VUs por 30 s | 273 | 411/411 (100%) | 0/273 (0%) | média 13,76 ms; p95 39,38 ms; máximo 314,98 ms | Aprovado |
| Load na VM | rampa até 30 VUs; 1 min 45 s na etapa de carga | 3.534 | 5.316/5.316 (100%) | 0/3.534 (0%) | média 11,48 ms; p90 16,77 ms; p95 19,6 ms; máximo 498,2 ms | Aprovado |

O load completou 584 iterações, com aproximadamente 11,08 requisições/s e nenhuma iteração interrompida. Os resultados correspondem ao acesso interno ao backend de staging, não ao percurso completo de um usuário pela internet. Os números desta tabela foram extraídos do arquivo salvo `load.log`.

## Rodada sincronizada K6 e Prometheus — 14/12/2026

Para obter uma amostra correlacionada com a observabilidade, foi repetido o cenário `load` no projeto isolado `gradus-k6-vm-staging`. A validação do Compose passou sem exibir valores do arquivo de ambiente. O alvo observado no Prometheus foi `backend:8080`, com `up = 1`; a execução não apontou para a stack de produção.

| Indicador K6 | Resultado |
|---|---:|
| Carga máxima | 30 VUs |
| Requisições HTTP | 3.552 (11,17 req/s) |
| Checks | 5.343/5.343 (100%) |
| Falhas HTTP | 0/3.552 (0%) |
| Duração HTTP | média 11,71 ms; p95 20,16 ms; máximo 317,39 ms |
| Iterações | 587 completas; 0 interrompidas |

O log terminou às 21:18:25 (horário de Brasília). Na janela Prometheus de 21:17:30 a 21:19:00, a taxa calculada com janela móvel de cinco minutos subiu de 2,29 para aproximadamente 12,01 requisições/s; o p95 agregado ficou entre aproximadamente 23,9 e 24,9 ms nas amostras a partir de 21:17:30. As primeiras amostras da captura, durante a preparação/rampa, chegaram a 0,4875 s e estão preservadas no CSV; não foram usadas como p95 da fase sustentada.

Consultas usadas:

```promql
up{job="backend"}
sum(rate(http_server_request_duration_seconds_count{job="backend",http_route!="/metrics"}[5m]))
histogram_quantile(
  0.95,
  sum by (le) (
    rate(http_server_request_duration_seconds_bucket{job="backend",http_route!="/metrics"}[5m])
  )
)
```

O log `load-vm-20261214.log` e a exportação agregada `prometheus-load-20261214-coleta.csv` foram guardados na pasta local de evidências da equipe e não foram adicionados ao Git. O CSV contém apenas horário, estado do alvo, taxa agregada e p95; não contém rótulos de negócio ou dados de autenticação. A taxa K6 e a taxa Prometheus usam janelas e pontos de coleta diferentes, portanto são evidências concordantes de carga e telemetria, não uma contagem idêntica requisição a requisição.

## Observabilidade durante a carga

Depois de corrigir o scrape de staging, o alvo do backend ficou saudável (`up{job="backend"} = 1`) e foram coletadas séries do histograma HTTP. As consultas abaixo foram usadas no Prometheus de staging:

```promql
up{job="backend"}
sum(rate(http_server_request_duration_seconds_count{job="backend",http_route!="/metrics"}[5m]))
histogram_quantile(
  0.95,
  sum by (le) (
    rate(http_server_request_duration_seconds_bucket{job="backend",http_route!="/metrics"}[5m])
  )
)
```

Após a execução, a taxa observada na janela móvel de cinco minutos foi aproximadamente 11,91 requisições/s e o p95 agregado foi 0,0236 s (23,6 ms). O gráfico mostrou elevação do p95 durante a carga, com pico visual próximo de 0,38 s, e retorno para cerca de 0,023 s após o encerramento. A janela de seis minutos estimou aproximadamente 3.563 requisições. Essa estimativa é agregada e pode incluir tráfego de staging fora do K6; não deve ser comparada como contagem exata com o gerador. A consulta da janela não encontrou séries de respostas 5xx.

O Tempo tinha traces do serviço `gestaotcc-api`, mas a busca não foi limitada ao instante exato do teste. Portanto, não se afirma correlação individual entre uma requisição K6, um log e um trace. O dashboard experimental novo não foi validado e não é considerado parte desta evidência. As alterações de configuração para observabilidade descritas na execução foram restritas a staging; Grafana, Prometheus, Loki e Tempo de produção não foram alterados.

## Contexto dos testes locais

O relatório completo da suíte também contém execuções locais descartáveis e um stress diagnóstico local. O stress local chegou a 100 VUs, mas excedeu o threshold de p95: 3,48 s contra o limite definido de 3 s. Esse resultado não é uma medição da VM ou da produção e não deve ser apresentado como tal. Consulte [RELATORIO_EXECUCAO.md](../../tests/k6/RELATORIO_EXECUCAO.md) para os detalhes e limitações dos testes locais.

## Arquivos de evidência

- `smoke.log` e `load.log`: saídas originais das execuções na VM, guardadas localmente pela equipe; não contêm configuração de ambiente e não estão versionadas aqui.
- Capturas do Prometheus: evidenciam alvo ativo, taxa de requisições e latência durante e após a carga; devem ser anexadas ao pacote de entrega junto deste relatório.
- [README da suíte K6](../../tests/k6/README.md): preparação e comandos reproduzíveis. O arquivo de ambiente local deve permanecer fora do Git.

## Conclusão e limites

O staging isolado aceitou a carga planejada de até 30 VUs sem falhas HTTP ou checks reprovados, e a telemetria HTTP foi observada durante a execução e após o término. Isso comprova o funcionamento desta rodada de smoke/load no backend de staging. Não comprova capacidade máxima, comportamento pelo Nginx/HTTPS público, nível de serviço em produção ou correlação de cada requisição com logs e traces. O teste de stress de 100 VUs permanece restrito ao ambiente local.
