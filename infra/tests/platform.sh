#!/usr/bin/env bash
# Exercise orchestration with no Azure, Docker or Terraform binaries in PATH.
set -euo pipefail
cd "$(dirname "$0")/../.."
tmp=$(mktemp -d)
trap 'rm -rf "$tmp"' EXIT
export CALLS="$tmp/calls"
bash_path=$(command -v bash)
for tool in dirname grep openssl; do
  ln -s "$(command -v "$tool")" "$tmp/$tool"
done

run() {
  PATH="$tmp" "$bash_path" infra/platform.sh "$@"
}

az() {
  case "$1 $2 $3" in
    "acr login "*) ;;
    "containerapp job start") echo init >> "$CALLS"; echo execution ;;
    "containerapp job execution") echo Succeeded ;;
    "storage blob list") printf 'terraform/dev/%s/terraform.tfstate\n' bootstrap shared platform database messaging notifications observability applications ;;
    *) return 1 ;;
  esac
}
docker() { echo "$1" >> "$CALLS"; }
terraform() {
  local stage=${1#-chdir=infra/}
  case "$2" in
    init) ;;
    output) [[ $stage == platform && $4 == registry_login_server ]] || return 1; echo acrfiapxdev123456789abc.azurecr.io ;;
    state) if [[ $stage != "${EMPTY:-}" ]]; then echo azurerm_example.test; fi ;;
    apply|destroy)
      echo "$2 $stage" >> "$CALLS"
      [[ $stage != "${FAIL:-}" ]]
      ;;
    *) return 1 ;;
  esac
}
export -f az docker terraform
for name in administrator_password database_passwords jwt_signing_key grafana_admin_password grafana_client_ip publisher_email image_tag; do
  export "TF_VAR_$name=test"
done

if FAIL=platform run apply; then exit 1; fi
[[ $(cat "$CALLS") == "apply platform" ]]
: > "$CALLS"
run apply
[[ $(grep -c '^push$' "$CALLS") == 4 ]]
[[ $(grep -E '^(apply|init|push)' "$CALLS") == $'apply platform\npush\npush\npush\npush\napply database\ninit\napply messaging\napply notifications\napply observability\napply applications' ]]

: > "$CALLS"
run destroy
[[ $(cat "$CALLS") == $'destroy applications\ndestroy observability\ndestroy notifications\ndestroy messaging\ndestroy database\ndestroy platform' ]]

: > "$CALLS"
if EMPTY=notifications FAIL=observability run destroy; then exit 1; fi
[[ $(cat "$CALLS") == $'destroy applications\ndestroy observability\ndestroy messaging\ndestroy database\ndestroy platform' ]]
echo 'Platform tests passed'
