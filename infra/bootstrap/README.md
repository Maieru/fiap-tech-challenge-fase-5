# Bootstrap do Terraform no Azure

O bootstrap mantém o próprio estado no Azure Blob Storage. A configuração de [backend.tf](backend.tf) aponta para o grupo `rg-fiapx-tfstate`, a conta `stfiapxtffa3e5a3000ed`, o contêiner privado `tfstate` e a chave `terraform/bootstrap/terraform.tfstate`.

## Usar o estado existente

Use Terraform 1.7 ou superior na série 1.x e uma sessão do Azure CLI com acesso à assinatura e aos blobs do contêiner. Se necessário, execute `az login`. Na raiz do repositório, confira a assinatura selecionada e inicialize o backend.

```powershell
az account show --query "{nome:name,assinatura:id,estado:state}" -o table
terraform -chdir=infra/bootstrap init
terraform -chdir=infra/bootstrap state list
terraform -chdir=infra/bootstrap plan
```

O provider usa a assinatura ativa. O backend aponta para uma conta específica, mesmo que a assinatura ativa mude. Confira as duas configurações antes de prosseguir. Se o plano indicar que precisa recriar o grupo ou o armazenamento, confira a assinatura, o workspace `default` e a chave do blob antes de qualquer aplicação.

## Organização

| Arquivo | Responsabilidade |
| --- | --- |
| [backend.tf](backend.tf) | Localização do estado remoto e autenticação pelo Azure CLI com Microsoft Entra ID |
| [provider.tf](provider.tf) | Versões, provider AzureRM e registros da assinatura usados pelo bootstrap e pelo shared |
| [resource-group.tf](resource-group.tf) | Grupo do bootstrap e tags |
| [storage.tf](storage.tf) | Conta Standard LRS com identidade atribuída pelo sistema, contêiner privado, versionamento e retenção de exclusões por 14 dias |
| [access.tf](access.tf) | Identidade e função `Storage Blob Data Contributor` no escopo do contêiner |
| [github-auth.tf](github-auth.tf) | Identidade gerenciada e relação de confiança OIDC com o GitHub |
| [github-infra-auth.tf](github-infra-auth.tf) | Permissões de leitura do GitHub Actions |
| [github-state.tf](github-state.tf) | Escrita nos seis estados descartáveis |
| [variables.tf](variables.tf) | Região, registro dos provedores e identidade opcional |
| [outputs.tf](outputs.tf) | Configuração parcial do backend e IDs para o GitHub Actions |

O registro de `Microsoft.Storage` já é gerenciado por esta raiz. Mantenha `register_storage_provider=true`. Se outra pessoa executar o plano, informe em `TF_VAR_state_principal_id` o Object ID do titular original para evitar propor a substituição da permissão. A identidade que executa o Terraform precisa ter acesso ao backend antes da inicialização.

## Provedores do ambiente

O [shared](../shared/README.md) e as etapas dependentes usam `microsoft.insights`, `Microsoft.ApiManagement`, `Microsoft.Network`, `Microsoft.ContainerRegistry`, `Microsoft.App`, `Microsoft.OperationalInsights`, `Microsoft.DBforPostgreSQL`, `Microsoft.EventHub` e `Microsoft.Communication`. O bootstrap gerencia esses registros para preservá-los entre recriações do ambiente. Se outro processo já gerenciar algum deles, informe os nomes em `externally_registered_shared_providers` antes da primeira aplicação desses registros. Mantenha no Terraform os registros já controlados por esta raiz.

## GitHub Actions com OIDC

O Terraform define a identidade gerenciada `id-fiapx-github-infra` no grupo `rg-fiapx-tfstate`. Para a primeira aplicação, a conta que executa o bootstrap precisa poder registrar `Microsoft.ManagedIdentity`, criar a identidade e a credencial federada e atribuir funções. Se outro processo já gerencia esse registro, defina `register_managed_identity_provider=false` antes da primeira aplicação.

