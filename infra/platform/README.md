# Plataforma descartável de desenvolvimento

Depois do [shared](../shared/README.md), o [workflow](../README.md) cria o ambiente do Container Apps com perfil Consumption na sub-rede delegada e o Container Registry Basic com ABAC e usuário administrador desativado. O estado fica em `terraform/dev/platform/terraform.tfstate`. O job do banco, o monitoramento e os serviços usam a saída `container_app_environment_id`. O workflow publica as quatro imagens em `registry_login_server` usando o SHA do commit.

O grupo de desenvolvimento é dedicado ao projeto. As permissões de ACR ficam no shared e são herdadas pelo registro recriado. Cada serviço só pode ler o repositório com seu nome.

O destroy remove esta etapa por último, inclusive as imagens. O Azure gerencia a remoção do [balanceador e dos IPs públicos](https://learn.microsoft.com/azure/container-apps/custom-virtual-networks#managed-resources). Não exclua o grupo gerenciado à mão.

## Validar localmente

```powershell
terraform -chdir=infra/platform init -backend=false
terraform -chdir=infra/platform validate
terraform -chdir=infra/platform test
```

Antes do primeiro ciclo, atualize o bootstrap e o shared nessa ordem. Se o ambiente ou o ACR já constarem no estado antigo do shared, revise a migração de estado antes de aplicar para evitar exclusões inesperadas.
