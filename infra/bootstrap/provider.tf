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
  features {}

  resource_provider_registrations = "none"
  storage_use_azuread             = true
}

# Registration is subscription-wide and must never be undone by a teardown.
resource "azurerm_resource_provider_registration" "storage" {
  count = var.register_storage_provider ? 1 : 0
  name  = "Microsoft.Storage"

  lifecycle {
    prevent_destroy = true
  }
}

resource "azurerm_resource_provider_registration" "managed_identity" {
  count = var.register_managed_identity_provider ? 1 : 0
  name  = "Microsoft.ManagedIdentity"

  lifecycle {
    prevent_destroy = true
  }
}
