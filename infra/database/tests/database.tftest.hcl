mock_provider "azurerm" {
  mock_data "azurerm_client_config" {
    defaults = { subscription_id = "22222222-2222-2222-2222-222222222222", tenant_id = "33333333-3333-3333-3333-333333333333" }
  }
}

override_data {
  target = data.terraform_remote_state.platform
  values = {
    outputs = {
      container_app_environment_id = "/subscriptions/22222222-2222-2222-2222-222222222222/resourceGroups/rg-fiapx-dev/providers/Microsoft.App/managedEnvironments/cae-fiapx-dev"
    }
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

variables {
  database_passwords = { auth-service = uuid(), video-service = uuid() }
}

run "private_postgres" {
  command = plan

  variables {
    administrator_password = "Mock-${uuid()}"
  }

  assert {
    condition = (
      !azurerm_postgresql_flexible_server.application.public_network_access_enabled &&
      azurerm_postgresql_flexible_server.application.sku_name == "B_Standard_B1ms" &&
      azurerm_postgresql_flexible_server.application.backup_retention_days >= 7 &&
      azurerm_postgresql_flexible_server_configuration.tls.value == "on" &&
      one(azurerm_subnet.postgres.address_prefixes) == "10.50.1.0/24" &&
      azurerm_private_dns_zone_virtual_network_link.postgres.virtual_network_id == local.network.id
    )
    error_message = "O PostgreSQL deve ficar na rede privada com DNS, TLS e backup."
  }

  assert {
    condition = (
      length(output.databases) == 2 &&
      output.databases["auth-service"].database == "auth_db" &&
      output.databases["video-service"].database == "fiap_videos"
    )
    error_message = "Cada API precisa do seu banco."
  }
}

run "reject_invalid_password" {
  command = plan
  variables {
    administrator_password = ""
  }
  expect_failures = [var.administrator_password]
}
