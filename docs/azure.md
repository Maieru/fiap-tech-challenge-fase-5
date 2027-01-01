# FIAP X no Azure

Os serviços trocam de provedor por configuração. O desenvolvimento continua inteiramente local. O [bootstrap do Terraform](../infra/bootstrap/README.md) já usa o backend remoto no Azure Blob Storage. A etapa [shared](../infra/shared/README.md) define a infraestrutura comum de desenvolvimento com estado próprio em `terraform/dev/shared/terraform.tfstate`. O [workflow Gerenciar Azure](../infra/README.md) publica as imagens e gerencia as etapas posteriores ao shared. A limpeza diária apaga os dados do PostgreSQL e do Event Hubs.

| Componente | Docker Compose | Integração para a nuvem |
| --- | --- | --- |
| Vídeos e ZIPs | Azurite | Azure Blob Storage |
| Comandos, eventos e rejeições | Apache Kafka | Azure Event Hubs com protocolo Kafka |
| Avisos de falha | Mailpit | Azure Communication Services Email |
| Contas e histórico | PostgreSQL | PostgreSQL Flexible Server com os mesmos contratos e migrações |

O [Video Service](video-service.md) e o [Video Processor](video-processor.md) compartilham a configuração em [VideoCloudClients.cs](../src/Shared/Azure/VideoCloudClients.cs). O frontend continua chamando as rotas autenticadas. O Auth Service continua emitindo as claims `sub` e `email`. Nenhum dos dois precisa de credenciais para os blobs, o broker ou o envio de e-mails.

## Verificação local

