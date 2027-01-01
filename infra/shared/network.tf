resource "azurerm_virtual_network" "application" {
  name                = "vnet-${local.prefix}"
  location            = azurerm_resource_group.application.location
  resource_group_name = azurerm_resource_group.application.name
  address_space       = ["10.50.0.0/16"]
  tags                = local.tags
}

resource "azurerm_subnet" "apps" {
  name                 = "snet-container-apps"
  resource_group_name  = azurerm_resource_group.application.name
  virtual_network_name = azurerm_virtual_network.application.name
  address_prefixes     = [cidrsubnet(one(azurerm_virtual_network.application.address_space), 8, 0)]
  service_endpoints    = ["Microsoft.Storage", "Microsoft.EventHub"]

  delegation {
    name = "container-apps"

    service_delegation {
      name    = "Microsoft.App/environments"
      actions = ["Microsoft.Network/virtualNetworks/subnets/join/action"]
    }
  }
}
