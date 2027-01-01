resource "azurerm_subnet" "postgres" {
  name                 = "snet-postgresql"
  resource_group_name  = local.group.name
  virtual_network_name = local.network.name
  address_prefixes     = ["10.50.1.0/24"]
  service_endpoints    = ["Microsoft.Storage"]

  delegation {
    name = "postgresql"
    service_delegation {
      name    = "Microsoft.DBforPostgreSQL/flexibleServers"
      actions = ["Microsoft.Network/virtualNetworks/subnets/join/action"]
    }
  }
}

resource "azurerm_private_dns_zone" "postgres" {
  name                = "fiapx-dev.postgres.database.azure.com"
  resource_group_name = local.group.name
  tags                = local.tags
}

resource "azurerm_private_dns_zone_virtual_network_link" "postgres" {
  name                  = "link-fiapx-dev-postgres"
  resource_group_name   = local.group.name
  private_dns_zone_name = azurerm_private_dns_zone.postgres.name
  virtual_network_id    = local.network.id
  registration_enabled  = false
  tags                  = local.tags
}
