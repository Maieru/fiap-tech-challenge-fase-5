# Monitoramento local

Para o ambiente de desenvolvimento no Azure, consulte [Observabilidade no Azure](../infra/observability/README.md). As senhas e os endereços deste guia valem apenas para o Compose.

Na raiz do repositório, execute `docker compose -f src/docker-compose.yml up -d --build`. Abra o [frontend](http://127.0.0.1:5173), crie uma conta, envie um vídeo e consulte o histórico. Aguarde cerca de 30 segundos para a primeira coleta de métricas. Os gráficos de taxa e percentil precisam de mais de uma amostra.

O [Grafana](http://127.0.0.1:3000/d/fiap-x) abre o painel **FIAP X · Monitoramento**. Use `admin` e a senha local descrita no [README](../README.md#monitoramento). Os 20 painéis cobrem Kafka, APIs, navegador, processamento de vídeos, CPU, memória e logs.

## Acompanhar o Kafka

Após o envio de um vídeo, acompanhe o crescimento dos offsets em `video.commands`. O grupo `video-processor` consome os comandos e publica os eventos em `video.events`. O grupo `video-service` consome esses eventos para atualizar o histórico.

| Indicador | Como interpretar |
| --- | --- |
| Brokers e consumidores | No Compose padrão, espere um broker e um consumidor em cada grupo. Se faltarem dados, verifique o alvo `kafka` no [Prometheus](http://127.0.0.1:9090/targets). |
| Atraso por grupo e partição | Mostra mensagens ainda sem confirmação, inclusive durante o processamento. Se o atraso continuar crescendo, confira os membros ativos e os logs do consumidor. |
| Registros retidos | A diferença entre os offsets final e inicial inclui registros já consumidos. A leitura não remove mensagens do Kafka. |
| Filas de rejeição | `video.commands.dlq` e `video.events.dlq` recebem comandos e eventos rejeitados. Um vídeo que falha no processamento pode gerar um evento válido de falha sem ir para a DLQ. |
| Partições sub-replicadas | Indica quantas partições têm menos réplicas sincronizadas do que o configurado. O ambiente local usa uma única réplica. |

O exportador pode omitir o atraso até o primeiro commit do grupo. Nas partições com offset ainda igual a `-1`, o painel estima o atraso a partir do registro mais antigo disponível, seguindo a configuração `Earliest` dos consumidores. Para consultar logs do broker e do controlador, escolha **Loki** em **Explore** e use `{service_name="kafka"}`.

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
- O Kafka Exporter consulta `kafka:9092`. O Prometheus coleta as métricas em `kafka-exporter:9308` a cada 10 segundos pela rede interna. O Collector lê `server.log` e `controller.log` pelo volume de logs em modo somente leitura e salva a posição da leitura no volume `collector-state`. O serviço `telemetry-init` prepara as permissões dos dois volumes e termina.

## Executar fora do Compose

O comando a seguir inicia apenas a infraestrutura de monitoramento. Execute-o na raiz do repositório.

```powershell
docker compose -f src/docker-compose.yml up -d otel-collector prometheus loki tempo grafana kafka-init kafka-exporter
```

No terminal dos serviços .NET, defina `$env:OTEL_EXPORTER_OTLP_ENDPOINT = 'http://127.0.0.1:4317'` e `$env:OTEL_EXPORTER_OTLP_PROTOCOL = 'grpc'` antes de usar `dotnet run`. Sem o endpoint, a exportação OTLP fica desligada.

Em outro terminal, defina `$env:VITE_OTEL_ENABLED = 'true'` antes de executar `npm run dev` em `src/Frontend`. O proxy usa `http://127.0.0.1:4318` por padrão. Para hospedar um build estático com telemetria, defina a mesma variável ao compilar e configure o servidor para encaminhar as três rotas OTLP ao Collector.
