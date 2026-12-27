mock_provider "azurerm" {
  mock_data "azurerm_client_config" {
    defaults = {
      object_id       = "11111111-1111-1111-1111-111111111111"
      subscription_id = "22222222-2222-2222-2222-222222222222"
    }
  }
}

run "student_bootstrap" {
  command = plan

  assert {
    condition     = one(azurerm_resource_provider_registration.storage).name == "Microsoft.Storage"
    error_message = "Somente Microsoft.Storage deve ser registrado."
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
      azurerm_storage_account.state.min_tls_version == "TLS1_2" &&
      !azurerm_storage_account.state.shared_access_key_enabled &&
      !azurerm_storage_account.state.allow_nested_items_to_be_public &&
      azurerm_storage_container.state.container_access_type == "private"
    )
    error_message = "O estado deve exigir HTTPS e permanecer privado, sem autenticação por chave da conta."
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

run "existing_registration" {
  command = plan

  variables {
    register_storage_provider = false
    location                  = "canadacentral"
    state_principal_id        = "33333333-3333-3333-3333-333333333333"
  }

  assert {
    condition = (
      length(azurerm_resource_provider_registration.storage) == 0 &&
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
