mock_provider "azurerm" {
  mock_data "azurerm_client_config" {
    defaults = {
      object_id       = "11111111-1111-1111-1111-111111111111"
      subscription_id = "22222222-2222-2222-2222-222222222222"
      tenant_id       = "44444444-4444-4444-4444-444444444444"
    }
  }
}

run "student_bootstrap" {
  command = plan

  assert {
    condition = (
      one(azurerm_resource_provider_registration.storage).name == "Microsoft.Storage" &&
      one(azurerm_resource_provider_registration.managed_identity).name == "Microsoft.ManagedIdentity" &&
      toset(keys(azurerm_resource_provider_registration.shared)) == toset([
        "Microsoft.ApiManagement", "Microsoft.App", "Microsoft.Communication", "Microsoft.ContainerRegistry", "Microsoft.DBforPostgreSQL",
        "Microsoft.EventHub", "microsoft.insights", "Microsoft.Network", "Microsoft.OperationalInsights"
      ])
    )
    error_message = "O bootstrap deve registrar os provedores de estado, identidade e infraestrutura compartilhada."
  }

  assert {
    condition = (
      azurerm_storage_account.state.location == "brazilsouth" &&
      azurerm_storage_account.state.account_replication_type == "LRS" &&
      azurerm_storage_account.state.account_tier == "Standard" &&
      can(regex("^[a-z0-9]{3,24}$", azurerm_storage_account.state.name))
    )
    error_message = "A conta deve usar um nome válido e o perfil de armazenamento previsto para a demonstração."
  }

  assert {
    condition = (
      azurerm_storage_account.state.https_traffic_only_enabled &&
      one(azurerm_storage_account.state.identity).type == "SystemAssigned" &&
      azurerm_storage_account.state.min_tls_version == "TLS1_2" &&
      !azurerm_storage_account.state.shared_access_key_enabled &&
      !azurerm_storage_account.state.allow_nested_items_to_be_public &&
      azurerm_storage_container.state.container_access_type == "private"
    )
    error_message = "A conta deve ter identidade gerenciada, exigir HTTPS e manter o estado privado, sem autenticação por chave."
  }

  assert {
    condition = (
      azurerm_storage_account.state.blob_properties[0].versioning_enabled &&
      azurerm_storage_account.state.blob_properties[0].delete_retention_policy[0].days == 14 &&
      azurerm_storage_account.state.blob_properties[0].container_delete_retention_policy[0].days == 14
    )
    error_message = "O estado deve ter versionamento e retenção de exclusões."
  }

  assert {
    condition = (
      azurerm_role_assignment.state.role_definition_name == "Storage Blob Data Contributor" &&
      azurerm_role_assignment.state.principal_id == data.azurerm_client_config.current.object_id &&
      strcontains(output.backend_config, "use_azuread_auth     = true") &&
      !strcontains(output.backend_config, "access_key")
    )
    error_message = "O backend deve usar o Entra ID e conceder acesso ao principal autenticado."
  }
}

run "github_actions_oidc" {
  command = plan

  assert {
    condition = (
      azurerm_federated_identity_credential.github_actions_infra.issuer == "https://token.actions.githubusercontent.com" &&
      one(azurerm_federated_identity_credential.github_actions_infra.audience) == "api://AzureADTokenExchange" &&
      azurerm_federated_identity_credential.github_actions_infra.subject == "repo:Maieru@67087888/fiap-tech-challenge-fase-5@1494977146:ref:refs/heads/main"
    )
    error_message = "A federação deve aceitar somente tokens do GitHub para o Azure na main deste repositório."
  }

  assert {
    condition = (
      azurerm_role_assignment.github_infra_reader.role_definition_name == "Reader" &&
      azurerm_role_assignment.github_bootstrap_state_reader.role_definition_name == "Storage Blob Data Reader" &&
      azurerm_role_assignment.github_bootstrap_state_reader.condition_version == "2.0" &&
      strcontains(azurerm_role_assignment.github_bootstrap_state_reader.condition, "StringEquals 'terraform/bootstrap/terraform.tfstate'") &&
      strcontains(azurerm_role_assignment.github_bootstrap_state_reader.condition, "StringStartsWith 'terraform/bootstrap/'")
    )
    error_message = "O Actions deve ter somente leitura no bootstrap."
  }

  assert {
    condition = (
      strcontains(azurerm_role_assignment.dev_state.condition, "AND NOT SubOperationMatches{'Blob.List'}") &&
      !strcontains(azurerm_role_assignment.dev_state.condition, "blobs:prefix") &&
      strcontains(azurerm_role_assignment.dev_state.condition, "blobs:path] StringStartsWith 'terraform/dev/'")
    )
    error_message = "A descoberta de workspaces deve listar o contêiner tfstate sem liberar a leitura de conteúdo fora de dev nesta função."
  }

  assert {
    condition = (
      !strcontains(azurerm_role_assignment.dev_state.condition, "terraform/dev/shared/") &&
      !strcontains(azurerm_role_assignment.dev_state.condition, "terraform/bootstrap/") &&
      alltrue([for stage in ["platform", "database", "messaging", "notifications", "observability", "applications"] :
        strcontains(azurerm_role_assignment.dev_state.condition, "terraform/dev/${stage}/terraform.tfstate")
      ])
    )
    error_message = "Somente as seis etapas descartáveis devem permitir escrita."
  }

  assert {
    condition = (
      toset(keys(output.github_actions_secrets)) == toset(["AZURE_CLIENT_ID", "AZURE_SUBSCRIPTION_ID", "AZURE_TENANT_ID"]) &&
      output.github_actions_secrets.AZURE_SUBSCRIPTION_ID == data.azurerm_client_config.current.subscription_id &&
      output.github_actions_secrets.AZURE_TENANT_ID == data.azurerm_client_config.current.tenant_id
    )
    error_message = "Exponha apenas os três IDs necessários para azure/login."
  }
}

run "existing_registration" {
  command = plan

  variables {
    register_storage_provider              = false
    register_managed_identity_provider     = false
    externally_registered_shared_providers = ["Microsoft.Network"]
    location                               = "canadacentral"
    state_principal_id                     = "33333333-3333-3333-3333-333333333333"
  }

  assert {
    condition = (
      length(azurerm_resource_provider_registration.storage) == 0 &&
      length(azurerm_resource_provider_registration.managed_identity) == 0 &&
      !contains(keys(azurerm_resource_provider_registration.shared), "Microsoft.Network") &&
      length(azurerm_resource_provider_registration.shared) == 8 &&
      azurerm_storage_account.state.location == var.location &&
      azurerm_role_assignment.state.principal_id == var.state_principal_id
    )
    error_message = "A configuração explícita deve preservar um registro existente e respeitar a região e o principal informados."
  }
}

run "reject_invalid_principal" {
  command = plan

  variables {
    state_principal_id = "nome-do-usuario"
  }

  expect_failures = [var.state_principal_id]
}
