data "terraform_remote_state" "platform" {
  backend = "azurerm"
  config = {
    resource_group_name  = "rg-fiapx-tfstate"
    storage_account_name = "stfiapxtffa3e5a3000ed"
    container_name       = "tfstate"
    key                  = "terraform/dev/platform/terraform.tfstate"
    use_azuread_auth     = true
  }

  lifecycle {
    postcondition {
      condition = terraform.workspace == "default" && startswith(
        lower(self.outputs.container_app_environment_id),
        "/subscriptions/${lower(data.azurerm_client_config.current.subscription_id)}/resourcegroups/rg-fiapx-dev/"
      )
      error_message = "Confira a assinatura ativa, o workspace default e o estado do platform de dev."
    }
  }
}
