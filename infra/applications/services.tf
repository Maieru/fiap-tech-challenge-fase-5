locals {
  telemetry = {
    for name in keys(local.apps) : name => name == "frontend" ? tomap({
      OTLP_HOST = local.otlp_host
      }) : tomap({
      OTEL_SERVICE_NAME                                                   = name
      OTEL_EXPORTER_OTLP_ENDPOINT                                         = "https://${local.otlp_host}"
      OTEL_EXPORTER_OTLP_PROTOCOL                                         = "http/protobuf"
      OTEL_METRIC_EXPORT_INTERVAL                                         = "10000"
      "Logging__LogLevel__Microsoft.EntityFrameworkCore.Database.Command" = "Warning"
    })
  }

  database_users = {
    auth-service  = "fiap_auth"
    video-service = "fiap_videos"
  }

  # Double quotes inside quoted Npgsql values must be escaped by doubling them.
  connections = {
    for service, user in local.database_users : service => format(
      "Host=%s;Port=%d;Database=%s;Username=%s;Password=\"%s\";SSL Mode=%s",
      local.databases[service].host, local.databases[service].port, local.databases[service].database,
      user, replace(var.database_passwords[service], "\"", "\"\""), local.databases[service].ssl_mode
    )
  }

  secret_values = {
    auth-service = {
      postgres = local.connections["auth-service"]
      jwt      = var.jwt_signing_key
    }
    video-service = {
      postgres = local.connections["video-service"]
      jwt      = var.jwt_signing_key
      kafka    = data.azurerm_eventhub_namespace_authorization_rule.service["video-service"].primary_connection_string
    }
    video-processor = {
      kafka = data.azurerm_eventhub_namespace_authorization_rule.service["video-processor"].primary_connection_string
    }
    frontend = {}
  }

  api = {
    ASPNETCORE_ENVIRONMENT     = "Production"
    ASPNETCORE_HTTP_PORTS      = "8080"
    Database__MigrateOnStartup = "true"
  }

  apps = {
    auth-service = {
      cpu      = 0.25
      memory   = "0.5Gi"
      replicas = 0
      env = merge(local.api, {
        Jwt__Issuer   = "fiap-auth"
        Jwt__Audience = "fiap-video"
      })
      secrets = {
        ConnectionStrings__Auth = "postgres"
        Jwt__SigningKey         = "jwt"
      }
    }
    video-service = {
      cpu      = 0.5
      memory   = "1Gi"
      replicas = 1
      env = merge(local.api, local.email, {
        Authentication__Schemes__Bearer__ValidIssuer            = "fiap-auth"
        Authentication__Schemes__Bearer__ValidAudiences__0      = "fiap-video"
        Authentication__Schemes__Bearer__SigningKeys__0__Issuer = "fiap-auth"
      })
      secrets = {
        ConnectionStrings__Videos                              = "postgres"
        Authentication__Schemes__Bearer__SigningKeys__0__Value = "jwt"
        Kafka__EventHubsConnectionString                       = "kafka"
      }
    }
    video-processor = {
      cpu      = 1
      memory   = "2Gi"
      replicas = 2
      env      = {}
      secrets  = { Kafka__EventHubsConnectionString = "kafka" }
    }
    frontend = {
      cpu      = 0.25
      memory   = "0.5Gi"
      replicas = 0
      env = {
        API_HOST = trimprefix(azurerm_api_management.gateway.gateway_url, "https://")
      }
      secrets = {}
    }
  }
}
