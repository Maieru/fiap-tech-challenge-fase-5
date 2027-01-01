# Event Hubs de desenvolvimento

O namespace Standard usa uma unidade de capacidade fixa e TLS 1.2. A [regra de rede](https://learn.microsoft.com/azure/event-hubs/event-hubs-service-endpoints) permite conexões pela sub-rede do Container Apps com endpoint de serviço `Microsoft.EventHub`. Os tópicos seguem [VideoTopics](../../src/Shared/FIAP.X.Shared.Messaging/VideoMessages.cs).

| Hub | Partições | Grupo Kafka da aplicação |
| --- | --- | --- |
| `video.commands` | 2 | `video-processor` |
| `video.events` | 2 | `video-service` |
| `video.commands.dlq` | 1 | Revisão operacional |
| `video.events.dlq` | 1 | Revisão operacional |

A retenção é de um dia, inclusive nas filas de rejeição. O cliente Kafka informa o grupo ao conectar. Os dois serviços usam políticas SAS independentes com envio e leitura em todo o namespace, sem administração. Cada serviço usa uma única conexão para vários tópicos.

## Validação local

```powershell
terraform -chdir=infra/messaging init -backend=false
terraform -chdir=infra/messaging validate
terraform -chdir=infra/messaging test
```

## Plano com o Azure

Após provisionar o bootstrap e o [shared](../shared/README.md) atualizados, confira a assinatura ativa e use o backend com chave `terraform/dev/messaging/terraform.tfstate`.

```powershell
terraform -chdir=infra/messaging init
terraform -chdir=infra/messaging plan
```

O output `kafka` identifica as políticas. Na implantação, obtenha a conexão de cada política e injete-a como segredo em `Kafka__EventHubsConnectionString`, sem `EntityPath`. Remova `Kafka__BootstrapServers` no Azure. As chaves SAS ficam no estado do Terraform. Limite a leitura desse estado e evite publicar o plano em logs. O namespace consome créditos enquanto estiver provisionado.
