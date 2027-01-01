# Notificações de falha por e-mail

Esta etapa usa o grupo e a identidade do Video Service definidos em [shared](../shared/README.md). Os recursos de Communication Services e Email Communication Services usam a geografia `Brazil`. O Terraform associa o [domínio gerenciado pela Microsoft](https://learn.microsoft.com/azure/communication-services/quickstarts/email/add-azure-managed-domains) ao recurso de envio. O Azure fornece o domínio e gerencia o DNS. O rastreamento de engajamento fica desligado.

## Validação local

Na raiz do repositório, execute os testes de plano com o AzureRM e o estado do shared simulados.

```powershell
terraform -chdir=infra/notifications init -backend=false
terraform -chdir=infra/notifications validate
terraform -chdir=infra/notifications test
```

## Plano com o Azure

O [bootstrap](../bootstrap/README.md) registra `Microsoft.Communication`. Depois de provisionar o bootstrap e o shared, confira a assinatura ativa. O shared define a função e delega ao workflow a atribuição para o Video Service. O backend usa a chave `terraform/dev/notifications/terraform.tfstate`.

```powershell
az account show --query "{nome:name,assinatura:id}" -o table
terraform -chdir=infra/notifications init
terraform -chdir=infra/notifications plan
```

## Integração com o Video Service

Na etapa de deploy, combine o output `video_service_environment` com `services["video-service"].environment` do shared. Preserve o `AZURE_CLIENT_ID` e associe a identidade indicada por `identity_id` ao Container App.

| Variável | Origem |
| --- | --- |
| `Email__Provider` | `Azure` |
| `Email__Endpoint` | Endereço HTTPS do recurso Communication Services |
| `Email__From` | `DoNotReply@` seguido do domínio atribuído pelo Azure |

A [função personalizada](../shared/github-actions.tf) concede as operações de leitura e escrita [documentadas para o SDK com identidade gerenciada](https://learn.microsoft.com/en-us/samples/azure-samples/communication-services-dotnet-quickstarts/email-sample-send-email-with-managed-identity/). A atribuição vale somente para a identidade do Video Service no recurso de envio. O SDK usa `DefaultAzureCredential`. Restrinja o acesso ao estado porque o AzureRM também armazena chaves do recurso, mesmo com autenticação por identidade.

O [teste local com Mailpit](../../docs/video-service.md#avisos-de-falha-por-e-mail) continua independente da nuvem.
