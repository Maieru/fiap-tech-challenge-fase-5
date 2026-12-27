output "backend_config" {
  description = "Configuração parcial do backend azurerm. Defina uma chave diferente em cada raiz Terraform."
  value       = <<-HCL
    resource_group_name  = "${azurerm_resource_group.state.name}"
    storage_account_name = "${azurerm_storage_account.state.name}"
    container_name       = "${azurerm_storage_container.state.name}"
    use_azuread_auth     = true
    use_cli              = true
  HCL

  depends_on = [azurerm_role_assignment.state]
}
