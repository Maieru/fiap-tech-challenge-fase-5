mock_provider "azurerm" {
  mock_data "azurerm_user_assigned_identity" {
    defaults = { principal_id = "33333333-3333-3333-3333-333333333333" }
  }
  mock_data "azurerm_client_config" {
    defaults = {
      subscription_id = "22222222-2222-2222-2222-222222222222"
    }
  }

  mock_data "azurerm_resource_group" {
    defaults = {
      location = "brazilsouth"
    }
  }
}

run "dev_environment" {
  command = plan

  assert {
    condition = (
      azurerm_role_assignment.image_push.role_definition_name == "Container Registry Repository Writer" &&
      azurerm_role_assignment.email_delegation.condition_version == "2.0" &&
      toset(one(azurerm_role_definition.email_sender.permissions).actions) == toset([
        "Microsoft.Communication/CommunicationServices/Read",
        "Microsoft.Communication/CommunicationServices/Write"
      ])
    )
    error_message = "A publicação precisa de escrita no ACR e delegação condicional para o e-mail."
  }

  assert {
    condition = (
      azurerm_resource_group.application.name == "rg-fiapx-dev" &&
      azurerm_resource_group.application.location == data.azurerm_resource_group.bootstrap.location &&
      one(azurerm_subnet.apps.address_prefixes) == "10.50.0.0/24" &&
      contains(azurerm_subnet.apps.service_endpoints, "Microsoft.EventHub") &&
      one(one(azurerm_subnet.apps.delegation).service_delegation).name == "Microsoft.App/environments" &&
      one(azurerm_container_app_environment.shared.workload_profile).workload_profile_type == "Consumption"
    )
    error_message = "O ambiente dev deve usar a região do bootstrap, uma sub-rede delegada e o perfil Consumption."
  }

  assert {
    condition = (
      azurerm_container_registry.images.sku == "Basic" &&
      !azurerm_container_registry.images.admin_enabled &&
      azurerm_container_registry.images.azuread_authentication_as_arm_policy_enabled &&
      azurerm_container_registry.images.role_assignment_mode == "AbacRepositoryPermissions" &&
      toset(keys(azurerm_role_assignment.image_pull)) == toset(["auth-service", "video-service", "video-processor", "frontend"]) &&
      alltrue([for name, grant in azurerm_role_assignment.image_pull :
        grant.role_definition_name == "Container Registry Repository Reader" &&
        grant.condition_version == "2.0" &&
        strcontains(grant.condition, "StringEqualsIgnoreCase '${name}'")
      ])
    )
    error_message = "Cada serviço deve baixar somente sua imagem, sem usar a senha de administrador do registro."
  }
}

run "video_access" {
  command = plan

  assert {
    condition = (
      can(regex("^[a-z0-9]{3,24}$", azurerm_storage_account.videos.name)) &&
      azurerm_storage_account.videos.account_replication_type == "LRS" &&
      azurerm_storage_account.videos.https_traffic_only_enabled &&
      azurerm_storage_account.videos.min_tls_version == "TLS1_2" &&
      !azurerm_storage_account.videos.shared_access_key_enabled &&
      !azurerm_storage_account.videos.allow_nested_items_to_be_public &&
      one(azurerm_storage_account.videos.identity).type == "SystemAssigned" &&
      one(azurerm_storage_account.videos.network_rules).default_action == "Deny" &&
      contains(azurerm_subnet.apps.service_endpoints, "Microsoft.Storage") &&
      azurerm_storage_container.videos.container_access_type == "private"
    )
    error_message = "Os vídeos devem ficar em um contêiner privado, com firewall, TLS e autenticação pelo Entra ID."
  }

  assert {
    condition = (
      toset(keys(azurerm_role_assignment.video_blobs)) == toset(["video-service", "video-processor"]) &&
      alltrue([for name, grant in azurerm_role_assignment.video_blobs :
        grant.role_definition_name == "Storage Blob Data Contributor" &&
        output.services[name].environment.Storage__Container == "fiap-videos" &&
        toset(keys(output.services[name].environment)) == toset(["AZURE_CLIENT_ID", "Storage__ServiceUrl", "Storage__Container"])
      ]) &&
      one(keys(output.services["auth-service"].environment)) == "AZURE_CLIENT_ID"
    )
    error_message = "Somente os serviços de vídeo devem receber o acesso e as configurações de Blob Storage."
  }
}
