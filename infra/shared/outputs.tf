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

output "container_app_environment_id" {
  description = "Ambiente que hospedará as APIs e o processador."
  value       = azurerm_container_app_environment.shared.id
}

output "registry" {
  description = "Registro para publicação das imagens."
  value = {
    id           = azurerm_container_registry.images.id
    login_server = azurerm_container_registry.images.login_server
  }
}

output "services" {
  description = "Identidade, repositório e configuração sem segredos para cada Container App."
  value = {
    for name, identity in azurerm_user_assigned_identity.service : name => {
      identity_id  = identity.id
      principal_id = identity.principal_id
      repository   = "${azurerm_container_registry.images.login_server}/${name}"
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
