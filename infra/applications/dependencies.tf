data "azurerm_client_config" "current" {}

data "terraform_remote_state" "stage" {
  for_each = toset(["shared", "platform", "database", "messaging", "notifications", "observability"])
  backend  = "azurerm"
  config = {
    resource_group_name  = "rg-fiapx-tfstate"
    storage_account_name = "stfiapxtffa3e5a3000ed"
    container_name       = "tfstate"
    key                  = "terraform/dev/${each.key}/terraform.tfstate"
    use_azuread_auth     = true
  }
}

locals {
  shared    = data.terraform_remote_state.stage["shared"].outputs
  platform  = data.terraform_remote_state.stage["platform"].outputs
  databases = data.terraform_remote_state.stage["database"].outputs.databases
  kafka     = data.terraform_remote_state.stage["messaging"].outputs.kafka
  email     = data.terraform_remote_state.stage["notifications"].outputs.video_service_environment
  otlp_host = data.terraform_remote_state.stage["observability"].outputs.otlp_host
}

data "azurerm_eventhub_namespace_authorization_rule" "service" {
  for_each = toset(["video-service", "video-processor"])

  resource_group_name = local.shared.resource_group.name
  namespace_name      = local.kafka.namespace
  name                = basename(local.kafka.policies[each.key])
}
