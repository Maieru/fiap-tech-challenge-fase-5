resource "azurerm_communication_service" "notifications" {
  name                = "acs-fiapx-dev-${local.suffix}"
  resource_group_name = local.group.name
  data_location       = "Brazil"
  tags                = local.tags
}

resource "azurerm_email_communication_service" "notifications" {
  name                = "email-fiapx-dev-${local.suffix}"
  resource_group_name = local.group.name
  data_location       = azurerm_communication_service.notifications.data_location
  tags                = local.tags
}

resource "azurerm_email_communication_service_domain" "managed" {
  name                             = "AzureManagedDomain"
  email_service_id                 = azurerm_email_communication_service.notifications.id
  domain_management                = "AzureManaged"
  user_engagement_tracking_enabled = false
  tags                             = local.tags
}

resource "azurerm_communication_service_email_domain_association" "managed" {
  communication_service_id = azurerm_communication_service.notifications.id
  email_service_domain_id  = azurerm_email_communication_service_domain.managed.id
}

output "video_service_environment" {
  description = "Configuração de e-mail para combinar com o ambiente do Video Service definido no shared."
  value = {
    Email__Provider = "Azure"
    Email__Endpoint = "https://${azurerm_communication_service.notifications.hostname}"
    Email__From     = "DoNotReply@${azurerm_email_communication_service_domain.managed.from_sender_domain}"
  }

  depends_on = [
    azurerm_communication_service_email_domain_association.managed,
    azurerm_role_assignment.video_service
  ]
}
