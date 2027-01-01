mock_provider "azurerm" {
  mock_data "azurerm_client_config" {
    defaults = { subscription_id = "22222222-2222-2222-2222-222222222222" }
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
        id = "/subscriptions/22222222-2222-2222-2222-222222222222/resourceGroups/rg-fiapx-dev/providers/Microsoft.Network/virtualNetworks/vnet-fiapx-dev"
      }
    }
  }
}

override_data {
  target = data.terraform_remote_state.messaging
  values = { outputs = { kafka = { namespace = "evhns-test" } } }
}

variables {
  grafana_admin_password = uuid()
  grafana_client_ip      = "192.0.2.15"
}

run "private_telemetry" {
  command = plan

  assert {
    condition = (
      !one(azurerm_container_app.telemetry.ingress).external_enabled &&
      length(one(azurerm_container_app.telemetry.template).container) == 5 &&
      one(one(azurerm_container_app.grafana.ingress).ip_security_restriction).ip_address_range == "192.0.2.15/32" &&
      !one(azurerm_container_app.grafana.ingress).allow_insecure_connections
    )
    error_message = "Mantenha a coleta interna e o Grafana acessível apenas pelo IP autorizado via HTTPS."
  }

  assert {
    condition = (
      length(local.dashboard.panels) == 12 &&
      !strcontains(jsonencode(local.dashboard), "kafka_") &&
      endswith(azurerm_monitor_diagnostic_setting.events.target_resource_id, "/namespaces/evhns-test") &&
      one(azurerm_monitor_diagnostic_setting.events.enabled_metric).category == "AllMetrics"
    )
    error_message = "O painel deve mostrar os sinais das aplicações e o Azure Monitor deve receber as métricas do Event Hubs."
  }
}

run "reject_public_access" {
  command = plan
  variables { grafana_client_ip = "0.0.0.0/0" }
  expect_failures = [var.grafana_client_ip]
}
