locals {
  tags = {
    project    = "fiap-x"
    purpose    = "terraform-state"
    managed_by = "terraform"
  }
}

resource "azurerm_resource_group" "state" {
  name     = "rg-fiapx-tfstate"
  location = var.location
  tags     = local.tags

  lifecycle {
    prevent_destroy = true
  }
}
