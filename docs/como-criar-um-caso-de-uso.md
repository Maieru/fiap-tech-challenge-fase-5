# Como criar um caso de uso no FIAP X

Este guia acompanha duas operações do Video Service. O **upload** mostra como criar uma entidade, guardar o arquivo e registrar o pedido de processamento. O **download** mostra como acrescentar uma operação à mesma entidade. No fim, há um roteiro para projetar uma consulta de status.

| Operação implementada | Entrada HTTP | Resultado esperado |
| --- | --- | --- |
| `UploadVideo` | `POST /videos` com o campo `video` | `202 Accepted` com `videoId` e `status` igual a `Pending` |
| `GetVideo` | `GET /videos/{videoId}` | `200 OK` com o arquivo original como anexo |

Comece pela [solução do Video Service](../src/VideoService/FIAP.X.VideoService.API.slnx). Os caminhos abreviados como `Domain/Entities` correspondem a `src/VideoService/FIAP.X.VideoService.Domain/Entities`. Execute os comandos deste guia na raiz do repositório.

## 1. Defina a operação e o que ela pode alterar

Escreva um cenário de sucesso e os casos de falha antes de criar os arquivos. Para o download, o cenário é “como proprietário, quero recuperar o arquivo que enviei, mesmo enquanto ele está pendente”.

- **Identidade.** O cliente informa o ID do vídeo pela rota. A API extrai o ID do proprietário da claim `sub` do JWT validado.
- **Acesso.** A busca combina os dois IDs. Um vídeo de outro usuário e um ID desconhecido produzem o mesmo `404`.
- **Dados.** O PostgreSQL fornece o nome original e a chave do objeto. O Blob Storage fornece os bytes.
- **Efeitos.** O download é uma leitura. O upload cria um objeto, uma linha em `videos` e uma em `outbox_messages`.

Essa descrição determina o que implementar. Para um conceito novo, comece pela entidade. Para uma operação sobre um conceito existente, procure primeiro os métodos disponíveis na entidade e no repositório. Cada operação ganha sua própria pasta em `Application/UseCases`.

## 2. Modele a entidade no domínio

Crie a classe em `Domain/Entities/<Entidade>.cs`. Defina a identidade, os dados que descrevem o negócio e as regras de criação e alteração. Use nomes em inglês, como no código atual. Coloque os estados em `Domain/Enums` quando fizerem parte do vocabulário do serviço.

No Video Service, `Video` tem construtor privado e propriedades de leitura. O método de fábrica escolhido depende da origem dos dados. [Video.cs](../src/VideoService/FIAP.X.VideoService.Domain/Entities/Video.cs) · [VideoStatus.cs](../src/VideoService/FIAP.X.VideoService.Domain/Enums/VideoStatus.cs)

| Método | Quem chama | Responsabilidade |
| --- | --- | --- |
| `Video.Create(...)` | `UploadVideoUseCase` | Criar um vídeo com o ID usado na chave do objeto e definir o estado inicial `Pending` |
| `Video.Rehydrate(..., processing)` | `VideoMapper.ToDomain` | Reconstruir o vídeo com a identidade, a data e o estado lidos do banco |

Usar `Create` na leitura faria todo registro voltar como `Pending`. O método `Rehydrate` preserva também os estados `Processing`, `Completed` e `Failed` e os dados do processamento.

