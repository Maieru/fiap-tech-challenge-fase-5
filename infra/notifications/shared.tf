data "azurerm_client_config" "current" {}

data "terraform_remote_state" "shared" {
  backend = "azurerm"
  config = {
    resource_group_name  = "rg-fiapx-tfstate"
    storage_account_name = "stfiapxtffa3e5a3000ed"
    container_name       = "tfstate"
    key                  = "terraform/dev/shared/terraform.tfstate"
    use_azuread_auth     = true
    use_cli              = true
  }

  lifecycle {
    postcondition {
      condition = terraform.workspace == "default" && startswith(
        lower(self.outputs.network.id),
        "/subscriptions/${lower(data.azurerm_client_config.current.subscription_id)}/resourcegroups/rg-fiapx-dev/"
      )
      error_message = "Confira a assinatura ativa, o workspace default e o estado do shared de dev."
    }
  }
}

locals {
  group         = data.terraform_remote_state.shared.outputs.resource_group
  video_service = data.terraform_remote_state.shared.outputs.services["video-service"]
  suffix        = substr(sha256(lower(data.azurerm_client_config.current.subscription_id)), 0, 12)
  tags = {
    project     = "fiap-x"
    environment = "dev"
    managed_by  = "terraform"
    stage       = "notifications"
  }
}
