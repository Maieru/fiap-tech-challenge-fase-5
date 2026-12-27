data "azurerm_client_config" "current" {}

locals {
  state_principal_id = coalesce(var.state_principal_id, data.azurerm_client_config.current.object_id)
}

resource "azurerm_role_assignment" "state" {
  scope                = azurerm_storage_container.state.id
  role_definition_name = "Storage Blob Data Contributor"
  principal_id         = local.state_principal_id

  lifecycle {
    prevent_destroy = true
  }
}
