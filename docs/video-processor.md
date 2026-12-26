# FIAP X — Video Processor

O Worker consome pedidos do Kafka, baixa o original de um armazenamento S3, executa o FFmpeg e envia o ZIP para o mesmo bucket. Os binários ficam no armazenamento de objetos. O Kafka transporta identificadores, chaves e estados do processamento.

## Executar com Kafka e MinIO

Execute os comandos PowerShell a partir da raiz do repositório. O Compose executa o Video Processor junto com o Kafka e o MinIO. A imagem do Worker já inclui o FFmpeg.

```powershell
docker compose -f src/docker-compose.yml up -d --build
docker compose -f src/docker-compose.yml logs -f video-processor
```

O Compose cria os tópicos e o bucket antes de iniciar o Worker. Na rede interna, o Worker usa `kafka:9092` e `http://minio:9000`. As ferramentas no host podem usar `localhost:19092` e `http://127.0.0.1:19000`, respectivamente.

Para o teste manual, envie um vídeo ao MinIO com a AWS CLI. Os comandos abaixo usam as credenciais e o bucket padrão do Compose local.

```powershell
$env:AWS_ACCESS_KEY_ID = 'fiap-local'
$env:AWS_SECRET_ACCESS_KEY = 'fiap-local-development'
$env:AWS_DEFAULT_REGION = 'us-east-1'
aws --endpoint-url http://127.0.0.1:19000 s3 cp "./meu video.mp4" s3://fiap-videos/uploads/video.mp4
```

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

Inicie a infraestrutura com `docker compose -f src/docker-compose.yml up -d kafka-init minio-init`. Se o Worker do Compose já estiver rodando, pare-o com `docker compose -f src/docker-compose.yml stop video-processor` para receber os comandos na instância que está depurando. Use as mesmas credenciais do MinIO do exemplo e disponibilize o FFmpeg no `PATH` ou em `FFMPEG_PATH`.

```powershell
$env:Kafka__BootstrapServers = 'localhost:19092'
$env:Storage__Bucket = 'fiap-videos'
$env:Storage__ServiceUrl = 'http://127.0.0.1:19000'
dotnet run --project src/VideoProcessor/FIAP.X.VideoProcessor.Worker -- --kafka
```

Para processar um arquivo diretamente, use o [modo local do Worker](estrutura-do-projeto.md#executar-o-video-processor-localmente). Na AWS, configure a região em `Storage__Region` e use a cadeia padrão de credenciais do SDK para o bucket S3, deixando `Storage__ServiceUrl` vazio.

## Contratos e entrega

Os tipos e os nomes dos tópicos ficam em [FIAP.X.Shared.Messaging](../src/Shared/FIAP.X.Shared.Messaging/VideoMessages.cs). Os comandos e eventos usam o envelope `messageId`, `videoId`, `type` e `data`. O campo `videoPath` identifica uma chave no bucket configurado.

| Tópico | Conteúdo |
| --- | --- |
| `video.commands` | `ProcessVideo` com a chave do original e a data do pedido |
| `video.events` | `VideoProcessingStarted`, seguido de `VideoProcessingCompleted` ou `VideoProcessingFailed` |
| `video.commands.dlq` | Registro inválido com chave, valor, partição, offset e motivo da rejeição |
| `video.events.dlq` | Eventos rejeitados pelo Video Service e motivo da rejeição |

Cada instância processa um vídeo por vez. O padrão é de até três tentativas para erros transitórios, com cinco minutos por tentativa. Esses limites podem ser alterados com `Kafka__MaxAttempts` e `Kafka__JobTimeoutSeconds`. O grupo padrão é `video-processor` e pode ser configurado com `Kafka__GroupId`.

O Worker confirma o offset depois que o Kafka confirma o evento final ou o registro na DLQ. Se o Worker parar entre a publicação e a confirmação do offset, o comando pode ser entregue novamente. Cada execução grava o ZIP em uma chave própria. O consumidor de eventos precisa tolerar duplicatas.
