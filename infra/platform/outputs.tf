output "container_app_environment_id" {
  description = "Ambiente que hospedará as APIs e o processador."
  value       = azurerm_container_app_environment.shared.id
}

output "registry_login_server" {
  value = azurerm_container_registry.images.login_server
}
