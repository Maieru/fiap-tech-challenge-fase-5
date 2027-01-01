mock_provider "azurerm" {
  mock_data "azurerm_client_config" {
    defaults = { subscription_id = "22222222-2222-2222-2222-222222222222" }
  }
}

override_data {
  target = data.terraform_remote_state.shared
  values = {
    outputs = {
      resource_group = { name = "rg-fiapx-dev", location = "brazilsouth" }
      network = {
        id = "/subscriptions/22222222-2222-2222-2222-222222222222/resourceGroups/rg-fiapx-dev/providers/Microsoft.Network/virtualNetworks/vnet-fiapx-dev"
      }
      services = {
        video-service = { principal_id = "33333333-3333-3333-3333-333333333333" }
      }
    }
  }
}

run "managed_email" {
  command = plan

  assert {
    condition = (
      azurerm_communication_service.notifications.data_location == "Brazil" &&
      azurerm_email_communication_service.notifications.data_location == azurerm_communication_service.notifications.data_location &&
      azurerm_email_communication_service_domain.managed.name == "AzureManagedDomain" &&
      azurerm_email_communication_service_domain.managed.domain_management == "AzureManaged" &&
      !azurerm_email_communication_service_domain.managed.user_engagement_tracking_enabled
    )
    error_message = "Use um domínio gerenciado na mesma geografia do serviço, sem rastreamento."
  }

  assert {
    condition = (
      azurerm_role_assignment.video_service.principal_id == "33333333-3333-3333-3333-333333333333" &&
      toset(one(azurerm_role_definition.email_sender.permissions).actions) == toset([
        "Microsoft.Communication/CommunicationServices/Read",
        "Microsoft.Communication/CommunicationServices/Write"
      ]) &&
      output.video_service_environment.Email__Provider == "Azure" &&
      toset(keys(output.video_service_environment)) == toset(["Email__Endpoint", "Email__From", "Email__Provider"])
    )
    error_message = "O Video Service deve usar sua identidade e receber apenas as configurações públicas de e-mail."
  }
}
