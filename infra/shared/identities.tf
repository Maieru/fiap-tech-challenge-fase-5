resource "azurerm_user_assigned_identity" "service" {
  for_each = toset(["auth-service", "video-service", "video-processor", "frontend"])

  name                = "id-${local.prefix}-${each.key}"
  resource_group_name = azurerm_resource_group.application.name
  location            = azurerm_resource_group.application.location
  tags                = merge(local.tags, { service = each.key })
}
