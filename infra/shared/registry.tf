resource "azurerm_container_registry" "images" {
  name                                         = "acrfiapx${local.environment}${local.suffix}"
  resource_group_name                          = azurerm_resource_group.application.name
  location                                     = azurerm_resource_group.application.location
  sku                                          = "Basic"
  admin_enabled                                = false
  role_assignment_mode                         = "AbacRepositoryPermissions"
  azuread_authentication_as_arm_policy_enabled = true
  tags                                         = local.tags
}

resource "azurerm_role_assignment" "image_pull" {
  for_each = azurerm_user_assigned_identity.service

  scope                            = azurerm_container_registry.images.id
  role_definition_name             = "Container Registry Repository Reader"
  principal_id                     = each.value.principal_id
  principal_type                   = "ServicePrincipal"
  skip_service_principal_aad_check = true

  condition_version = "2.0"
  condition         = <<-EOT
    (
      !(ActionMatches{'Microsoft.ContainerRegistry/registries/repositories/content/read'})
      AND !(ActionMatches{'Microsoft.ContainerRegistry/registries/repositories/metadata/read'})
    )
    OR @Request[Microsoft.ContainerRegistry/registries/repositories:name] StringEqualsIgnoreCase '${each.key}'
  EOT
}
