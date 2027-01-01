variable "grafana_admin_password" {
  type        = string
  sensitive   = true
  nullable    = false
  description = "Senha do administrador do Grafana de desenvolvimento."
  validation {
    condition     = length(var.grafana_admin_password) >= 16
    error_message = "Use uma senha de pelo menos 16 caracteres."
  }
}

variable "grafana_client_ip" {
  type        = string
  nullable    = false
  description = "Endereço IPv4 público autorizado a acessar o Grafana."
  validation {
    condition     = can(cidrnetmask("${var.grafana_client_ip}/32"))
    error_message = "Informe um único endereço IPv4 sem máscara."
  }
}

locals {
  grafana_path = "${path.module}/../../src/observability/grafana"
  original     = jsondecode(file("${local.grafana_path}/dashboards/fiap-x.json"))
  # Kafka exporter and broker files only exist in Compose.
  dashboard = merge(local.original, {
    title = "FIAP X · Azure"
    panels = [for panel in local.original.panels : merge(panel, {
      title = panel.id == 33 ? "Logs da aplicação" : panel.title
      gridPos = merge(panel.gridPos, {
        y = panel.gridPos.y - 21
        w = panel.id == 6 ? 24 : panel.gridPos.w
      })
    }) if contains([31, 1, 2, 17, 4, 18, 32, 3, 19, 5, 33, 6], panel.id)]
  })
  sources = yamldecode(file("${local.grafana_path}/provisioning/datasources/fiap.yaml"))
  grafana_files = {
    "dashboards/fiap-x.json"            = jsonencode(local.dashboard)
    "provisioning/dashboards/fiap.yaml" = replace(file("${local.grafana_path}/provisioning/dashboards/fiap.yaml"), "/etc/grafana/dashboards", "/fiap/dashboards")
    "provisioning/datasources/fiap.yaml" = yamlencode({
      apiVersion = 1
      datasources = [for source in local.sources.datasources : merge(source, {
        url = "https://${local.host}/${source.uid}"
      })]
    })
  }
}

resource "azurerm_container_app" "grafana" {
  name                         = "grafana"
  resource_group_name          = local.group.name
  container_app_environment_id = local.environment_id
  revision_mode                = "Single"
  workload_profile_name        = "Consumption"
  tags                         = local.tags

  secret {
    name  = "admin-password"
    value = var.grafana_admin_password
  }

  ingress {
    external_enabled           = true
    allow_insecure_connections = false
    target_port                = 3000
    ip_security_restriction {
      name             = "authorized-client"
      action           = "Allow"
      ip_address_range = "${var.grafana_client_ip}/32"
    }
    traffic_weight {
      latest_revision = true
      percentage      = 100
    }
  }

  template {
    min_replicas = 1
    max_replicas = 1
    volume {
      name         = "config"
      storage_type = "EmptyDir"
    }
    init_container {
      name    = "configure"
      image   = "busybox:1.37"
      cpu     = 0.25
      memory  = "0.5Gi"
      command = ["/bin/sh", "-ec"]
      args = [join("\n", concat(["mkdir -p /fiap/provisioning/plugins /fiap/provisioning/alerting /fiap/provisioning/notifiers"], [for path, content in local.grafana_files :
        "mkdir -p /fiap/${dirname(path)} && echo '${base64gzip(content)}' | base64 -d | gzip -d > /fiap/${path}"
      ]))]
      volume_mounts {
        name = "config"
        path = "/fiap"
      }
    }
    container {
      name   = "grafana"
      image  = "grafana/grafana:12.4.0"
      cpu    = 0.5
      memory = "1Gi"

      env {
        name        = "GF_SECURITY_ADMIN_PASSWORD"
        secret_name = "admin-password"
      }
      dynamic "env" {
        for_each = {
          GF_PATHS_PROVISIONING                     = "/fiap/provisioning"
          GF_DASHBOARDS_DEFAULT_HOME_DASHBOARD_PATH = "/fiap/dashboards/fiap-x.json"
          GF_AUTH_ANONYMOUS_ENABLED                 = "false"
          GF_USERS_ALLOW_SIGN_UP                    = "false"
          GF_SECURITY_COOKIE_SECURE                 = "true"
          GF_PLUGINS_PREINSTALL_DISABLED            = "true"
          GF_ANALYTICS_REPORTING_ENABLED            = "false"
        }
        content {
          name  = env.key
          value = env.value
        }
      }
      volume_mounts {
        name = "config"
        path = "/fiap"
      }
    }
  }
}

output "dashboard_url" {
  value       = "https://${one(azurerm_container_app.grafana.ingress).fqdn}/d/fiap-x"
  description = "Painel de desenvolvimento acessível pelo IPv4 autorizado."
}
