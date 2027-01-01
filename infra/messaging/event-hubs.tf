resource "azurerm_eventhub_namespace" "video" {
  name                         = "evhns-fiapx-dev-${local.suffix}"
  resource_group_name          = local.group.name
  location                     = local.group.location
  sku                          = "Standard"
  capacity                     = 1
  auto_inflate_enabled         = false
  minimum_tls_version          = "1.2"
  local_authentication_enabled = true
  tags                         = local.tags

  identity {
    type = "SystemAssigned"
  }

  network_rulesets {
    default_action                 = "Deny"
    trusted_service_access_enabled = false
    virtual_network_rule {
      subnet_id = local.network.apps_subnet_id
    }
  }
}

resource "azurerm_eventhub" "topic" {
  for_each = {
    "video.commands"     = 2
    "video.events"       = 2
    "video.commands.dlq" = 1
    "video.events.dlq"   = 1
  }

  name              = each.key
  namespace_id      = azurerm_eventhub_namespace.video.id
  partition_count   = each.value
  message_retention = 1
}

# VideoCloudClients uses a single namespace connection for production and consumption.
resource "azurerm_eventhub_namespace_authorization_rule" "service" {
  for_each = toset(["video-service", "video-processor"])

  name                = each.key
  namespace_name      = azurerm_eventhub_namespace.video.name
  resource_group_name = local.group.name
  listen              = true
  send                = true
  manage              = false
}

output "kafka" {
  description = "Namespace e referências das políticas para buscar as conexões sem expor chaves nos outputs."
  value = {
    namespace = azurerm_eventhub_namespace.video.name
    policies  = { for name, rule in azurerm_eventhub_namespace_authorization_rule.service : name => rule.id }
    topics    = keys(azurerm_eventhub.topic)
  }
}
