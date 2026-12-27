resource "azurerm_storage_account" "videos" {
  name                     = "stfiapx${local.environment}${local.suffix}"
  resource_group_name      = azurerm_resource_group.application.name
  location                 = azurerm_resource_group.application.location
  account_kind             = "StorageV2"
  account_tier             = "Standard"
  account_replication_type = "LRS"

  https_traffic_only_enabled      = true
  min_tls_version                 = "TLS1_2"
  allow_nested_items_to_be_public = false
  shared_access_key_enabled       = false
  default_to_oauth_authentication = true
  local_user_enabled              = false

  identity {
    type = "SystemAssigned"
  }

  network_rules {
    default_action             = "Deny"
    bypass                     = ["None"]
    virtual_network_subnet_ids = [azurerm_subnet.apps.id]
  }

  tags = local.tags
}

resource "azurerm_storage_container" "videos" {
  name                  = "fiap-videos"
  storage_account_id    = azurerm_storage_account.videos.id
  container_access_type = "private"
}

resource "azurerm_role_assignment" "video_blobs" {
  for_each = toset(["video-service", "video-processor"])

  scope                            = azurerm_storage_container.videos.id
  role_definition_name             = "Storage Blob Data Contributor"
  principal_id                     = azurerm_user_assigned_identity.service[each.key].principal_id
  principal_type                   = "ServicePrincipal"
  skip_service_principal_aad_check = true
}
