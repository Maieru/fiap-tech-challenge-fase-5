locals {
  valid_environment = terraform.workspace == "default" && startswith(
    lower(local.platform.container_app_environment_id),
    "/subscriptions/${lower(data.azurerm_client_config.current.subscription_id)}/resourcegroups/rg-fiapx-dev/"
  )
  tags = {
    project     = "fiap-x"
    environment = "dev"
    managed_by  = "terraform"
    stage       = "applications"
  }
}

resource "azurerm_container_app" "service" {
  for_each = local.apps

  name                         = each.key
  resource_group_name          = local.shared.resource_group.name
  container_app_environment_id = local.platform.container_app_environment_id
  revision_mode                = "Single"
  workload_profile_name        = "Consumption"
  tags                         = merge(local.tags, { service = each.key })

  identity {
    type         = "UserAssigned"
    identity_ids = [local.shared.services[each.key].identity_id]
  }

  registry {
    server   = local.platform.registry_login_server
    identity = local.shared.services[each.key].identity_id
  }

  dynamic "secret" {
    for_each = toset(values(each.value.secrets))
    content {
      name  = secret.value
      value = local.secret_values[each.key][secret.value]
    }
  }

  template {
    min_replicas = each.value.replicas
    max_replicas = max(1, each.value.replicas)

    container {
      name   = each.key
      image  = "${local.platform.registry_login_server}/${each.key}:${var.image_tag}"
      cpu    = each.value.cpu
      memory = each.value.memory
      args   = each.key == "video-processor" ? ["--kafka"] : null

      dynamic "env" {
        for_each = merge(local.shared.services[each.key].environment, each.value.env, local.telemetry[each.key])
        content {
          name  = env.key
          value = env.value
        }
      }

      dynamic "env" {
        for_each = each.value.secrets
        content {
          name        = env.key
          secret_name = env.value
        }
      }
    }
  }

  dynamic "ingress" {
    for_each = each.key == "video-processor" ? [] : [each.key]
    content {
      external_enabled           = true
      allow_insecure_connections = false
      target_port                = 8080

      dynamic "ip_security_restriction" {
        for_each = each.key == "frontend" ? [] : ["gateway"]
        content {
          name             = "api-management"
          action           = "Allow"
          ip_address_range = "${one(azurerm_api_management.gateway.public_ip_addresses)}/32"
        }
      }

      traffic_weight {
        latest_revision = true
        percentage      = 100
      }
    }
  }

  lifecycle {
    precondition {
      condition     = local.valid_environment
      error_message = "Confira o workspace default, a assinatura ativa e o ambiente de desenvolvimento."
    }
  }
}

output "frontend_url" {
  description = "Entrada pública HTTPS da aplicação."
  value       = "https://${one(azurerm_container_app.service["frontend"].ingress).fqdn}"
}
