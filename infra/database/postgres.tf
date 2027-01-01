variable "administrator_password" {
  description = "Senha administrativa do PostgreSQL fornecida apenas durante a execução."
  type        = string
  sensitive   = true
  ephemeral   = true
  nullable    = false

  validation {
    condition = length(var.administrator_password) >= 16 && length(var.administrator_password) <= 128 && length([
      for pattern in ["[A-Z]", "[a-z]", "[0-9]", "[^A-Za-z0-9]"] : pattern if can(regex(pattern, var.administrator_password))
    ]) >= 3
    error_message = "Use 16 a 128 caracteres e pelo menos três classes entre maiúsculas, minúsculas, números e símbolos."
  }
}

resource "azurerm_postgresql_flexible_server" "application" {
  name                  = "psql-fiapx-dev-${local.suffix}"
  resource_group_name   = local.group.name
  location              = local.group.location
  version               = "17"
  sku_name              = "B_Standard_B1ms"
  storage_mb            = 32768
  backup_retention_days = 7

  administrator_login               = "fiapxadmin"
  administrator_password_wo         = var.administrator_password
  administrator_password_wo_version = 1

  authentication {
    active_directory_auth_enabled = true
    password_auth_enabled         = true
    tenant_id                     = data.azurerm_client_config.current.tenant_id
  }

  delegated_subnet_id           = azurerm_subnet.postgres.id
  private_dns_zone_id           = azurerm_private_dns_zone.postgres.id
  public_network_access_enabled = false
  tags                          = local.tags

  depends_on = [azurerm_private_dns_zone_virtual_network_link.postgres]

  lifecycle {
    ignore_changes = [zone]
  }
}

resource "azurerm_postgresql_flexible_server_configuration" "tls" {
  name      = "require_secure_transport"
  server_id = azurerm_postgresql_flexible_server.application.id
  value     = "on"
}

resource "azurerm_postgresql_flexible_server_database" "service" {
  for_each = {
    auth-service  = "auth_db"
    video-service = "fiap_videos"
  }

  name      = each.value
  server_id = azurerm_postgresql_flexible_server.application.id
  charset   = "UTF8"
  collation = "en_US.utf8"
}

output "databases" {
  description = "Parâmetros de conexão sem credenciais. Use um usuário por serviço."
  value = {
    for service, db in azurerm_postgresql_flexible_server_database.service : service => {
      host     = azurerm_postgresql_flexible_server.application.fqdn
      port     = 5432
      database = db.name
      ssl_mode = "VerifyFull"
    }
  }
}
