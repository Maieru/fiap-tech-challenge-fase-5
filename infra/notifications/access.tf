resource "azurerm_role_definition" "email_sender" {
  name        = "fiapx-dev-email-sender-${local.suffix}"
  scope       = "/subscriptions/${data.azurerm_client_config.current.subscription_id}/resourceGroups/${local.group.name}"
  description = "Permissões do SDK Azure Communication Services para envio de e-mails pelo Video Service."

  permissions {
    actions = [
      "Microsoft.Communication/CommunicationServices/Read",
      "Microsoft.Communication/CommunicationServices/Write",
    ]
  }
}

resource "azurerm_role_assignment" "video_service" {
  scope              = azurerm_communication_service.notifications.id
  role_definition_id = azurerm_role_definition.email_sender.role_definition_resource_id
  principal_id       = local.video_service.principal_id
  principal_type     = "ServicePrincipal"
}
