#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."

# Only these roots belong to the disposable environment.
stages=(database messaging notifications observability applications)

tf() {
  terraform "-chdir=infra/$stage" "$@"
}

initialize() {
  # Refuse a copied backend pointing to a different stage.
  grep -Eq "^[[:space:]]*key[[:space:]]*=[[:space:]]*\"terraform/dev/$stage/terraform[.]tfstate\"" "infra/$stage/backend.tf" || return 1
  tf init -input=false -lockfile=readonly -backend-config=use_oidc=true -backend-config=use_cli=false
}

publish_images() {
  local registry image
  registry=$(az acr list -g rg-fiapx-dev --query "[?starts_with(name, 'acrfiapxdev')].loginServer" -o tsv)
  [[ $registry =~ ^acrfiapxdev[a-f0-9]{12}\.azurecr\.io$ ]] || { echo "Confira o ACR do shared."; exit 1; }
  az acr login --name "${registry%%.*}"
  while read -r image dockerfile context; do
    docker build -f "$dockerfile" -t "$registry/$image:$TF_VAR_image_tag" "$context"
    docker push "$registry/$image:$TF_VAR_image_tag"
  done <<'IMAGES'
auth-service src/AuthService/FIAP.X.AuthService.API/Dockerfile src
video-service src/VideoService/FIAP.X.VideoService.API/Dockerfile src
video-processor src/VideoProcessor/FIAP.X.VideoProcessor.Worker/Dockerfile src
frontend src/Frontend/Dockerfile.azure src/Frontend
IMAGES
}

initialize_users() {
  local execution status
  local job=(-g rg-fiapx-dev -n init-fiapx-dev)
  execution=$(az containerapp job start "${job[@]}" --query name -o tsv)
  for _ in {1..60}; do
    status=$(az containerapp job execution show "${job[@]}" --job-execution-name "$execution" --query properties.status -o tsv)
    case "$status" in
      Succeeded) return 0 ;;
      Failed|Stopped) break ;;
    esac
    sleep 10
  done
  echo "::error::Falha ou timeout na inicialização dos usuários SQL."
  return 1
}

case "${1:-}" in
  apply)
    for name in administrator_password database_passwords jwt_signing_key grafana_admin_password grafana_client_ip publisher_email image_tag; do
      key="TF_VAR_$name"
      [[ -n ${!key:-} ]] || { echo "::error::Falta $key"; exit 1; }
    done
    publish_images
    for stage in "${stages[@]}"; do
      echo "Aplicando $stage"
      initialize
      tf apply -input=false -auto-approve -lock-timeout=5m
      if [[ $stage == database ]]; then initialize_users; fi
    done
    ;;
  destroy)
    # Terraform validates inputs even for destroy. Never require app secrets for cleanup.
    export TF_VAR_administrator_password="Unused-9$(openssl rand -hex 16)"
    export TF_VAR_database_passwords='{"auth-service":"unused-during-destroy","video-service":"unused-during-destroy"}'
    export TF_VAR_jwt_signing_key="$(openssl rand -base64 32)"
    export TF_VAR_grafana_admin_password="$(openssl rand -hex 16)"
    export TF_VAR_grafana_client_ip=192.0.2.1 TF_VAR_publisher_email=unused@example.com TF_VAR_image_tag=unused
    states=$(az storage blob list --auth-mode login --account-name stfiapxtffa3e5a3000ed --container-name tfstate \
      --prefix terraform/dev/ --query '[].name' -o tsv --only-show-errors)
    failed=0
    for ((i=${#stages[@]}-1; i>=0; i--)); do
      stage=${stages[i]}
      echo "Verificando $stage"
      if ! grep -Fxq "terraform/dev/$stage/terraform.tfstate" <<< "$states"; then continue; fi
      if ! initialize || ! state=$(tf state list); then
        echo "::error::Falha ao acessar o estado de $stage"
        failed=1
        continue
      fi
      if ! grep -q '^azurerm_' <<< "$state"; then continue; fi
      if ! tf destroy -input=false -auto-approve -lock-timeout=5m; then
        echo "::error::Falha ao destruir $stage"
        failed=1
      fi
    done
    exit "$failed"
    ;;
  *) echo "Use apply ou destroy"; exit 2 ;;
esac
