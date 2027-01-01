resource "azurerm_container_app_environment" "shared" {
  name                     = "cae-fiapx-dev"
  location                 = local.group.location
  resource_group_name      = local.group.name
  infrastructure_subnet_id = local.network.apps_subnet_id
  tags                     = local.tags

  workload_profile {
    name                  = "Consumption"
    workload_profile_type = "Consumption"
  }
}

resource "azurerm_container_registry" "images" {
  name                                         = "acrfiapxdev${local.suffix}"
  resource_group_name                          = local.group.name
  location                                     = local.group.location
  sku                                          = "Basic"
  admin_enabled                                = false
  role_assignment_mode                         = "AbacRepositoryPermissions"
  azuread_authentication_as_arm_policy_enabled = true
  tags                                         = local.tags
}
