# FIAP X — Upload, listagem, recuperação e exclusão de vídeos

`POST /videos` recebe um arquivo no campo `video` de um formulário `multipart/form-data`. A API lê o proprietário da claim `sub` do JWT validado. Se o envio for aceito, responde `202 Accepted` com `videoId` e `status: Pending`.

O `UploadVideoUseCase` salva o original no MinIO com uma chave única e chama o `IVideoRepository` do domínio. Na infraestrutura, o `VideoMapper` converte entre `Video` e `VideoEntity`. O `VideoRepository` grava a `VideoEntity` em `videos` e o comando `ProcessVideo`, representado por `OutboxMessageEntity`, em `outbox_messages`, na mesma transação. A mensagem fica pendente para publicação. [Transações no EF Core](https://learn.microsoft.com/en-us/ef/core/saving/transactions)

Se o PostgreSQL rejeitar a transação, o serviço tenta remover o original. Se houver uma perda de conexão e o resultado da transação ficar incerto, o objeto é preservado para evitar que um registro já confirmado aponte para um arquivo removido.

`GET /videos/{videoId}` retorna o arquivo original como anexo com o nome registrado no upload, inclusive quando o vídeo está em `Pending`. O `GetVideoUseCase` busca o registro pelo ID e pela claim `sub` do JWT antes de abrir o arquivo no MinIO. A API responde `404 Not Found` se o vídeo não estiver disponível para o usuário autenticado.

## Consultar os detalhes de um vídeo

Em **Histórico**, clique no nome do vídeo para abrir os detalhes. A tela consulta `GET /videos/{videoId}/details` ao abrir o painel e quando o status muda enquanto ele está aberto. A API responde `401` sem autenticação e `404` se o vídeo não existir ou pertencer a outro usuário.

```powershell
curl.exe --fail -H "Authorization: Bearer $token" "http://127.0.0.1:15127/videos/$videoId/details"
```

Exemplo de resposta para um vídeo concluído

```json
{
  "videoId": "81e48969-8110-4b62-8c8b-391c70e949fe",
  "originalName": "aula.mp4",
  "sizeBytes": 1048576,
  "uploadedAt": "2026-12-20T15:30:00+00:00",
  "status": "Completed",
  "processingStartedAt": "2026-12-20T15:30:04+00:00",
  "processingFinishedAt": "2026-12-20T15:30:05.750+00:00",
  "processingDurationSeconds": 1.75,
  "frameCount": 12,
  "failureReason": null,
  "zipAvailable": true
}
```

A duração considera o intervalo entre os eventos de início e de conclusão ou falha, sem o tempo de fila. Se faltar um dos horários ou o fim for anterior ao início, a duração será `null`. Isso inclui vídeos processados antes da migração `VideoProcessingTimes`.

O campo `failureReason` informa o motivo em caso de falha. Para vídeos concluídos, `frameCount` informa a quantidade de imagens e `zipAvailable` indica se há uma chave de ZIP registrada. A consulta usa apenas o PostgreSQL. A existência do arquivo no S3 é verificada no download.

## Baixar o ZIP processado

`GET /videos/{videoId}/download` entrega ao proprietário o ZIP de imagens quando o vídeo está em `Completed`. A resposta é um anexo `application/zip` com a extensão do nome original trocada por `.zip`. Por exemplo, `aula.mp4` gera `aula.zip`.

Com o token e o ID do vídeo, execute no Compose local:

```powershell
curl.exe --fail -H "Authorization: Bearer $token" -OJ "http://127.0.0.1:15127/videos/$videoId/download"
```

A API retorna `409 Conflict` se o processamento estiver pendente, em andamento, tiver falhado ou não houver uma chave de ZIP registrada. Um vídeo inexistente, de outro usuário ou com o arquivo ausente no armazenamento retorna `404 Not Found`.

## Excluir um vídeo

Em **Histórico**, clique na lixeira ao lado do vídeo e confirme a exclusão. A API aceita `DELETE /videos/{videoId}` em qualquer estado do processamento. Use o token do proprietário e o ID do vídeo que deseja excluir.

```powershell
curl.exe -i -X DELETE -H "Authorization: Bearer $token" "http://127.0.0.1:15127/videos/$videoId"
```

A API responde `204 No Content` quando remove os arquivos e o registro. Sem autenticação, responde `401`. Um vídeo inexistente, já excluído ou de outra conta retorna `404` antes de qualquer acesso ao armazenamento.

O serviço apaga o original e todos os objetos do prefixo `outputs/{videoId}/`, incluindo ZIPs de reprocessamentos. O PostgreSQL exclui as mensagens de Outbox relacionadas por cascata. Se um processamento em andamento enviar um ZIP depois da limpeza, o worker verifica a ausência do original e remove o novo ZIP.

O S3 e o PostgreSQL não compartilham uma transação. Se a limpeza falhar, o registro continua disponível para repetir a exclusão, mesmo que parte dos arquivos já tenha sido apagada. Em um bucket com versionamento, a operação remove a versão corrente da visualização normal. Versões anteriores seguem a política de retenção do bucket.

No S3, o Video Service precisa de `s3:ListBucket` no prefixo de saída e de `s3:DeleteObject` para originais e saídas. O worker também precisa poder consultar o original, distinguir uma chave ausente e apagar o ZIP que gerou.

## Processamento assíncrono

O [OutboxPublisherWorker](../src/VideoService/FIAP.X.VideoService.Infrastructure/Messaging/OutboxPublisherWorker.cs) publica o comando em `video.commands` com o ID do vídeo como chave. O worker bloqueia uma linha por vez e só preenche `PublishedAt` após a confirmação do Kafka. Se a publicação falhar, a linha continua pendente para outra tentativa.

O [VideoEventsConsumerWorker](../src/VideoService/FIAP.X.VideoService.Infrastructure/Messaging/VideoEventsConsumerWorker.cs) lê `video.events` no grupo `video-service`. O caso de uso `ApplyVideoEvent` valida o evento e aplica a mudança ao vídeo.

| Evento | Status em `GET /videos` | Dados gravados no banco |
| --- | --- | --- |
| `VideoProcessingStarted` | `Processing` | ID do evento e horário de início |
| `VideoProcessingCompleted` | `Completed` | ID do evento, horário de término, chave do ZIP e quantidade de imagens |
| `VideoProcessingFailed` | `Failed` | ID do evento, horário de término e motivo da falha |

O primeiro resultado final prevalece. Se uma mensagem for entregue novamente ou o início chegar depois da conclusão, o vídeo mantém o resultado. O consumidor confirma a leitura após a operação no banco. Eventos inválidos ou de vídeos ausentes vão para `video.events.dlq` antes da confirmação. Em falhas de infraestrutura, o consumidor retoma a leitura a partir do último offset confirmado.

## Avisos de falha por e-mail

O upload usa a claim `email` do JWT validado. O endereço fica no Video Service e não passa pelo Kafka, pelo formulário de upload ou pelas respostas da API. Vídeos antigos e tokens sem um endereço válido continuam funcionando sem gerar avisos.

O primeiro evento que leva o vídeo a `Failed` agenda o aviso na mesma gravação no PostgreSQL. O [FailureEmailWorker](../src/VideoService/FIAP.X.VideoService.Infrastructure/Email/FailureEmailWorker.cs) seleciona um vídeo por vez com `FOR UPDATE SKIP LOCKED`. O [SendFailureEmail](../src/VideoService/FIAP.X.VideoService.Application/UseCases/Videos/SendFailureEmail/SendFailureEmailUseCase.cs) informa o nome e o ID do vídeo, o motivo em português e como tentar novamente. Um motivo desconhecido recebe uma mensagem genérica.

O worker espera até 15 segundos por tentativa. Se o envio falhar, tenta novamente após 5 segundos, 30 segundos, 2 minutos, 10 minutos, 1 hora e 6 horas. A tabela `videos` registra a contagem em `EmailAttempts`, o próximo envio em `NextEmailAttemptAt` e o aceite do provedor em `EmailSentAt`. Após a última falha, o worker registra um erro no log. O endereço é apagado quando o vídeo termina com sucesso, quando o provedor aceita a mensagem ou quando as tentativas se esgotam. Excluir o vídeo remove um aviso ainda pendente.

Eventos Kafka repetidos não agendam novos avisos. Se o provedor aceitar a mensagem e o processo cair antes da confirmação no PostgreSQL, uma nova tentativa pode gerar uma cópia.

### Testar no Docker Compose

1. Na raiz do projeto, execute `docker compose -f src/docker-compose.yml up -d --build`. O Video Service aplica a migração `VideoFailureEmails` na inicialização.
2. Crie um arquivo inválido com `Set-Content -Path "$env:TEMP/falha.mp4" -Value "teste"` no PowerShell. Faça login no [FIAP X](http://127.0.0.1:5173) e envie o arquivo. A extensão permite o upload e o conteúdo provoca falha na extração.
3. Aguarde **Falhou** no Histórico. Abra o [Mailpit](http://127.0.0.1:8025) e confira o destinatário e o identificador do vídeo. O Mailpit captura as mensagens de todas as contas locais sem encaminhá-las para fora do Compose. O SMTP fica na rede interna em `mailpit:1025`.

### Configurar o Amazon SES na AWS

Configure estas variáveis no **Video Service** do ambiente AWS. Substitua o remetente pelo endereço verificado na região escolhida.

```dotenv
Email__Provider=SES
Email__From=remetente@example.com
Email__Region=us-east-1
```

1. [Verifique o remetente no SES](https://docs.aws.amazon.com/ses/latest/dg/creating-identities.html). Pode ser um endereço individual. No [sandbox do SES](https://docs.aws.amazon.com/ses/latest/dg/request-production-access.html), verifique também as contas destinatárias da demonstração na mesma região.
2. Conceda à role do Video Service a [permissão IAM](https://docs.aws.amazon.com/ses/latest/dg/control-user-access.html) `ses:SendEmail` limitada à identidade remetente, por exemplo `arn:aws:ses:us-east-1:123456789012:identity/remetente@example.com`. O SDK usa as credenciais do ambiente. As credenciais do MinIO no Compose são exclusivas do ambiente local.
3. Aplique a migração antes de iniciar a nova versão ou habilite `Database__MigrateOnStartup=true`. Sem `Email__Provider` e `Email__From`, o worker fica desligado e os avisos pendentes aguardam a configuração.

O cadastro atual valida o formato do e-mail. Antes de abrir o serviço ao público, confirme a titularidade do endereço no cadastro para evitar envios a terceiros.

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

Inicie o Compose completo para incluir o Video Processor. Siga o [guia do Auth Service](auth-service.md#criar-uma-conta-e-consultar-os-vídeos) para obter `$token` e envie um MP4 válido. Repita a consulta ao histórico para acompanhar o resultado.

```powershell
docker compose -f src/docker-compose.yml up -d --build
# Após o login
curl.exe -i -H "Authorization: Bearer $token" -F "video=@./video.mp4" http://127.0.0.1:15127/videos
curl.exe -H "Authorization: Bearer $token" http://127.0.0.1:15127/videos
```

O Compose define `Kafka__BootstrapServers=kafka:9092`. Para depurar o Video Service com `dotnet run`, inicie as dependências com `docker compose -f src/docker-compose.yml up -d postgres video-processor` e defina `$env:Kafka__BootstrapServers = 'localhost:19092'` no terminal da API. Sem essa variável, a API permite testar o upload isoladamente e mantém os comandos pendentes até que os workers sejam habilitados.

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
