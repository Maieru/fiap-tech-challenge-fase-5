# Resolve the bootstrap in the active subscription before planning application resources.
data "azurerm_resource_group" "bootstrap" {
  name = "rg-fiapx-tfstate"
}

locals {
  environment = "dev"
  prefix      = "fiapx-${local.environment}"
  suffix      = substr(sha256(lower(data.azurerm_client_config.current.subscription_id)), 0, 12)
  tags = {
    project     = "fiap-x"
    environment = local.environment
    managed_by  = "terraform"
    stage       = "shared"
  }
}

resource "azurerm_resource_group" "application" {
  name     = "rg-${local.prefix}"
  location = data.azurerm_resource_group.bootstrap.location
  tags     = local.tags

  lifecycle {
    precondition {
      condition     = terraform.workspace == "default"
      error_message = "Use o workspace default. O ambiente dev tem uma chave de backend exclusiva."
    }
  }
}
