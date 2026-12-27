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

O provider usa a assinatura ativa. O backend aponta para uma conta específica, mesmo que a assinatura ativa mude. Confira as duas configurações antes de prosseguir. O estado esperado contém cinco recursos gerenciados e a consulta `azurerm_client_config.current`. Se o plano indicar que precisa criar tudo de novo, confira a assinatura, o workspace `default` e a chave do blob antes de qualquer aplicação.

## Organização

| Arquivo | Responsabilidade |
| --- | --- |
| [backend.tf](backend.tf) | Localização do estado remoto e autenticação pelo Azure CLI com Microsoft Entra ID |
| [provider.tf](provider.tf) | Versões, provider AzureRM e registro explícito de `Microsoft.Storage` |
| [resource-group.tf](resource-group.tf) | Grupo do bootstrap e tags |
| [storage.tf](storage.tf) | Conta Standard LRS, contêiner privado, versionamento e retenção de exclusões por 14 dias |
| [access.tf](access.tf) | Identidade e função `Storage Blob Data Contributor` no escopo do contêiner |
| [variables.tf](variables.tf) | Região, registro do provedor e identidade opcional |
| [outputs.tf](outputs.tf) | Configuração parcial para outras raízes Terraform |

O registro de `Microsoft.Storage` já é gerenciado por esta raiz. Mantenha `register_storage_provider=true`. Se outra pessoa executar o plano, informe em `TF_VAR_state_principal_id` o Object ID do titular original para evitar propor a substituição da permissão. A identidade que executa o Terraform precisa ter acesso ao backend antes da inicialização.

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

A infraestrutura da aplicação usará outra raiz e uma chave exclusiva por ambiente, por exemplo `terraform/dev/terraform.tfstate`. A saída `backend_config` fornece os parâmetros comuns. Nunca reutilize a chave do bootstrap para a aplicação.
