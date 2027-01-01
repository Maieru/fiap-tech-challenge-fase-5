data "terraform_remote_state" "messaging" {
  backend = "azurerm"
  config = merge(data.terraform_remote_state.shared.config, {
    key = "terraform/dev/messaging/terraform.tfstate"
  })
}

resource "azurerm_log_analytics_workspace" "events" {
  name                = "law-fiapx-dev-events"
  resource_group_name = local.group.name
  location            = local.group.location
  sku                 = "PerGB2018"
  retention_in_days   = 30
  daily_quota_gb      = 0.5
  tags                = local.tags
}

resource "azurerm_monitor_diagnostic_setting" "events" {
  name                       = "fiapx-event-hubs"
  target_resource_id         = "/subscriptions/${data.azurerm_client_config.current.subscription_id}/resourceGroups/${local.group.name}/providers/Microsoft.EventHub/namespaces/${data.terraform_remote_state.messaging.outputs.kafka.namespace}"
  log_analytics_workspace_id = azurerm_log_analytics_workspace.events.id
  enabled_log {
    category = "OperationalLogs"
  }
  enabled_metric {
    category = "AllMetrics"
  }
}
