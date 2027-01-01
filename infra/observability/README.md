# Observabilidade no Azure

Provisione esta etapa depois de [shared](../shared/README.md), [platform](../platform/README.md) e [messaging](../messaging/README.md), antes de [applications](../applications/README.md). O bootstrap registra `microsoft.insights` e `Microsoft.OperationalInsights`. O backend usa a chave `terraform/dev/observability/terraform.tfstate`.

## Arquitetura de desenvolvimento

| Componente | Função |
| --- | --- |
| [telemetry](telemetry.tf) | Container App interno. Caddy recebe HTTPS terminado pelo ingress e encaminha OTLP/HTTP ao OpenTelemetry Collector. Prometheus, Loki e Tempo executam na mesma réplica e recebem consultas do Grafana. |
| [grafana](grafana.tf) | Container App com HTTPS, login obrigatório e acesso limitado a um IPv4. O painel FIAP X · Azure reutiliza os gráficos de APIs, navegador, processador e logs do [painel local](../../src/observability/grafana/dashboards/fiap-x.json). |
| [Azure Monitor](event-hubs.tf) | Envia métricas e logs operacionais do namespace Event Hubs ao Log Analytics. |

As APIs e o processador exportam para o host interno por OTLP/HTTP com Protobuf. A imagem [Dockerfile.azure](../../src/Frontend/Dockerfile.azure) habilita a telemetria no build. Reconstrua a imagem com uma nova tag para incluir essa alteração.

O navegador envia JSON para `/otel/v1/logs`, `/otel/v1/metrics` e `/otel/v1/traces` na origem do frontend. O proxy aceita apenas POST nessas rotas, limita cada corpo a 1 MB e remove cookies e autorização antes do encaminhamento. A ingestão do navegador é pública. Trate esses dados como entrada não confiável. As consultas aos armazenamentos ficam internas.

## Validar e planejar

Na raiz, para validar sem credenciais com os estados simulados, execute os comandos abaixo.

```powershell
terraform -chdir=infra/observability init -backend=false
terraform -chdir=infra/observability validate
terraform -chdir=infra/observability test
```

Para o plano conectado, use o workspace `default` e confira a assinatura ativa. Informe os valores pelo prompt ou por variáveis de ambiente protegidas.

| Entrada | Valor |
| --- | --- |
| `grafana_client_ip` | IPv4 público da rede que acessará o Grafana, sem máscara. O Terraform adiciona `/32`. |
| `grafana_admin_password` | Senha de pelo menos 16 caracteres. Guarde-a em um gerenciador de segredos. |

```powershell
az account show --query "{nome:name,assinatura:id}" -o table
terraform -chdir=infra/observability init
terraform -chdir=infra/observability plan
```

A senha fica no estado e pode constar em planos salvos. Restrinja a leitura desses arquivos e do backend. A etapa applications lê o estado de observability para obter `otlp_host`.

## Consultar após a implantação

1. Obtenha o endereço com `terraform -chdir=infra/observability output -raw dashboard_url`. Use `admin` e a senha configurada nesta etapa.
2. Entre no FIAP X e envie um vídeo. Em **Explore → Loki**, consulte `{service_name="video-service"}`. Expanda uma entrada com identificador de trace e abra **TraceID**.
3. Em **Explore → Tempo**, filtre por `{ resource.service.name = "video-processor" }`. Para conferir os resultados dos trabalhos em **Prometheus**, use `sum by (outcome) (video_jobs_total)`.
4. No portal Azure, abra **Log Analytics → law-fiapx-dev-events → Logs** e consulte o tráfego do namespace.

```kusto
AzureMetrics
| where ResourceProvider =~ "MICROSOFT.EVENTHUB"
| where MetricName in ("IncomingMessages", "OutgoingMessages", "ThrottledRequests", "ServerErrors")
| summarize total = sum(Total) by bin(TimeGenerated, 5m), MetricName
| render timechart
```

Os gráficos do Kafka Exporter e os arquivos de log do broker pertencem ao Compose. O Event Hubs Standard não oferece os [logs de métricas de aplicação com ConsumerLag](https://learn.microsoft.com/azure/event-hubs/monitor-event-hubs-reference#application-metrics-logs). A diferença entre mensagens recebidas e enviadas não mede o atraso por consumidor.

## Retenção e custos

As duas aplicações de monitoramento mantêm uma réplica ativa cada. Os dados locais são temporários e podem desaparecer em reinícios, troca de réplica ou nova revisão. O painel e as fontes são recriados pelos arquivos versionados. Para o ambiente de demonstração, o Prometheus usa até 6 horas ou 512 MB, o Tempo usa 6 horas e o Loki usa 24 horas como períodos de retenção. A capacidade do disco temporário também limita o histórico.

O Log Analytics tem retenção de 30 dias e cota diária configurada em 0,5 GB. A cota pode interromper a coleta e não representa um limite financeiro para a assinatura. Monitore o consumo de créditos e a memória dos contêineres durante a demonstração.
