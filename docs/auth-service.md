# FIAP X — Cadastro e login

O Auth Service mantém as contas no PostgreSQL `auth_db`. O Video Service usa a claim `sub` do JWT como ID do proprietário de cada vídeo.

## Executar com Docker Compose

Na raiz do repositório, inicie as APIs com suas dependências. O Compose já configura o JWT e aplica as migrações dos dois bancos.

```powershell
docker compose -f src/docker-compose.yml up -d --build auth-service video-service
```

O Compose usa uma chave JWT fixa e credenciais de banco exclusivas para debug local.

As interfaces do Scalar ficam disponíveis em [Auth Service](http://127.0.0.1:15126/scalar) e [Video Service](http://127.0.0.1:15127/scalar).

## Criar uma conta e consultar os vídeos

As duas rotas recebem JSON com `email` e `password`. O cadastro remove espaços nas extremidades do e-mail e o converte para minúsculas. A senha deve ter entre 12 e 128 caracteres e não pode conter apenas espaços. O serviço preserva os espaços da senha e armazena somente o hash gerado pelo ASP.NET Core Identity.

```powershell
$auth = 'http://127.0.0.1:15126/auth'
$body = @{ email = 'teste@example.com'; password = 'Exemplo-local-123' } | ConvertTo-Json
Invoke-RestMethod "$auth/register" -Method Post -ContentType 'application/json' -Body $body
$login = Invoke-RestMethod "$auth/login" -Method Post -ContentType 'application/json' -Body $body
$token = $login.accessToken
Invoke-RestMethod 'http://127.0.0.1:15127/videos' -Headers @{ Authorization = "Bearer $token" }
```

| Rota | Sucesso | Falhas esperadas |
| --- | --- | --- |
| `POST /auth/register` | `201` com `userId` e `email` | `400` para dados inválidos e `409` para e-mail já cadastrado |
| `POST /auth/login` | `200` com `accessToken` e `expiresAt` em UTC | `400` para dados inválidos e `401` para conta desconhecida ou senha incorreta |

O JWT usa HS256 e contém `sub`, `email` e um identificador de token `jti`. Por padrão, o emissor é `fiap-auth`, o público é `fiap-video` e a validade é de 60 minutos. Após a expiração, faça login novamente.

## Executar a API de autenticação com .NET

Para executar a API na porta 5126, inicie apenas o banco de autenticação e configure a conexão. O [arquivo HTTP](../src/AuthService/FIAP.X.AuthService.API/FIAP.X.AuthService.API.http) inclui as duas requisições.

```powershell
docker compose -f src/docker-compose.yml up -d --wait auth-postgres
$env:ConnectionStrings__Auth = 'Host=127.0.0.1;Port=15433;Database=auth_db;Username=fiap-auth;Password=fiap-auth-development'
$env:Database__MigrateOnStartup = 'true'
$env:Jwt__SigningKey = [Convert]::ToBase64String([System.Security.Cryptography.RandomNumberGenerator]::GetBytes(32))
dotnet run --project src/AuthService/FIAP.X.AuthService.API --launch-profile http
```

Para usar o Video Service fora do Compose, configure as variáveis abaixo no mesmo terminal antes de iniciar a API de vídeos. Se usar outro terminal, transfira a mesma chave por um meio seguro. Siga o [guia do Video Service](video-service.md) para configurar o banco e o MinIO.

```powershell
$env:Authentication__Schemes__Bearer__ValidIssuer = 'fiap-auth'
$env:Authentication__Schemes__Bearer__ValidAudiences__0 = 'fiap-video'
$env:Authentication__Schemes__Bearer__SigningKeys__0__Issuer = 'fiap-auth'
$env:Authentication__Schemes__Bearer__SigningKeys__0__Value = $env:Jwt__SigningKey
```

Para alterar a emissão, use `Jwt__Issuer`, `Jwt__Audience` e `Jwt__LifetimeMinutes`. Mantenha o emissor, o público e a chave iguais nas duas APIs.

## Testes

```powershell
dotnet test src/AuthService/FIAP.X.AuthService.API.slnx
```
