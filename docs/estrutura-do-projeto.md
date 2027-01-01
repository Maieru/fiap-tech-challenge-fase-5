# FIAP X — Estrutura do projeto

O repositório reúne três microsserviços em C# e .NET 10. A solução geral [`src/FIAP.X.slnx`](../src/FIAP.X.slnx) agrupa os **11 projetos dos serviços**, as bibliotecas compartilhadas de resultados, mensageria e observabilidade e os **12 projetos xUnit**. Cada microsserviço também tem uma solução própria.

## Organização do repositório

```text
.
├── README.md
├── docs/
│   ├── azure.md
│   ├── Enunciado/
│   ├── codigo-original.md
│   ├── como-criar-um-caso-de-uso.md
│   ├── estrutura-do-projeto.md
│   ├── separacao-dos-microsservicos.md
│   ├── tecnologias.md
│   ├── video-processor.md
│   └── video-service.md
├── infra/
│   ├── bootstrap/
│   ├── shared/
│   ├── platform/
│   ├── database/
│   ├── messaging/
│   ├── notifications/
│   ├── observability/
│   └── applications/
├── src/
│   ├── FIAP.X.slnx
│   ├── AuthService/
│   ├── Frontend/
│   ├── observability/
│   ├── Shared/
│   ├── VideoService/
│   ├── VideoProcessor/
│   └── docker-compose.yml
└── tests/
    ├── Architecture/
    ├── AuthService/
    ├── Shared/
    ├── VideoService/
    └── VideoProcessor/
```

| Microsserviço | Projetos | Solução individual |
| --- | --- | --- |
| Auth Service | `API`, `Application`, `Domain` e `Infrastructure` | [FIAP.X.AuthService.API.slnx](../src/AuthService/FIAP.X.AuthService.API.slnx) |
| Video Service | `API`, `Application`, `Domain` e `Infrastructure` | [FIAP.X.VideoService.API.slnx](../src/VideoService/FIAP.X.VideoService.API.slnx) |
| Video Processor | `Worker`, `Application` e `Infrastructure` | [FIAP.X.VideoProcessor.Worker.slnx](../src/VideoProcessor/FIAP.X.VideoProcessor.Worker.slnx) |

Cada projeto segue o nome `FIAP.X.<Serviço>.<Camada>`. Por exemplo, o domínio do Video Service fica em `src/VideoService/FIAP.X.VideoService.Domain/`.

Consulte [Como criar um caso de uso](como-criar-um-caso-de-uso.md) para acompanhar a implementação desde a entidade de domínio até a action e os testes. O [guia do Video Service](video-service.md) mostra como testar o upload e verificar o registro `Pending`.

## Camadas e referências

As regras abaixo tratam de referências diretas entre projetos .NET, expressas por `ProjectReference`. As referências entre camadas ficam dentro de cada microsserviço. `Application` também pode referenciar as bibliotecas compartilhadas de resultados e mensageria.

| Camada | O que colocar nela | Referências permitidas |
| --- | --- | --- |
| `Domain` | Entidades e regras de negócio | Nenhum outro projeto |
| `Application` | Casos de uso e interfaces usadas por eles | `Domain`, `FIAP.X.Shared.Results` e `FIAP.X.Shared.Messaging` |
| `Infrastructure` | Implementações de persistência, mensageria e armazenamento | `Application` e `Domain` |
| `API` | Endpoints HTTP e configuração da aplicação | Sem restrição por camada |
| `Worker` | Processo em segundo plano e configuração do processador | Sem restrição por camada |

As APIs e o Worker registram a [configuração compartilhada do OpenTelemetry](../src/Shared/FIAP.X.Shared.Observability/OpenTelemetryConfiguration.cs) no `Program.cs`. Consulte o [guia de monitoramento](monitoramento.md) para verificar a telemetria no Grafana.

## Result pattern

Os três microsserviços usam o contrato de [`FIAP.X.Shared.Results`](../src/Shared/FIAP.X.Shared.Results/Result.cs). Uma operação retorna `Result<T>.Success(valor)` ou `Result<T>.Failure(erro)`. O consumidor consulta `IsSuccess` antes de acessar `Value`. Em JSON, uma falha sempre é representada com `Value` igual a `null`, inclusive para `Result<int>`.

O Video Processor já usa esse contrato para comunicar falhas esperadas. Um vídeo ausente resulta em `NotFound`, um ZIP existente em `Conflict` e um vídeo que o FFmpeg não consegue processar em `UnprocessableEntity`. O cancelamento segue o contrato assíncrono do .NET e se propaga como `OperationCanceledException`.

## Executar o Video Processor localmente

Disponibilize o executável no `PATH` ou defina `FFMPEG_PATH` com o caminho completo do binário. O Worker extrai uma imagem PNG por segundo e salva o ZIP no destino informado. Escolha um destino novo, pois o Worker preserva arquivos existentes. [Download do FFmpeg](https://ffmpeg.org/download.html)

```powershell
dotnet run --project src/VideoProcessor/FIAP.X.VideoProcessor.Worker -- "./meu video.mp4" "./artefatos/frames.zip"
```

A execução local recebe um vídeo por vez. O [modo Kafka do Video Processor](video-processor.md) usa os contratos compartilhados e Azure Blob Storage ou Azurite.

O [VideoCloudClients](../src/Shared/Azure/VideoCloudClients.cs) centraliza o acesso aos blobs e as opções do protocolo Kafka. O projeto Infrastructure do Video Service e o Worker do Video Processor compilam esse arquivo como vínculo. Os projetos de domínio e aplicação continuam independentes dos SDKs de nuvem. Consulte o [plano para o Azure](azure.md).
