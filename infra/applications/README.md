# Aplicações de desenvolvimento no Azure

A etapa usa os estados de [shared](../shared/README.md), [platform](../platform/README.md), [database](../database/README.md), [messaging](../messaging/README.md), [notifications](../notifications/README.md) e [observability](../observability/README.md). Seu próprio estado fica em `terraform/dev/applications/terraform.tfstate`.

## Tráfego

O navegador acessa o frontend por HTTPS. O [Caddy](../../src/Frontend/Caddyfile) serve a aplicação React e encaminha as chamadas de API ao [Azure API Management](api-management.tf) na mesma origem. O Compose local continua com o Vite.

| Caminho | Operações | Destino |
| --- | --- | --- |
| `/auth/register`, `/auth/login` | POST | Auth Service |
| `/videos` | GET, POST | Video Service |
| `/videos/{videoId}` | GET, DELETE | Video Service |
| `/videos/{videoId}/details`, `/videos/{videoId}/download` | GET | Video Service |

O gateway publica somente as rotas declaradas, sem exigir chave de assinatura do cliente. O Video Service valida o JWT e a propriedade dos vídeos. As APIs aceitam entrada HTTPS externa apenas do [IP público dedicado do gateway](https://learn.microsoft.com/azure/api-management/api-management-howto-ip-addresses). Ao recriar o gateway, confira o IP e as regras de entrada.

O SKU Developer tem custo fixo enquanto provisionado. A escolha evita o [limite de 30 segundos por requisição do Consumption](https://learn.microsoft.com/azure/api-management/api-management-gateways-overview#runtime-limits). A política encaminha o corpo sem exigir armazenamento integral em memória. Valide uploads de 100 MiB com o gateway real antes da demonstração.

O frontend e a API de autenticação podem escalar a zero. O Video Service mantém uma réplica para a Outbox, os eventos e os e-mails. O processador mantém duas réplicas em modo `--kafka`, sem entrada HTTP. Considere o consumo contínuo dessas três réplicas no saldo estudantil.

## Validação sem provisionamento

Na raiz do repositório, execute os testes de plano com estados, políticas de mensageria e provider simulados.

```powershell
terraform -chdir=infra/applications init -backend=false
terraform -chdir=infra/applications fmt -check -recursive
terraform -chdir=infra/applications validate
terraform -chdir=infra/applications test
```

## Antes do primeiro deploy

O [workflow de desenvolvimento](../README.md) automatiza a inicialização SQL e a publicação das imagens. As instruções abaixo também servem para implantação manual.

1. Revise o [bootstrap](../bootstrap/README.md) com `Microsoft.ApiManagement` e o shared com a identidade do frontend. Provisione essas etapas e depois o platform antes das dependências de dados, mensageria e e-mail. Depois de messaging, provisione observability antes de applications.
2. Execute o job `init-fiapx-dev` na rede privada para criar os usuários SQL `fiap_auth` e `fiap_videos` com permissão para conectar e executar migrações somente no respectivo banco, `auth_db` e `fiap_videos`. As APIs executam migrações na inicialização. Mantenha a conta administrativa fora dos contêineres.
3. Publique as imagens Linux no ACR com uma tag de versão comum, como o SHA do commit. O output `registry_login_server` do platform indica o servidor. A identidade que publicar precisa de permissão de escrita nos repositórios. As identidades das aplicações têm apenas leitura das próprias imagens.

| Repositório | Contexto de build | Dockerfile relativo à raiz do projeto |
| --- | --- | --- |
| auth-service | `src` | `src/AuthService/FIAP.X.AuthService.API/Dockerfile` |
| video-service | `src` | `src/VideoService/FIAP.X.VideoService.API/Dockerfile` |
| video-processor | `src` | `src/VideoProcessor/FIAP.X.VideoProcessor.Worker/Dockerfile` |
| frontend | `src/Frontend` | `src/Frontend/Dockerfile.azure` |

## Plano conectado

Use a assinatura do bootstrap e o workspace `default`. Forneça as entradas pelo prompt do Terraform ou por variáveis `TF_VAR_*` de um executor protegido.

| Variável | Valor |
| --- | --- |
| `image_tag` | Tag publicada nos quatro repositórios. A validação rejeita `latest`. |
| `publisher_email` | E-mail administrativo do API Management |
| `database_passwords` | Objeto com as chaves `auth-service` e `video-service` e as senhas dos respectivos usuários SQL |
| `jwt_signing_key` | Pelo menos 32 bytes aleatórios em Base64 para emissão e validação dos tokens |

```powershell
az account show --query "{nome:name,assinatura:id}" -o table
terraform -chdir=infra/applications init
terraform -chdir=infra/applications plan
```

A execução precisa ler os estados anteriores e consultar as chaves das políticas SAS de cada serviço de vídeo. O Terraform configura as credenciais como segredos do Container Apps. Restrinja o acesso ao backend e aos planos salvos, pois contêm as senhas, a chave JWT e as conexões SAS. Ao rotacionar segredos, publique uma nova revisão das aplicações afetadas.

Após o provisionamento, consulte os outputs `frontend_url` e `api_url`. Confira cadastro, login, upload, histórico, downloads, exclusão e notificação de falha. Verifique também se chamadas externas diretas aos contêineres das APIs são rejeitadas. Verifique os sinais no Grafana pelo output `dashboard_url` de observability.
