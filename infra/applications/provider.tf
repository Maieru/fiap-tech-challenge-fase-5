terraform {
  required_version = ">= 1.7, < 2.0"

  required_providers {
    azurerm = {
      source  = "hashicorp/azurerm"
      version = "~> 4.81.0"
    }
  }
}

provider "azurerm" {
  features {
    api_management {
      purge_soft_delete_on_destroy = false
      recover_soft_deleted         = false
    }
  }

  resource_provider_registrations = "none"
  storage_use_azuread             = true
}
