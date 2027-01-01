output "resource_group" {
  description = "Grupo e região comuns às etapas do ambiente."
  value = {
    name     = azurerm_resource_group.application.name
    location = azurerm_resource_group.application.location
  }
}

output "network" {
  description = "Rede para integração privada das próximas etapas."
  value = {
    id             = azurerm_virtual_network.application.id
    name           = azurerm_virtual_network.application.name
    apps_subnet_id = azurerm_subnet.apps.id
  }
}

output "services" {
  description = "Identidade e configuração sem segredos para cada Container App."
  value = {
    for name, identity in azurerm_user_assigned_identity.service : name => {
      identity_id  = identity.id
      principal_id = identity.principal_id
      environment = merge(
        { AZURE_CLIENT_ID = identity.client_id },
        contains(keys(azurerm_role_assignment.video_blobs), name) ? {
          Storage__ServiceUrl = azurerm_storage_account.videos.primary_blob_endpoint
          Storage__Container  = azurerm_storage_container.videos.name
        } : {}
      )
    }
  }
}
