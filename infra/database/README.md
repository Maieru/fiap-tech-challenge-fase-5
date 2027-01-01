# PostgreSQL de desenvolvimento

O [shared](../shared/README.md) fornece o grupo, a região e a VNet. Esta etapa cria um PostgreSQL Flexible Server 17 B1ms com 32 GiB, sete dias de backup e dois bancos. A sub-rede delegada `10.50.1.0/24` e o DNS privado permitem o acesso pela VNet. O servidor exige TLS e desativa acesso público.

| Serviço | Banco | Configuração futura |
| --- | --- | --- |
| Auth Service | `auth_db` | `ConnectionStrings__Auth` |
| Video Service | `fiap_videos` | `ConnectionStrings__Videos` |

## Validação local

Use Terraform 1.11 ou superior da série 1.x. Na raiz do projeto, valide com dados simulados e sem credenciais.

```powershell
terraform -chdir=infra/database init -backend=false
terraform -chdir=infra/database validate
terraform -chdir=infra/database test
```

## Plano com o Azure

Aplique primeiro as alterações de bootstrap e shared quando decidir provisionar. O estado desta etapa usa `terraform/dev/database/terraform.tfstate`. Confira a assinatura ativa com `az account show`.

```powershell
terraform -chdir=infra/database init
terraform -chdir=infra/database plan
```

Forneça a senha de `fiapxadmin` no prompt do Terraform ou via `TF_VAR_administrator_password` em um executor com acesso ao segredo. Guarde a senha em um gerenciador de segredos. O argumento [administrator_password_wo](https://registry.terraform.io/providers/hashicorp/azurerm/4.81.0/docs/resources/postgresql_flexible_server) recebe uma variável efêmera, por isso o valor precisa ser fornecido também ao aplicar. Para rotacionar, incremente `administrator_password_wo_version` e forneça a nova senha.

O output `databases` contém host, porta, banco e modo TLS. Antes de iniciar as APIs, crie usuários distintos com acesso restrito ao respectivo banco a partir da rede privada e execute as migrações. Essa inicialização SQL fica para a etapa de implantação. Reserve a conta administrativa para manutenção.
