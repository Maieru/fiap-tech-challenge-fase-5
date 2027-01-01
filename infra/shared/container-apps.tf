resource "azurerm_container_app_environment" "shared" {
  name                     = "cae-${local.prefix}"
  location                 = azurerm_resource_group.application.location
  resource_group_name      = azurerm_resource_group.application.name
  infrastructure_subnet_id = azurerm_subnet.apps.id
  tags                     = local.tags

  workload_profile {
    name                  = "Consumption"
    workload_profile_type = "Consumption"
  }
}

resource "azurerm_user_assigned_identity" "service" {
  for_each = toset(["auth-service", "video-service", "video-processor", "frontend"])

  name                = "id-${local.prefix}-${each.key}"
  resource_group_name = azurerm_resource_group.application.name
  location            = azurerm_resource_group.application.location
  tags                = merge(local.tags, { service = each.key })
}
