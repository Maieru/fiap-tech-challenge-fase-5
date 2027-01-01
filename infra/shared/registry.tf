resource "azurerm_role_assignment" "image_pull" {
  for_each = azurerm_user_assigned_identity.service

  scope                            = azurerm_resource_group.application.id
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
