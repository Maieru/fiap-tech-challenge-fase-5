terraform {
  backend "azurerm" {
    resource_group_name  = "rg-fiapx-tfstate"
    storage_account_name = "stfiapxtffa3e5a3000ed"
    container_name       = "tfstate"
    key                  = "terraform/dev/observability/terraform.tfstate"
    use_azuread_auth     = true
    use_cli              = true
  }
}
