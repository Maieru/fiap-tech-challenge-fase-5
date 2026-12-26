# Monitoramento local

Na raiz do repositório, execute `docker compose -f src/docker-compose.yml up -d --build`. Abra o [frontend](http://127.0.0.1:5173), crie uma conta, envie um vídeo e consulte o histórico. Aguarde cerca de 30 segundos para a primeira coleta de métricas. Os gráficos de taxa e percentil precisam de mais de uma amostra.

O [Grafana](http://127.0.0.1:3000/d/fiap-x) abre o painel **FIAP X · Monitoramento**. Use `admin` e a senha local descrita no [README](../README.md#monitoramento). O painel mostra a taxa e o percentil 95 de duração das requisições, os resultados do processamento, o tempo médio por rota no navegador, a memória dos serviços e os logs.

## Consultar um fluxo

Em **Explore**, escolha uma das fontes provisionadas. Os serviços são `frontend`, `auth-service`, `video-service` e `video-processor`.

| Fonte | Consulta | Resultado |
| --- | --- | --- |
| Prometheus | `sum by (outcome) (video_jobs_total)` | Processamentos concluídos, com falha ou rejeitados desde a inicialização dos workers ativos |
| Prometheus | `sum by (http_route, outcome) (frontend_request_duration_milliseconds_count)` | Chamadas por rota e resultado das instâncias recentes do navegador |
| Loki | `{service_name="frontend"} \| trace_id != ""` | Requisições do navegador com link para o trace |
| Loki | `{service_name="video-processor"}` | Tentativas e resultados do processamento |
| Tempo | `{ resource.service.name = "video-processor" }` | Traces do processamento de vídeo |

Expanda um log de requisição do frontend e abra **TraceID**. O cabeçalho `traceparent` conecta a chamada do navegador à API e às operações instrumentadas de banco e HTTP. O processamento assíncrono via Kafka inicia um trace próprio. Para buscar um vídeo no Tempo, use `{ span.video.id = "UUID_DO_VIDEO" }`.

## Como os dados chegam ao Grafana

- As APIs e o Worker usam [OpenTelemetryConfiguration](../src/Shared/FIAP.X.Shared.Observability/OpenTelemetryConfiguration.cs) e enviam OTLP por gRPC ao Collector na porta 4317. O Worker publica um contador por resultado, sem usar o identificador do vídeo como dimensão da métrica.
- O [frontend](../src/Frontend/src/observability.ts) envia OTLP por HTTP para `/otel/v1/{logs,metrics,traces}`. O Vite encaminha essas rotas ao Collector na porta 4318. O código registra rotas parametrizadas, método e resultado, sem copiar corpos, cabeçalhos ou nomes de arquivos.
- O [Collector](../src/observability/collector.yaml) expõe as métricas para o [Prometheus](http://127.0.0.1:9090/targets) e envia logs ao Loki e traces ao Tempo. Os dados ficam em volumes do Compose. O Tempo mantém traces por 24 horas.

## Executar fora do Compose

O comando a seguir inicia apenas a infraestrutura de monitoramento. Execute-o na raiz do repositório.

```powershell
docker compose -f src/docker-compose.yml up -d otel-collector prometheus loki tempo grafana
```

No terminal dos serviços .NET, defina `$env:OTEL_EXPORTER_OTLP_ENDPOINT = 'http://127.0.0.1:4317'` e `$env:OTEL_EXPORTER_OTLP_PROTOCOL = 'grpc'` antes de usar `dotnet run`. Sem o endpoint, a exportação OTLP fica desligada.

Em outro terminal, defina `$env:VITE_OTEL_ENABLED = 'true'` antes de executar `npm run dev` em `src/Frontend`. O proxy usa `http://127.0.0.1:4318` por padrão. Para hospedar um build estático com telemetria, defina a mesma variável ao compilar e configure o servidor para encaminhar as três rotas OTLP ao Collector.
