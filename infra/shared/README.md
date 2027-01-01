# Infraestrutura compartilhada de desenvolvimento

Esta é a segunda etapa, depois do [bootstrap](../bootstrap/README.md). O grupo `rg-fiapx-dev` reúne os recursos do ambiente de desenvolvimento. As etapas seguintes podem reutilizar o grupo com estados independentes. O Azure também gerencia um grupo de infraestrutura interno do Container Apps.

A assinatura vem do `az login`. A região vem do grupo `rg-fiapx-tfstate` nessa assinatura, atualmente `brazilsouth`. Use o workspace `default`. O [backend](backend.tf) usa o contêiner `tfstate` do bootstrap e a chave exclusiva `terraform/dev/shared/terraform.tfstate`.

## Recursos

| Arquivo | Responsabilidade |
| --- | --- |
| [resource-group.tf](resource-group.tf) | Grupo do ambiente, tags e sufixo derivado da assinatura para nomes globais |
| [network.tf](network.tf) | VNet `10.50.0.0/16`, sub-rede `10.50.0.0/24` delegada ao Container Apps e endpoint de serviço do Storage |
| [container-apps.tf](container-apps.tf) | Ambiente com perfil Consumption e identidades individuais de `auth-service`, `video-service`, `video-processor` e `frontend` |
| [registry.tf](registry.tf) | Container Registry Basic sem usuário administrador, com [leitura limitada ao repositório](https://learn.microsoft.com/azure/container-registry/container-registry-rbac-abac-repository-permissions) de cada serviço |
| [storage.tf](storage.tf) | Conta Standard LRS separada do estado e contêiner privado `fiap-videos` para originais e ZIPs |
| [outputs.tf](outputs.tf) | Grupo, rede, ambiente, registro e configurações por serviço para as próximas etapas |

O firewall do Storage permite acesso aos blobs pela sub-rede dos aplicativos. Apenas as identidades dos dois serviços de vídeo recebem `Storage Blob Data Contributor` no contêiner. O Terraform usa a API de gerenciamento para configurar o armazenamento. O cliente local continua usando Azurite.

O registro aceita [tokens do Azure Resource Manager](https://learn.microsoft.com/azure/container-apps/managed-identity-image-pull) para baixar imagens com identidade gerenciada. As imagens deverão usar o nome de cada serviço como repositório. O [acesso da automação](github-actions.tf) permite publicar no ACR e operar as etapas de dev. A função de envio de e-mails é definida aqui. A delegação de atribuições está limitada a essa função e à identidade do Video Service. O [workflow](../README.md) preserva o shared.

## Validar sem acessar o Azure

Na raiz do projeto, execute com Terraform 1.7 ou superior da série 1.x. Os [testes](tests/shared.tftest.hcl) usam planos com o provider simulado.

```powershell
terraform -chdir=infra/shared init -backend=false
terraform -chdir=infra/shared fmt -check -recursive
terraform -chdir=infra/shared validate
terraform -chdir=infra/shared test
```

## Planejar com o Azure

Primeiro revise o plano do bootstrap. Ele gerencia os registros de `Microsoft.App`, `Microsoft.OperationalInsights`, `Microsoft.ContainerRegistry` e `Microsoft.Network` na assinatura. Os registros precisam estar ativos antes de provisionar o ambiente. A conta que executar a implantação precisará criar o grupo, os recursos e as atribuições de funções.

```powershell
az account show --query "{nome:name,assinatura:id,estado:state}" -o table
terraform -chdir=infra/bootstrap init
terraform -chdir=infra/bootstrap plan
```

Ao iniciar o uso do backend de desenvolvimento, o Terraform pode criar o blob de estado vazio. Mantenha o mesmo login com acesso ao contêiner de estado.

```powershell
terraform -chdir=infra/shared init
terraform -chdir=infra/shared plan
```

Revise o consumo de créditos antes da implantação, em especial o [registro de imagens](https://azure.microsoft.com/pricing/details/container-registry/), a rede e os blobs. O ambiente usa o perfil Consumption sem nós dedicados ou workspace do Log Analytics. A etapa [observability](../observability/README.md) configura a coleta e o workspace dos diagnósticos do Event Hubs.

## Próximas etapas

Depois de provisionar o ambiente, consulte `terraform -chdir=infra/shared output -json services`. No deploy, associe a identidade pelo `identity_id`, use o repositório indicado com uma tag de versão e passe o mapa `environment` ao contêiner. O mapa fornece `AZURE_CLIENT_ID` e, para os serviços de vídeo, `Storage__ServiceUrl` e `Storage__Container`.

A etapa [database](../database/README.md) usa a sub-rede `10.50.1.0/24`. A etapa [messaging](../messaging/README.md) usa o endpoint de serviço `Microsoft.EventHub` da sub-rede dos aplicativos. Remova os recursos dependentes antes de desfazer o shared. A exclusão da conta de vídeos afeta os dados armazenados.