A credencial aceita o emissor `https://token.actions.githubusercontent.com`, o público `api://AzureADTokenExchange` e o [subject imutável do GitHub](https://docs.github.com/en/actions/reference/security/oidc) da branch `main` deste repositório. Jobs com `environment`, eventos `pull_request` e tags usam outros subjects. Proteja a branch e revise quais jobs recebem `id-token: write`.

A identidade recebe `Reader` no grupo do bootstrap. No contêiner `tfstate`, uma [condição de acesso](https://learn.microsoft.com/en-us/azure/storage/blobs/storage-auth-abac-examples) limita `Storage Blob Data Reader` à leitura de `terraform/bootstrap/terraform.tfstate` e à listagem sob `terraform/bootstrap/`. O estado pode conter dados sensíveis. Evite imprimir seu conteúdo nos logs. O [acesso de desenvolvimento](github-state.tf) permite listar os blobs do contêiner dedicado `tfstate` para descobrir workspaces, ler o conteúdo em `terraform/dev/` e gravar e bloquear apenas os seis estados descartáveis. A listagem pode incluir metadados. Mantenha outros projetos em contêineres separados. O [shared](../shared/github-actions.tf) concede as permissões para publicar imagens e operar a plataforma. Veja o [guia do workflow](../README.md).

### Configurar os secrets

Após aplicar o bootstrap com a federação, execute na raiz do repositório.

```powershell
terraform -chdir=infra/bootstrap output -json github_actions_secrets
```

Em [Settings → Secrets and variables → Actions → Secrets](https://github.com/Maieru/fiap-tech-challenge-fase-5/settings/secrets/actions), escolha **New repository secret** para cada entrada. Cole só o valor do campo correspondente, sem aspas, e clique em **Add secret**.

| Nome | Valor |
| --- | --- |
| `AZURE_CLIENT_ID` | Client ID da identidade gerenciada, disponível após sua criação |
| `AZURE_TENANT_ID` | ID do diretório Microsoft Entra |
| `AZURE_SUBSCRIPTION_ID` | ID da assinatura usada pelo bootstrap |

O [login via OIDC](https://learn.microsoft.com/en-us/azure/developer/github/connect-from-azure-openid-connect) usa tokens temporários. Dispensa `AZURE_CLIENT_SECRET` e chaves do Storage. Os secrets são cadastrados no repositório separadamente do Terraform.

### Testar o login

Depois de configurar os secrets, este exemplo de workflow manual em `.github/workflows/azure-login.yml` permite conferir o login na `main` com uma consulta de leitura.

```yaml
name: Verificar login no Azure
on: workflow_dispatch

jobs:
  verificar:
    if: github.ref == 'refs/heads/main'
    runs-on: ubuntu-latest
    permissions:
      id-token: write
    steps:
      - uses: azure/login@dd104cccd42cbd608de2c6d3d0c5822097a29b4e # v3.1.1
        with:
          client-id: ${{ secrets.AZURE_CLIENT_ID }}
          tenant-id: ${{ secrets.AZURE_TENANT_ID }}
          subscription-id: ${{ secrets.AZURE_SUBSCRIPTION_ID }}
      - run: az group show --name rg-fiapx-tfstate --query name -o tsv
```

## Validação

```powershell
terraform -chdir=infra/bootstrap fmt -check -recursive
terraform -chdir=infra/bootstrap validate
terraform -chdir=infra/bootstrap test
```

Os [testes](tests/bootstrap.tftest.hcl) usam um provider simulado e executam apenas planos. Para validar em uma cópia nova sem acessar o estado remoto, inicialize primeiro com `terraform -chdir=infra/bootstrap init -backend=false`.

## Estado e recuperação

A migração inicial foi realizada pelo [`terraform init -migrate-state`](https://developer.hashicorp.com/terraform/cli/commands/init) após a criação da conta e do contêiner. Em um clone novo, use apenas `init` para acessar o estado existente. O [backend azurerm](https://developer.hashicorp.com/terraform/language/backend/azurerm) usa o bloqueio nativo do Blob Storage. A conta exige HTTPS e desabilita acesso anônimo e autorização por chave compartilhada.

O arquivo `.terraform/terraform.tfstate` contém os metadados locais do backend. O estado dos recursos fica no blob. Proteja as cópias de segurança locais, mantenha os arquivos de estado fora do Git e versione o [lock dos providers](.terraform.lock.hcl). A proteção `prevent_destroy` atua enquanto os blocos de recurso estão presentes e não impede exclusões diretas no Azure.

A infraestrutura da aplicação usa uma chave exclusiva por ambiente e etapa, como `terraform/dev/shared/terraform.tfstate`. A saída `backend_config` fornece os parâmetros comuns. Nunca reutilize a chave do bootstrap para a aplicação.
