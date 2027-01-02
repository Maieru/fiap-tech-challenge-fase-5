# Gerenciar o Azure pelo GitHub Actions

O workflow [Gerenciar Azure](../.github/workflows/manage-platform.yml) opera o ambiente `dev` da `main`. O `apply` é manual. O `destroy` pode ser manual e também está agendado **todos os dias às 23h30 de Brasília** (02h30 UTC). As operações são serializadas.

**A limpeza apaga o PostgreSQL com as contas e o histórico, as mensagens do Event Hubs, o domínio de e-mail, o monitoramento, o gateway e as aplicações.** O Storage do shared mantém os vídeos e ZIPs. Eles podem ficar sem vínculo com o banco recriado. Os blobs continuam consumindo créditos. A limpeza remove também o ACR com todas as imagens e o ambiente do Container Apps, incluindo a rede gerenciada pelo Azure (balanceador e IPs públicos).

## Configuração inicial

1. Com a conta administrativa da assinatura, revise e aplique uma vez as versões atualizadas de [bootstrap](bootstrap/README.md) e [shared](shared/README.md), nessa ordem. Essas raízes permanecem sob administração local. O bootstrap autoriza escrita apenas nos seis estados descartáveis. O shared dá à identidade OIDC acesso ao grupo de desenvolvimento e publicação no ACR.
2. Na raiz do repositório, execute `terraform -chdir=infra/bootstrap output -json github_actions_secrets` para obter os três IDs.
3. Em [Settings → Secrets and variables → Actions](https://github.com/Maieru/fiap-tech-challenge-fase-5/settings/secrets/actions), cadastre os valores abaixo no repositório. Preserve os valores já cadastrados se ainda forem válidos.

| Tipo | Nome | Conteúdo |
| --- | --- | --- |
| Secret | `AZURE_CLIENT_ID`, `AZURE_TENANT_ID`, `AZURE_SUBSCRIPTION_ID` | Um secret para cada ID do bootstrap |
| Secret | `POSTGRES_ADMIN_PASSWORD` | Senha administrativa de 16 a 128 caracteres, com pelo menos três classes de caracteres |
| Secret | `DATABASE_PASSWORDS` | JSON com as chaves `auth-service` e `video-service`, cada uma com uma senha distinta de pelo menos 16 caracteres |
| Secret | `JWT_SIGNING_KEY` | Pelo menos 32 bytes aleatórios em Base64. Para gerar localmente, use `openssl rand -base64 32` |
| Secret | `GRAFANA_ADMIN_PASSWORD` | Senha de pelo menos 16 caracteres |
| Variable | `GRAFANA_CLIENT_IP` | IPv4 público autorizado, sem máscara |
| Variable | `PUBLISHER_EMAIL` | Contato administrativo do API Management |

Para `DATABASE_PASSWORDS`, substitua os dois valores antes de cadastrar o JSON.

```json
{"auth-service":"<senha do fiap_auth>","video-service":"<senha do fiap_videos>"}
```

Proteja a branch `main` e revise alterações nos workflows com `id-token: write`. O acesso ao estado permite ler segredos do ambiente. Os três IDs do Azure são suficientes para o destroy agendado.

## Operação

Abra **Actions → Gerenciar Azure → Run workflow**, selecione `main` e escolha a operação.

O [workflow principal](../.github/workflows/manage-platform.yml) define um job para cada etapa de cada operação. O campo `needs` determina a ordem. Cada job chama o [workflow reutilizável](../.github/workflows/terraform-stage.yml) para autenticar via OIDC e executar o Terraform em um único diretório. O GitHub mostra os jobs da outra operação como ignorados.

- **apply** cria o [platform](platform/README.md) e publica as quatro imagens no ACR com o SHA do commit. Em seguida, executa `database → messaging → notifications → observability → applications`. Após o banco, o job privado `init-fiapx-dev` cria ou atualiza os usuários SQL. As APIs executam as migrações na inicialização. Veja `frontend_url`, `api_url` e `dashboard_url` nas saídas do Terraform.
- **destroy** segue a ordem `applications → observability → notifications → messaging → database → platform`. A execução manual e a diária param na primeira falha. As etapas seguintes permanecem provisionadas e podem consumir créditos. Depois de corrigir a falha, execute outro `destroy`. Etapas com estado ausente ou vazio terminam com sucesso e liberam a próxima. O endereço do gateway muda quando o ambiente é recriado.

Para o destroy, cada job copia apenas `backend.tf`, `provider.tf` e `.terraform.lock.hcl` da etapa para um diretório temporário. O Terraform usa os recursos e dependências do próprio estado remoto, sem consultar outputs que podem ter desaparecido. Mantenha todas as configurações de provider necessárias em `provider.tf`. Somente `applications` usa `-parallelism=1` para evitar exclusões simultâneas no API Management.

O agendamento passa a valer quando o workflow estiver na branch padrão. O GitHub pode atrasar ou omitir execuções e desativa agendamentos em repositórios públicos após 60 dias sem atividade. Confira a execução e o consumo de créditos. [Regras de agendamento do GitHub](https://docs.github.com/actions/reference/workflows-and-actions/events-that-trigger-workflows#schedule)

## Atualização dos providers

O GitHub Actions usa Linux x64 e executa `terraform init -lockfile=readonly`. Ao atualizar um provider, gere os checksums para o runner e para o desenvolvimento local em cada etapa alterada. Por exemplo, para `platform`, execute na raiz do projeto e inclua o arquivo `.terraform.lock.hcl` atualizado no commit.

```powershell
terraform -chdir=infra/platform providers lock -platform=linux_amd64 -platform=windows_amd64 -platform=windows_386
```

## Testes sem nuvem

Com Python 3 e PyYAML, execute `python infra/tests/test_platform.py` para conferir as dependências, o agendamento, os segredos da limpeza e as condições de publicação. Use `actionlint .github/workflows/manage-platform.yml .github/workflows/terraform-stage.yml` para validar os dois YAMLs. Cada raiz também possui testes com `terraform test`.
