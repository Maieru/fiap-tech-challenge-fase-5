locals {
  containers = {
    router = {
      image = "caddy:2-alpine"
      args  = ["caddy", "run", "--config", "/config/fiap/Caddyfile"]
    }
    collector = {
      image = "otel/opentelemetry-collector-contrib:0.145.0"
      args  = ["--config=/config/fiap/collector.yaml"]
    }
    prometheus = {
      image = "prom/prometheus:v3.9.1"
      args  = ["--config.file=/config/fiap/prometheus.yaml", "--storage.tsdb.path=/tmp/prometheus", "--storage.tsdb.retention.time=6h", "--storage.tsdb.retention.size=512MB"]
    }
    loki = {
      image = "grafana/loki:3.6.4"
      args  = ["-config.file=/config/fiap/loki.yaml"]
    }
    tempo = {
      image = "grafana/tempo:2.9.0"
      args  = ["-config.file=/config/fiap/tempo.yaml"]
    }
  }
  config_files = ["Caddyfile", "collector.yaml", "prometheus.yaml", "tempo.yaml", "loki.yaml"]
}

resource "azurerm_container_app" "telemetry" {
  name                         = "telemetry"
  resource_group_name          = local.group.name
  container_app_environment_id = local.environment_id
  revision_mode                = "Single"
  workload_profile_name        = "Consumption"
  tags                         = local.tags

  ingress {
    external_enabled           = false
    allow_insecure_connections = false
    target_port                = 8080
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
      args = [join("\n", [for name in local.config_files :
        "echo '${filebase64("${path.module}/config/${name}")}' | base64 -d > /config/fiap/${name}"
      ])]
      volume_mounts {
        name = "config"
        path = "/config/fiap"
      }
    }

    dynamic "container" {
      for_each = local.containers
      content {
        name   = container.key
        image  = container.value.image
        args   = container.value.args
        cpu    = 0.25
        memory = "0.5Gi"
        volume_mounts {
          name = "config"
          path = "/config/fiap"
        }
      }
    }
  }
}

locals {
  host = one(azurerm_container_app.telemetry.ingress).fqdn
}

output "otlp_host" {
  description = "Host interno para OTLP/HTTP por HTTPS."
  value       = local.host
}