No exemplo de oficina, `Cliente` concentra validações e oferece métodos como `UpdateName`. Para uma nova alteração de estado, defina na entidade quais transições são válidas. O caso de uso carrega o objeto, solicita a mudança e coordena a persistência. [Cliente.cs](https://github.com/Maieru/fiap-tech-challenge/blob/main/src/FIAP.TechChallenge.OS.Domain/Entities/Cliente.cs) · [AtualizarClienteUseCase.cs](https://github.com/Maieru/fiap-tech-challenge/blob/main/src/FIAP.TechChallenge.OS.Application/UseCases/Clientes/AtualizarCliente/AtualizarClienteUseCase.cs)

**Atenção às referências.** Na oficina, o próprio domínio define `Result<T>`. No FIAP X, esse tipo está em `Shared.Results` e o teste de arquitetura exige que `Domain` tenha zero referências a outros projetos. Por isso, as fábricas de `Video` retornam `Video` e o caso de uso traduz as falhas esperadas em `Result<T>`. [Regras de arquitetura](../tests/Architecture/ProjectReferenceTests.cs) · [Result.cs](../src/Shared/FIAP.X.Shared.Results/Result.cs)

## 3. Especifique os contratos de acesso aos dados

Use um repositório por entidade de negócio. Acrescente ao contrato as operações de que o caso de uso precisa. Para `Video`, a gravação e a leitura pertencem à mesma interface. [IVideoRepository.cs](../src/VideoService/FIAP.X.VideoService.Domain/Interfaces/IVideoRepository.cs) · [IClienteRepository.cs](https://github.com/Maieru/fiap-tech-challenge/blob/main/src/FIAP.TechChallenge.OS.Domain/Interfaces/IClienteRepository.cs)

```csharp
Task<Video?> GetByIdForOwnerAsync(Guid videoId, string ownerId, CancellationToken cancellationToken = default);
Task<bool> AddAsync(Video video, CancellationToken cancellationToken = default);
```

Defina o significado de cada retorno antes de implementar a infraestrutura. Aqui, `null` significa que a consulta não encontrou um vídeo para aquele proprietário. Em `AddAsync`, `false` confirma que o PostgreSQL rejeitou a gravação. Uma exceção pode indicar que o resultado da transação é incerto. Essa distinção determina se é seguro apagar o arquivo enviado.

Para recursos externos, declare em `Application/Abstractions` a interface consumida pelo caso de uso. O serviço usa `IVideoStorage` para enviar, abrir e excluir objetos. A implementação `BlobVideoStorage` conhece o contêiner, o cliente de blobs e os erros do provedor. Os casos de uso recebem uma chave e um `Stream`. [IVideoStorage.cs](../src/VideoService/FIAP.X.VideoService.Application/Abstractions/IVideoStorage.cs) · [BlobVideoStorage.cs](../src/VideoService/FIAP.X.VideoService.Infrastructure/Storage/BlobVideoStorage.cs)

## 4. Crie a representação do banco e o mapper

### Entidade de persistência

Crie `Infrastructure/Persistence/Entities/<Entidade>Entity.cs` para cada modelo persistido. Mapeie os campos em `VideoDbContext.OnModelCreating` e exponha o respectivo `DbSet`. Na referência, `ClienteEntity` usa atributos do EF Core. O Video Service concentra a configuração das tabelas no contexto. [ClienteEntity.cs](https://github.com/Maieru/fiap-tech-challenge/blob/main/src/FIAP.TechChallenge.OS.Infrastructure/Persistence/Entities/ClienteEntity.cs) · [VideoEntity.cs](../src/VideoService/FIAP.X.VideoService.Infrastructure/Persistence/Entities/VideoEntity.cs) · [VideoDbContext.cs](../src/VideoService/FIAP.X.VideoService.Infrastructure/Persistence/VideoDbContext.cs)

| Dado | Domínio | Persistência | Decisão |
| --- | --- | --- | --- |
| Identidade | `Video.Id` | `VideoEntity.Id` | O caso de uso gera o `Guid` antes do upload. O EF usa `ValueGeneratedNever()`. |
| Proprietário | `OwnerId` | Texto de até 255 caracteres | Permite buscar o vídeo dentro da conta autenticada. |
| Nome original | `OriginalName` | Texto de até 255 caracteres | Fornece o nome do anexo no download. |
| Arquivo | `ObjectKey` | Texto de até 512 caracteres | Localiza o objeto no armazenamento, mesmo se dois arquivos tiverem o mesmo nome. |
| Estado | `VideoStatus` | `string` de até 32 caracteres | O mapper converte entre o enum e sua representação textual. |
| Tamanho e data | `SizeBytes`, `UploadedAt` | `long`, `DateTimeOffset` | Preservam os metadados do envio. |

### Conversão entre domínio e persistência

Crie uma classe estática em `Infrastructure/Persistence/Mappers`. Confira as duas direções com os mesmos dados. [ClienteMapper.cs](https://github.com/Maieru/fiap-tech-challenge/blob/main/src/FIAP.TechChallenge.OS.Infrastructure/Persistence/Mappers/ClienteMapper.cs) · [VideoMapper.cs](../src/VideoService/FIAP.X.VideoService.Infrastructure/Persistence/Mappers/VideoMapper.cs)

- `ToEntity(video)` copia os campos e grava `video.Status.ToString()`.
- `ToDomain(entity)` verifica o ID e o estado salvo. Se ambos forem válidos, chama `Video.Rehydrate` e devolve `Result<Video>.Success(video)`. Um ID vazio ou estado desconhecido indica inconsistência dos dados e gera uma falha interna.

### Migração

Se a operação alterar o esquema, atualize o contexto e gere a migração em `Infrastructure/Persistence/Migrations`. Configure a conexão local conforme o [guia do Video Service](video-service.md). Com o `dotnet-ef` instalado, substitua `NomeDaAlteracao` por um nome descritivo.

```powershell
$infra = 'src/VideoService/FIAP.X.VideoService.Infrastructure'
$api = 'src/VideoService/FIAP.X.VideoService.API'
dotnet ef migrations add NomeDaAlteracao --project $infra --startup-project $api --output-dir Persistence/Migrations
dotnet ef migrations has-pending-model-changes --project $infra --startup-project $api
```

Revise `Up`, `Down` e o snapshot gerado. O segundo comando compara o modelo com o snapshot. Para aplicar a migração ao banco local configurado, execute `dotnet ef database update --project $infra --startup-project $api`. O Compose local também aplica as migrações na inicialização com `Database__MigrateOnStartup=true`. Uma consulta que usa apenas os campos existentes, como `GetVideo`, dispensa uma nova migração.

## 5. Implemente o repositório

Crie `Infrastructure/Persistence/Repositories/<Entidade>Repository.cs`, implemente a interface do domínio e receba o contexto pelo construtor. O repositório usa o mapper para entregar objetos do domínio ao caso de uso. [ClienteRepository.cs](https://github.com/Maieru/fiap-tech-challenge/blob/main/src/FIAP.TechChallenge.OS.Infrastructure/Persistence/Repositories/ClienteRepository.cs) · [VideoRepository.cs](../src/VideoService/FIAP.X.VideoService.Infrastructure/Persistence/Repositories/VideoRepository.cs)

**Leitura.** Use `AsNoTracking()` quando o registro será apenas consultado. Aplique a restrição de proprietário na própria consulta.

```csharp
var entity = await db.Videos.AsNoTracking()
    .SingleOrDefaultAsync(video => video.Id == videoId && video.OwnerId == ownerId, cancellationToken);
```

Se a consulta retornar uma linha, passe-a para `VideoMapper.ToDomain`. O repositório atual lança `InvalidOperationException` em caso de inconsistência no mapeamento. Assim, apenas a ausência do registro produz `null` e segue para o caminho de `404`.

**Gravação com Outbox.** O upload precisa solicitar o processamento do vídeo. `VideoRepository.AddAsync` prepara a linha de vídeo e a mensagem `ProcessVideo` com a mesma identidade. O EF Core grava as duas linhas em uma única transação.

```csharp
db.Videos.Add(videoEntity);
db.OutboxMessages.Add(outboxEntity);
await db.SaveChangesAsync(cancellationToken);
```

O contrato da mensagem fica em `Shared.Messaging`. A aplicação monta o conteúdo com a chave do objeto e a data do envio. A infraestrutura serializa a mensagem e registra o tópico `video.commands`, a chave e o payload. `OutboxMessageEntity` é um registro técnico dessa transação. A publicação no Kafka é uma etapa posterior e a mensagem fica pendente no banco. [VideoMessages.cs](../src/Shared/FIAP.X.Shared.Messaging/VideoMessages.cs) · [ProcessVideoMessage.cs](../src/VideoService/FIAP.X.VideoService.Application/Messaging/ProcessVideoMessage.cs) · [OutboxMessageEntity.cs](../src/VideoService/FIAP.X.VideoService.Infrastructure/Persistence/Entities/OutboxMessageEntity.cs)

## 6. Crie os quatro arquivos da operação

Use `Application/UseCases/<Entidades>/<VerboEntidade>/`. A estrutura se repete para consultas, inclusões, alterações e exclusões. A operação define quais dados entram, qual resposta sai e quais dependências serão usadas. [AtualizarClienteUseCase.cs](https://github.com/Maieru/fiap-tech-challenge/blob/main/src/FIAP.TechChallenge.OS.Application/UseCases/Clientes/AtualizarCliente/AtualizarClienteUseCase.cs) · [ExcluirUsuarioUseCase.cs](https://github.com/Maieru/fiap-tech-challenge/blob/main/src/FIAP.TechChallenge.OS.Application/UseCases/Usuarios/ExcluirUsuario/ExcluirUsuarioUseCase.cs)

```text
Application/UseCases/Videos/
├── GetVideo/
│   ├── GetVideoCommand.cs
│   ├── GetVideoResponse.cs
│   ├── IGetVideoUseCase.cs
│   └── GetVideoUseCase.cs
└── UploadVideo/
    ├── UploadVideoCommand.cs
    ├── UploadVideoResponse.cs
    ├── IUploadVideoUseCase.cs
    └── UploadVideoUseCase.cs
```

Os trechos a seguir usam o namespace `FIAP.X.VideoService.Application.UseCases.Videos.GetVideo`. Cada tipo fica no arquivo de mesmo nome. Os links levam aos arquivos completos, com os respectivos `using`.

### Command e Response

Declare os dados necessários à execução no comando. Na resposta, exponha os dados que o consumidor precisa. Para o download, o ID do proprietário vem da API e a chave interna de armazenamento fica dentro do serviço. [GetVideoCommand.cs](../src/VideoService/FIAP.X.VideoService.Application/UseCases/Videos/GetVideo/GetVideoCommand.cs) · [GetVideoResponse.cs](../src/VideoService/FIAP.X.VideoService.Application/UseCases/Videos/GetVideo/GetVideoResponse.cs)

```csharp
public sealed class GetVideoCommand
{
    public Guid VideoId { get; init; }
    public string OwnerId { get; init; } = string.Empty;
}

public sealed class GetVideoResponse
{
    public string FileName { get; init; } = string.Empty;
    public required Stream Content { get; init; }
}
```

O upload faz o caminho inverso. A API abre o `IFormFile` e preenche `OwnerId`, `NotificationEmail`, `FileName`, `Length` e `Content` no comando. A resposta contém apenas `VideoId` e `Status`. [UploadVideoCommand.cs](../src/VideoService/FIAP.X.VideoService.Application/UseCases/Videos/UploadVideo/UploadVideoCommand.cs) · [UploadVideoResponse.cs](../src/VideoService/FIAP.X.VideoService.Application/UseCases/Videos/UploadVideo/UploadVideoResponse.cs)

### Interface

Exponha um único `ExecuteAsync`. O retorno `Result<TResponse>` permite que a aplicação comunique sucesso ou uma falha esperada. Passe o `CancellationToken` até o banco e o armazenamento. [IGetVideoUseCase.cs](../src/VideoService/FIAP.X.VideoService.Application/UseCases/Videos/GetVideo/IGetVideoUseCase.cs)

```csharp
public interface IGetVideoUseCase
{
    Task<Result<GetVideoResponse>> ExecuteAsync(GetVideoCommand command, CancellationToken cancellationToken = default);
}
```

### Implementação

Injete as interfaces necessárias no construtor do caso de uso. Valide a entrada antes de fazer chamadas externas. Interrompa o fluxo na primeira falha e construa a resposta depois que todas as operações necessárias terminarem. [GetVideoUseCase.cs](../src/VideoService/FIAP.X.VideoService.Application/UseCases/Videos/GetVideo/GetVideoUseCase.cs)

```csharp
public sealed class GetVideoUseCase(IVideoRepository videoRepository, IVideoStorage storage) : IGetVideoUseCase
{
    public async Task<Result<GetVideoResponse>> ExecuteAsync(GetVideoCommand command, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(command.OwnerId) || command.OwnerId.Length > VideoUploadLimits.MaxOwnerIdLength)
            return Result<GetVideoResponse>.Failure(Error.Unauthorized("A valid user identifier is required."));

        if (command.VideoId == Guid.Empty)
            return Result<GetVideoResponse>.Failure(Error.BadRequest("A valid video identifier is required."));

        var video = await videoRepository.GetByIdForOwnerAsync(command.VideoId, command.OwnerId, cancellationToken);
        if (video is null)
            return Result<GetVideoResponse>.Failure(Error.NotFound("Video not found."));

        var content = await storage.OpenReadAsync(video.ObjectKey, cancellationToken);
        if (!content.IsSuccess)
            return Result<GetVideoResponse>.Failure(content.Error);

        return Result<GetVideoResponse>.Success(new GetVideoResponse
        {
            FileName = video.OriginalName,
            Content = content.Value
        });
    }
}
```

O arquivo só é aberto depois que o repositório encontra o vídeo do proprietário. O caso de uso entrega o stream aberto à API, que o passa para `File(...)`. Fechar esse stream dentro do caso de uso impediria o envio do conteúdo. No upload, a própria action abre a origem e a descarta com `await using` após executar o caso de uso.

## 7. Trate falhas parciais nas operações de escrita

O Blob Storage fica fora da transação do PostgreSQL. No upload, valide o proprietário, o nome, a extensão e o tamanho de 1 byte a 100 MiB. Gere o ID e a chave `uploads/{id}.{extensão}`, envie o arquivo e só então crie o `Video` e chame `AddAsync`. [UploadVideoUseCase.cs](../src/VideoService/FIAP.X.VideoService.Application/UseCases/Videos/UploadVideo/UploadVideoUseCase.cs) · [VideoUploadLimits.cs](../src/VideoService/FIAP.X.VideoService.Application/VideoUploadLimits.cs)

| Situação | Como o fluxo responde |
| --- | --- |
| O Blob Storage rejeita o envio | Devolve a falha antes de chamar o repositório. |
| O banco confirma a rejeição com `false` | Tenta apagar o objeto com um prazo independente de cinco segundos e retorna erro interno. |
| A conexão cai e o resultado do commit é incerto | A exceção se propaga. O objeto é preservado porque o commit pode ter ocorrido. |
| O banco confirma a gravação | Devolve o ID e o estado `Pending`. O processamento ainda precisa acontecer. |

Para uma nova escrita, identifique quais mudanças compartilham uma transação e quais precisam de compensação. Em especial, uma tentativa de limpeza após um commit incerto pode apagar o arquivo de um registro válido.

## 8. Registre as dependências

Adicione o par interface e implementação em `AddApplication()`. O projeto de referência descobre os casos de uso por reflexão. No Video Service o registro é explícito, portanto cada operação nova precisa de uma linha. [ApplicationDependencyInjection da oficina](https://github.com/Maieru/fiap-tech-challenge/blob/main/src/FIAP.TechChallenge.OS.Application/ApplicationDependencyInjection.cs) · [ApplicationDependencyInjection do Video Service](../src/VideoService/FIAP.X.VideoService.Application/ApplicationDependencyInjection.cs)

```csharp
services.AddScoped<IGetVideoUseCase, GetVideoUseCase>();
services.AddScoped<IUploadVideoUseCase, UploadVideoUseCase>();
```

Em `AddInfrastructure(configuration)`, registre cada implementação externa nova. O contexto, o repositório e o armazenamento têm escopo de requisição. O cliente `BlobContainerClient` é singleton. As duas operações reutilizam o mesmo registro de `IVideoRepository`. [InfrastructureDependencyInjection da oficina](https://github.com/Maieru/fiap-tech-challenge/blob/main/src/FIAP.TechChallenge.OS.Infrastructure/InfrastructureDependencyInjection.cs) · [InfrastructureDependencyInjection do Video Service](../src/VideoService/FIAP.X.VideoService.Infrastructure/InfrastructureDependencyInjection.cs)

O ponto de entrada já chama as duas extensões. [Program.cs](../src/VideoService/FIAP.X.VideoService.API/Program.cs)

```csharp
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
```

## 9. Exponha a operação na API

Para endpoints autenticados, herde de `AuthController`. A classe base aplica `[ApiController]` e `[Authorize]`, extrai `sub` e disponibiliza `UserId` antes de executar a action. Se a claim estiver ausente ou em branco, a requisição termina com `401`. [AuthController.cs](../src/VideoService/FIAP.X.VideoService.API/Controllers/AuthController.cs)

Na action, receba o caso de uso por `[FromServices]`, construa o comando com os dados HTTP e o `UserId`, passe o token de cancelamento e converta o resultado. Este trecho de `VideosController` mostra a rota e o corpo da action de download. O arquivo completo também declara os atributos de cache e de documentação. [VideosController.cs](../src/VideoService/FIAP.X.VideoService.API/Controllers/VideosController.cs)

```csharp
[HttpGet("{videoId}")]
public async Task<IActionResult> Get(Guid videoId, [FromServices] IGetVideoUseCase getVideoUseCase, CancellationToken cancellationToken)
{
    var result = await getVideoUseCase.ExecuteAsync(new GetVideoCommand { VideoId = videoId, OwnerId = UserId }, cancellationToken);
    return result.ToActionResult(this, video => File(video.Content, "application/octet-stream", video.FileName));
}
```

Escolha a resposta de sucesso conforme a operação. `result.ToActionResult(this)` devolve `200 OK` com o valor. Para o upload, `result.ToActionResult(this, Accepted)` devolve `202 Accepted`. A função passada como segundo argumento só roda em caso de sucesso. [ResultExtensions.cs](../src/VideoService/FIAP.X.VideoService.API/Extensions/ResultExtensions.cs)

| Falha em `Result<T>` | HTTP |
| --- | --- |
| `BadRequest` | 400 |
| `Unauthorized` | 401 |
| `Forbidden` | 403 |
| `NotFound` | 404 |
| `Conflict` | 409 |
| `UnprocessableEntity` | 422 |
| `InternalServerError` ou código inesperado | 500 com `ProblemDetails` |

A action também trata erros próprios do transporte. Por exemplo, se o formulário vier sem o campo `video`, o upload retorna `400` antes de abrir o stream.

## 10. Verifique o comportamento

Espelhe a pasta do caso de uso em `tests/VideoService/FIAP.X.VideoService.Tests.Application/UseCases/Videos/<Operação>/`. Nos testes de aplicação, use implementações de teste do repositório e do armazenamento para controlar o resultado de cada etapa. Verifique a resposta e os efeitos produzidos.

| Camada | O que verificar | Exemplo no projeto |
| --- | --- | --- |
| Domain | Estado inicial, reidratação e regras de transição que a operação introduzir | O projeto de domínio tem hoje o [teste de referências](../tests/Architecture/ProjectReferenceTests.cs). Acrescente testes unitários para regras novas. |
| Application | Entradas inválidas, ordem das chamadas, falhas e compensação | [UploadVideoUseCaseTests](../tests/VideoService/FIAP.X.VideoService.Tests.Application/UseCases/Videos/UploadVideo/UploadVideoUseCaseTests.cs) |
| Application | Usuário diferente, vídeo ausente, arquivo ausente e stream acessível no sucesso | [GetVideoUseCaseTests](../tests/VideoService/FIAP.X.VideoService.Tests.Application/UseCases/Videos/GetVideo/GetVideoUseCaseTests.cs) |
| Infrastructure | Preservação dos dados na conversão `Video → VideoEntity → Video` | [VideoMapperTests](../tests/VideoService/FIAP.X.VideoService.Tests.Infrastructure/Persistence/Mappers/VideoMapperTests.cs) |
| API | Resposta padrão, sucesso personalizado e conversão de erros | [ResultExtensionsTests](../tests/VideoService/FIAP.X.VideoService.Tests.API/Extensions/ResultExtensionsTests.cs) |

Execute os testes da solução do serviço. Para rodar somente os cenários do download, use o segundo comando.

```powershell
dotnet test src/VideoService/FIAP.X.VideoService.API.slnx
dotnet test tests/VideoService/FIAP.X.VideoService.Tests.Application --filter FullyQualifiedName~GetVideoUseCaseTests
```

Para conferir a integração, siga o [guia do Video Service](video-service.md). No Scalar, envie um arquivo, guarde o `videoId` e baixe o original com o mesmo usuário. Compare o nome e os bytes. Repita a consulta com outro usuário e espere `404`. Para conferir a escrita, verifique se a linha em `outbox_messages` tem o mesmo `VideoId` do vídeo e `PublishedAt` nulo enquanto a publicação estiver pendente.

## Exemplo de planejamento para a próxima operação

Suponha que a tela precise consultar o estado de um vídeo sem transferir o arquivo. **`GetVideoStatus` é um exemplo de extensão futura.** A rota proposta é `GET /videos/{videoId}/status`.

1. Reutilize `Video.Status` e `IVideoRepository.GetByIdForOwnerAsync`. A tabela já guarda os dados necessários.
2. Crie `Application/UseCases/Videos/GetVideoStatus/` com `GetVideoStatusCommand` (`VideoId`, `OwnerId`), `GetVideoStatusResponse` (`VideoId`, `Status`), `IGetVideoStatusUseCase` e `GetVideoStatusUseCase`.
3. Injete apenas `IVideoRepository`. Valide os IDs, busque o vídeo do proprietário e traduza `null` em `Error.NotFound`. No sucesso, retorne o ID e `video.Status.ToString()`. Essa consulta termina no PostgreSQL.
4. Registre `services.AddScoped<IGetVideoStatusUseCase, GetVideoStatusUseCase>();` em `AddApplication()`.
5. Em `VideosController`, receba o caso de uso por `[FromServices]`, preencha `OwnerId` com `UserId` e use `result.ToActionResult(this)`.
6. Teste o retorno de `Pending`, o ID inválido, o vídeo inexistente e a consulta por outro proprietário. A evolução para outros estados depende das regras de atualização do domínio e da persistência desses estados.
