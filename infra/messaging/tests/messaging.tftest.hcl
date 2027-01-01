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
        name           = "vnet-fiapx-dev"
        id             = "/subscriptions/22222222-2222-2222-2222-222222222222/resourceGroups/rg-fiapx-dev/providers/Microsoft.Network/virtualNetworks/vnet-fiapx-dev"
        apps_subnet_id = "/subscriptions/22222222-2222-2222-2222-222222222222/resourceGroups/rg-fiapx-dev/providers/Microsoft.Network/virtualNetworks/vnet-fiapx-dev/subnets/snet-container-apps"
      }
    }
  }
}

run "video_kafka" {
  command = plan

  assert {
    condition = (
      azurerm_eventhub_namespace.video.sku == "Standard" &&
      azurerm_eventhub_namespace.video.capacity == 1 &&
      !azurerm_eventhub_namespace.video.auto_inflate_enabled &&
      azurerm_eventhub_namespace.video.minimum_tls_version == "1.2" &&
      one(azurerm_eventhub_namespace.video.network_rulesets).default_action == "Deny" &&
      one(one(azurerm_eventhub_namespace.video.network_rulesets).virtual_network_rule).subnet_id == local.network.apps_subnet_id
    )
    error_message = "O namespace deve usar Standard com capacidade fixa, TLS e acesso pela sub-rede dos apps."
  }

  assert {
    condition = (
      toset(output.kafka.topics) == toset(["video.commands", "video.events", "video.commands.dlq", "video.events.dlq"]) &&
      azurerm_eventhub.topic["video.commands"].partition_count >= 2 &&
      toset(keys(output.kafka.policies)) == toset(["video-service", "video-processor"]) &&
      alltrue([for rule in azurerm_eventhub_namespace_authorization_rule.service : rule.listen && rule.send && !rule.manage])
    )
    error_message = "Os serviços de vídeo precisam dos quatro tópicos e de políticas sem administração."
  }
}
