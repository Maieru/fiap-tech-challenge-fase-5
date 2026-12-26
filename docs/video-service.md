# FIAP X — Upload, listagem e recuperação de vídeos

`POST /videos` recebe um arquivo no campo `video` de um formulário `multipart/form-data`. A API lê o proprietário da claim `sub` do JWT validado. Se o envio for aceito, responde `202 Accepted` com `videoId` e `status: Pending`.

O `UploadVideoUseCase` salva o original no MinIO com uma chave única e chama o `IVideoRepository` do domínio. Na infraestrutura, o `VideoMapper` converte entre `Video` e `VideoEntity`. O `VideoRepository` grava a `VideoEntity` em `videos` e o comando `ProcessVideo`, representado por `OutboxMessageEntity`, em `outbox_messages`, na mesma transação. A mensagem fica pendente para publicação. [Transações no EF Core](https://learn.microsoft.com/en-us/ef/core/saving/transactions)

Se o PostgreSQL rejeitar a transação, o serviço tenta remover o original. Se houver uma perda de conexão e o resultado da transação ficar incerto, o objeto é preservado para evitar que um registro já confirmado aponte para um arquivo removido.

`GET /videos/{videoId}` retorna o arquivo original como anexo com o nome registrado no upload, inclusive quando o vídeo está em `Pending`. O `GetVideoUseCase` busca o registro pelo ID e pela claim `sub` do JWT antes de abrir o arquivo no MinIO. A API responde `404 Not Found` se o vídeo não estiver disponível para o usuário autenticado.

## Listar os vídeos do usuário

`GET /videos` consulta o histórico do proprietário identificado pela claim `sub` do JWT. A API retorna `200 OK` com os envios em ordem decrescente de data, usando o ID em ordem decrescente para desempatar. Se o usuário ainda não tiver vídeos, o corpo será `{"videos":[]}`.

```json
{
  "videos": [
    {
      "videoId": "81e48969-8110-4b62-8c8b-391c70e949fe",
      "originalName": "aula.mp4",
      "sizeBytes": 1048576,
      "uploadedAt": "2026-12-20T15:30:00+00:00",
      "status": "Pending"
    }
  ]
}
```

## Experimentar no ambiente local

Para testar com uma conta no Compose, siga o [guia do Auth Service](auth-service.md). Ele mostra como criar uma conta, fazer login e consultar `GET /videos` na porta 15127.

### Executar apenas a API de vídeos com um token de desenvolvimento

Na raiz do repositório, inicie o PostgreSQL e o MinIO no Compose. Gere um JWT de desenvolvimento em um terminal que você vai usar para enviar o vídeo. O comando salva a configuração de autenticação no projeto local e a chave no armazenamento de segredos do .NET. [Tokens locais com dotnet user-jwts](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/jwt-authn?view=aspnetcore-10.0)

```powershell
docker compose -f src/docker-compose.yml up -d postgres minio-init
$project = 'src/VideoService/FIAP.X.VideoService.API/FIAP.X.VideoService.API.csproj'
$token = dotnet user-jwts create --project $project --name video-dev --audience http://localhost:5127 --output token
```

Em outro terminal, configure e inicie a API. A opção de migração automática é usada para preparar o banco local.

```powershell
$env:ConnectionStrings__Videos = 'Host=localhost;Port=15432;Database=fiap_videos;Username=fiap-local;Password=fiap-local-development'
$env:Database__MigrateOnStartup = 'true'
$env:Storage__ServiceUrl = 'http://127.0.0.1:19000'
$env:AWS_ACCESS_KEY_ID = 'fiap-local'
$env:AWS_SECRET_ACCESS_KEY = 'fiap-local-development'
dotnet run --project src/VideoService/FIAP.X.VideoService.API
```

Em desenvolvimento, abra [Scalar](http://localhost:5127/scalar) e informe o JWT no campo de autenticação Bearer para testar as operações pela interface.

Para testar pelo terminal, envie o vídeo onde você guardou o token.

```powershell
curl.exe -i -H "Authorization: Bearer $token" -F "video=@./video.mp4" http://localhost:5127/videos
```

Consulte o histórico usando o mesmo token.

```powershell
curl.exe -H "Authorization: Bearer $token" http://localhost:5127/videos
```

Para baixar o original, defina `$videoId` com o valor retornado pelo upload ou pela listagem e use o mesmo token.

```powershell
curl.exe --fail -H "Authorization: Bearer $token" -OJ "http://localhost:5127/videos/$videoId"
```

O Compose executa o Video Service em `Development` por padrão, com o [Scalar na porta 15127](http://127.0.0.1:15127/scalar). As duas APIs compartilham o emissor, o público e a chave de assinatura para debug local. O limite do arquivo é de 100 MiB.
