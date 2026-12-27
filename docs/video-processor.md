# FIAP X — Video Processor

O Worker consome pedidos do Kafka, baixa o original do Azure Blob Storage, executa o FFmpeg e envia o ZIP para o mesmo contêiner. Os binários ficam no armazenamento de objetos. O Kafka transporta identificadores, chaves e estados do processamento.

## Executar com Kafka e Azurite

Execute os comandos PowerShell a partir da raiz do repositório. O Compose executa o Video Processor junto com o Kafka e o Azurite. A imagem do Worker já inclui o FFmpeg.

```powershell
docker compose -f src/docker-compose.yml up -d --build
docker compose -f src/docker-compose.yml logs -f video-processor
```

O Compose cria os tópicos no Kafka. Ao iniciar, o Worker garante que o contêiner local existe no Azurite. Na rede interna, usa `kafka:9092` e `http://azurite:10000`. Na máquina de desenvolvimento, use `localhost:19092` e a conexão local `UseDevelopmentStorage=true`.

Para testar pelo fluxo normal, faça o upload pelo [FIAP X](http://127.0.0.1:5173). Para testar apenas o processador, abra o emulador local no [Azure Storage Explorer](https://learn.microsoft.com/azure/storage/common/storage-use-azurite). No contêiner `fiap-videos`, envie `src/Frontend/tests/amostra.mp4` com o nome `uploads/video.mp4`. O envio direto ao emulador ignora a API, por isso esse teste avulso não cria um registro no histórico. Se o consumidor do Video Service estiver ativo, os eventos desse vídeo sem registro irão para `video.events.dlq`.

Publique um pedido com a chave Kafka igual ao `videoId`. O exemplo usa uma tabulação entre a chave e o JSON, conforme o formato do produtor de console.

```powershell
$videoId = [guid]::NewGuid().ToString('D')
$command = @{
    messageId = [guid]::NewGuid().ToString('D')
    videoId = $videoId
    type = 'ProcessVideo'
    data = @{
        videoPath = 'uploads/video.mp4'
        requestedAt = [DateTimeOffset]::UtcNow.ToString('o')
    }
} | ConvertTo-Json -Compress

"$videoId`t$command" |
    docker compose -f src/docker-compose.yml exec -T kafka /opt/kafka/bin/kafka-console-producer.sh --bootstrap-server kafka:9092 --topic video.commands --reader-property parse.key=true

docker compose -f src/docker-compose.yml exec -T kafka /opt/kafka/bin/kafka-console-consumer.sh --bootstrap-server kafka:9092 --topic video.events --from-beginning
```

O evento `VideoProcessingCompleted` informa a chave do ZIP em `data.zipPath` e a quantidade de PNGs em `data.frameCount`.

### Depurar o Worker no host

Inicie a infraestrutura com `docker compose -f src/docker-compose.yml up -d kafka-init azurite`. Se o Worker do Compose já estiver rodando, pare-o com `docker compose -f src/docker-compose.yml stop video-processor` para receber os comandos na instância que está depurando. Disponibilize o FFmpeg no `PATH` ou em `FFMPEG_PATH`.

```powershell
$env:Kafka__BootstrapServers = 'localhost:19092'
$env:Storage__Container = 'fiap-videos'
$env:Storage__ConnectionString = 'UseDevelopmentStorage=true'
dotnet run --project src/VideoProcessor/FIAP.X.VideoProcessor.Worker -- --kafka
```

Para processar um arquivo diretamente, use o [modo local do Worker](estrutura-do-projeto.md#executar-o-video-processor-localmente). Para o Azure, consulte as [configurações de Blob Storage e Event Hubs](azure.md).

## Contratos e entrega

Os tipos e os nomes dos tópicos ficam em [FIAP.X.Shared.Messaging](../src/Shared/FIAP.X.Shared.Messaging/VideoMessages.cs). Os comandos e eventos usam o envelope `messageId`, `videoId`, `type` e `data`. O campo `videoPath` identifica uma chave no contêiner configurado.

| Tópico | Conteúdo |
| --- | --- |
| `video.commands` | `ProcessVideo` com a chave do original e a data do pedido |
| `video.events` | `VideoProcessingStarted`, seguido de `VideoProcessingCompleted` ou `VideoProcessingFailed` |
| `video.commands.dlq` | Registro inválido com chave, valor, partição, offset e motivo da rejeição |
| `video.events.dlq` | Eventos rejeitados pelo Video Service e motivo da rejeição |

Cada instância processa um vídeo por vez. O padrão é de até três tentativas para erros transitórios, com cinco minutos por tentativa. Esses limites podem ser alterados com `Kafka__MaxAttempts` e `Kafka__JobTimeoutSeconds`. O grupo padrão é `video-processor` e pode ser configurado com `Kafka__GroupId`.

O Worker confirma o offset depois que o Kafka confirma o evento final ou o registro na DLQ. Se o Worker parar entre a publicação e a confirmação do offset, o comando pode ser entregue novamente. Cada execução grava o ZIP em uma chave própria. O consumidor de eventos precisa tolerar duplicatas.
