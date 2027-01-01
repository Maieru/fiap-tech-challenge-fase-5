variable "database_passwords" {
  description = "Senhas dos usuários das APIs, também fornecidas à etapa applications."
  type = object({
    auth-service  = string
    video-service = string
  })
  sensitive = true
  nullable  = false

  validation {
    condition     = alltrue([for password in values(var.database_passwords) : try(length(trimspace(password)) >= 16, false)])
    error_message = "Forneça duas senhas de pelo menos 16 caracteres."
  }
}

resource "azurerm_container_app_job" "initialize" {
  name                         = "init-fiapx-dev"
  resource_group_name          = local.group.name
  location                     = local.group.location
  container_app_environment_id = data.terraform_remote_state.platform.outputs.container_app_environment_id
  replica_timeout_in_seconds   = 120
  replica_retry_limit          = 3
  tags                         = local.tags

  identity {
    type = "SystemAssigned"
  }

  manual_trigger_config {
    parallelism              = 1
    replica_completion_count = 1
  }

  dynamic "secret" {
    for_each = toset(["auth-service", "video-service"])
    content {
      name  = secret.value
      value = var.database_passwords[secret.value]
    }
  }

  template {
    container {
      name    = "initialize"
      image   = "postgres:17-alpine"
      cpu     = 0.25
      memory  = "0.5Gi"
      command = ["/bin/sh", "-ec"]
      args    = [file("${path.module}/initialize.sh")]

      env {
        name  = "PGHOST"
        value = azurerm_postgresql_flexible_server.application.fqdn
      }
      env {
        name        = "AUTH_PASSWORD"
        secret_name = "auth-service"
      }
      env {
        name        = "VIDEO_PASSWORD"
        secret_name = "video-service"
      }
    }
  }
}

resource "azurerm_postgresql_flexible_server_active_directory_administrator" "initialize" {
  server_name         = azurerm_postgresql_flexible_server.application.name
  resource_group_name = local.group.name
  tenant_id           = data.azurerm_client_config.current.tenant_id
  object_id           = one(azurerm_container_app_job.initialize.identity).principal_id
  principal_name      = azurerm_container_app_job.initialize.name
  principal_type      = "ServicePrincipal"
}