1. Se houver dados anteriores, siga a [orientação de transferência](#preservar-arquivos-existentes). Para um ambiente vazio e isolado, use um nome de projeto novo no Compose e mantenha as portas locais livres.
2. Execute `docker compose -f src/docker-compose.yml up -d --build` na raiz. Os serviços usam o emulador e o Kafka pela rede interna. O Compose não lê credenciais da assinatura do desenvolvedor.
3. Envie `src/Frontend/tests/amostra.mp4` no [FIAP X](http://localhost:5173). Confira o histórico, o original e o ZIP. Ao excluir o vídeo, verifique também se os blobs desapareceram.
4. Envie um arquivo de texto com extensão `.mp4`. Confira o motivo da falha no histórico e o aviso no [Mailpit](http://localhost:8025). Consulte os traces e o atraso dos grupos no [Grafana](monitoramento.md).
5. Execute `dotnet test src/FIAP.X.slnx` para testar os contratos, o mapeamento de erros, a seleção dos provedores e as dependências entre camadas. Os testes do SDK de e-mail usam um cliente simulado. Os testes de Event Hubs validam a configuração sem abrir conexão.

## Configuração dos serviços

Os exemplos a seguir usam valores fictícios. Configure os dois serviços de vídeo com o mesmo contêiner e namespace. Mantenha os segredos fora do repositório, do frontend e dos logs.

### Blob Storage

| Variável | Uso |
| --- | --- |
| `Storage__Container` | Nome do contêiner privado, por padrão `fiap-videos`. No Compose, use `FIAP_VIDEO_CONTAINER` para alterar os dois serviços. |
| `Storage__ServiceUrl` | Endpoint HTTPS da conta, por exemplo `https://conta.blob.core.windows.net`, sem nome de contêiner ou parâmetros. |
| `Storage__ConnectionString` | Alternativa ao endpoint, usada com `UseDevelopmentStorage=true` para o Azurite no host. No Compose, o proxy aponta para `http://azurite`. |

Use uma única forma de conexão. Só o modo de desenvolvimento cria o contêiner automaticamente. O Azurite expõe apenas o serviço de blobs em `127.0.0.1:10000`.

Na nuvem, prefira o endpoint com `DefaultAzureCredential` e uma identidade gerenciada por serviço. Planeje o acesso no escopo do contêiner. O Video Service precisa gravar, ler, listar e apagar blobs. O processador precisa ler o original e gravar e apagar arquivos de saída. A função [Storage Blob Data Contributor](https://learn.microsoft.com/azure/storage/blobs/assign-azure-role-data-access) cobre essas operações. Avalie restringir ainda mais o acesso do processador por prefixo.

### Event Hubs

Em cada serviço, defina **apenas uma** das opções de mensageria.

- `Kafka__BootstrapServers` aponta para o Kafka local, por exemplo `localhost:19092` fora do Compose.
- `Kafka__EventHubsConnectionString` recebe, por segredo, a conexão do namespace público do Azure com `Endpoint=sb://<namespace>.servicebus.windows.net/`, `SharedAccessKeyName` e `SharedAccessKey`. Use políticas próprias com envio e leitura, sem administração. A conexão não pode ter `EntityPath` porque os serviços usam vários tópicos.

O cliente deriva o endereço do broker do namespace e usa a porta 9093, SASL sobre TLS e o usuário literal `$ConnectionString`. Mantém a produção idempotente, a chave por vídeo e a confirmação manual de offsets. Consulte as [configurações do cliente Kafka](https://learn.microsoft.com/azure/event-hubs/apache-kafka-configurations).

Planeje um namespace [Standard ou superior](https://azure.microsoft.com/pricing/details/event-hubs/). Antes de iniciar os serviços na nuvem, prepare os quatro hubs de [VideoTopics](../src/Shared/FIAP.X.Shared.Messaging/VideoMessages.cs). A criação automática fica desligada.

| Hub | Publica | Consome |
| --- | --- | --- |
| `video.commands` | Video Service | Grupo `video-processor` |
| `video.events` | Video Processor | Grupo `video-service` |
| `video.commands.dlq` | Video Processor | Revisão operacional |
| `video.events.dlq` | Video Service | Revisão operacional |

Use pelo menos duas partições em `video.commands` e duas réplicas do processador para testar concorrência. O [monitoramento local](monitoramento.md) usa o exporter do Apache Kafka. No Azure, use o Log Analytics para acompanhar o volume do Event Hubs. O plano Standard não oferece o log de atraso por consumidor.

### Notificações

A etapa [notifications](../infra/notifications/README.md) associa o domínio gerenciado pela Microsoft e fornece estas opções no output `video_service_environment` exclusivamente para o Video Service. Os valores abaixo são ilustrativos.

```dotenv
Email__Provider=Azure
Email__Endpoint=https://recurso.communication.azure.com
Email__From=DoNotReply@exemplo.azurecomm.net
```

Use o endpoint do recurso **Communication Services** e o remetente cadastrado em um domínio conectado. A Microsoft permite um [domínio gerenciado pelo Azure](https://learn.microsoft.com/azure/communication-services/quickstarts/email/add-azure-managed-domains). A identidade do Video Service precisa de [autorização para envio](https://learn.microsoft.com/azure/communication-services/concepts/authentication). O cliente usa `DefaultAzureCredential` e aguarda o resultado da operação. Uma falha volta ao mecanismo de [novas tentativas do Video Service](video-service.md#avisos-de-falha-por-e-mail).

No Compose, `Email__Provider=Mailpit` mantém o envio em `mailpit:1025`. Nenhum e-mail externo é necessário para a validação local.

## Preservar arquivos existentes

O novo volume `azurite-data` começa vazio. Trocar de provedor não copia o conteúdo do armazenamento anterior. Se o PostgreSQL for mantido sem os blobs, o histórico continuará exibindo os registros, mas os downloads poderão falhar.

1. Antes da troca, suspenda novos uploads e exclusões. Aguarde a publicação da Outbox e o processamento dos trabalhos pendentes. Guarde cópias do banco e dos arquivos.
2. Exporte os arquivos do armazenamento anterior e importe-os no contêiner de destino mantendo cada caminho completo, inclusive maiúsculas e minúsculas, sob `uploads/` e `outputs/`. Preserve as chaves salvas em `ObjectKey` e `ZipPath`.
3. Compare contagens e tamanhos, confira os conteúdos e teste downloads autenticados. Os caminhos e o esquema do banco permanecem os mesmos. Não há migração de EF Core nesta etapa.
4. Troque ambos os serviços juntos. Os offsets Kafka não acompanham a mudança de broker. Confira a Outbox e os grupos antes de liberar os envios. Se a verificação falhar, mantenha as gravações suspensas e restaure a versão anterior com o banco e os arquivos compatíveis. Preserve os volumes antigos até a validação.

## Publicação no Azure

A etapa [applications](../infra/applications/README.md) configura o Azure API Management, as duas APIs, o processador e o frontend no Container Apps. O frontend usa Caddy para encaminhar `/auth` e `/videos` ao gateway. A etapa [observability](../infra/observability/README.md) fornece o destino OTLP interno, o Grafana e os diagnósticos do Event Hubs. Provisione-a depois de messaging e antes de applications.

## Verificações antes da implantação

- Confirmar assinatura, região, cotas e saldo estudantil. Estimar os custos de capacidade por hora, armazenamento, tráfego e telemetria para uma janela de demonstração.
- Após o [shared](../infra/shared/README.md), provisionar [platform](../infra/platform/README.md) e revisar [database](../infra/database/README.md), [messaging](../infra/messaging/README.md) e [notifications](../infra/notifications/README.md). Preparar os usuários SQL e os segredos antes de publicar os consumidores, que precisam executar mesmo sem tráfego HTTP.
- Validar o roteamento de `/auth`, `/videos` e `/otel`, o limite de upload de 100 MiB e a proteção dos endpoints. Manter os dois bancos PostgreSQL separados e usar TLS.
- Em um ambiente próprio de homologação, testar acesso aos blobs por identidade, entrega real de e-mail, reentrega de mensagens e recuperação após indisponibilidade. Conferir a telemetria antes de liberar a demonstração.
