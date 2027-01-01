mock_provider "azurerm" {
  mock_data "azurerm_client_config" {
    defaults = { subscription_id = "22222222-2222-2222-2222-222222222222", tenant_id = "33333333-3333-3333-3333-333333333333" }
  }
}

override_data {
  target = data.terraform_remote_state.shared
  values = {
    outputs = {
      resource_group = { name = "rg-fiapx-dev", location = "brazilsouth" }
      network = {
        name           = "vnet-fiapx-dev"
        id             = "/subscriptions/22222222-2222-2222-2222-222222222222/resourceGroups/rg-fiapx-dev/providers/Microsoft.Network/virtualNetworks/vnet-fiapx-dev"
        apps_subnet_id = "/subscriptions/22222222-2222-2222-2222-222222222222/resourceGroups/rg-fiapx-dev/providers/Microsoft.Network/virtualNetworks/vnet-fiapx-dev/subnets/snet-container-apps"
      }
    }
  }
}

run "disposable_platform" {
  command = plan

  assert {
    condition = (
      one(azurerm_container_app_environment.shared.workload_profile).workload_profile_type == "Consumption" &&
      azurerm_container_app_environment.shared.infrastructure_subnet_id == local.network.apps_subnet_id &&
      azurerm_container_registry.images.sku == "Basic" &&
      !azurerm_container_registry.images.admin_enabled &&
      azurerm_container_registry.images.azuread_authentication_as_arm_policy_enabled &&
      azurerm_container_registry.images.role_assignment_mode == "AbacRepositoryPermissions"
    )
    error_message = "Use o perfil Consumption na sub-rede do shared e ACR Basic com ABAC e sem administrador."
  }
}
