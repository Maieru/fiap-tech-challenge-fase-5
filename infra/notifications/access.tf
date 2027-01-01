resource "azurerm_role_assignment" "video_service" {
  scope              = azurerm_communication_service.notifications.id
  role_definition_id = data.terraform_remote_state.shared.outputs.email_sender_role_id
  principal_id       = local.video_service.principal_id
  principal_type     = "ServicePrincipal"
}
