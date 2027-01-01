# State management requires leases and writes, but never container deletion.
resource "azurerm_role_definition" "dev_state" {
  name  = "fiapx-dev-state-${substr(sha256(azurerm_resource_group.state.id), 0, 12)}"
  scope = azurerm_resource_group.state.id

  permissions {
    data_actions = [
      "Microsoft.Storage/storageAccounts/blobServices/containers/blobs/read",
      "Microsoft.Storage/storageAccounts/blobServices/containers/blobs/write",
    ]
  }
}

resource "azurerm_role_assignment" "dev_state" {
  scope              = azurerm_storage_container.state.id
  role_definition_id = azurerm_role_definition.dev_state.role_definition_resource_id
  principal_id       = azurerm_user_assigned_identity.github_actions_infra.principal_id
  principal_type     = "ServicePrincipal"
  condition_version  = "2.0"
  condition          = <<-EOT
    (
      !(ActionMatches{'Microsoft.Storage/storageAccounts/blobServices/containers/blobs/read'} AND NOT SubOperationMatches{'Blob.List'})
      OR @Resource[Microsoft.Storage/storageAccounts/blobServices/containers/blobs:path] StringStartsWith 'terraform/dev/'
    )
    AND
    (
      !(ActionMatches{'Microsoft.Storage/storageAccounts/blobServices/containers/blobs/read'} AND SubOperationMatches{'Blob.List'})
      OR @Request[Microsoft.Storage/storageAccounts/blobServices/containers/blobs:prefix] StringStartsWith 'terraform/dev/'
    )
    AND
    (
      !(ActionMatches{'Microsoft.Storage/storageAccounts/blobServices/containers/blobs/write'})
      OR @Resource[Microsoft.Storage/storageAccounts/blobServices/containers/blobs:path] StringEquals 'terraform/dev/platform/terraform.tfstate'
      OR @Resource[Microsoft.Storage/storageAccounts/blobServices/containers/blobs:path] StringEquals 'terraform/dev/database/terraform.tfstate'
      OR @Resource[Microsoft.Storage/storageAccounts/blobServices/containers/blobs:path] StringEquals 'terraform/dev/messaging/terraform.tfstate'
      OR @Resource[Microsoft.Storage/storageAccounts/blobServices/containers/blobs:path] StringEquals 'terraform/dev/notifications/terraform.tfstate'
      OR @Resource[Microsoft.Storage/storageAccounts/blobServices/containers/blobs:path] StringEquals 'terraform/dev/observability/terraform.tfstate'
      OR @Resource[Microsoft.Storage/storageAccounts/blobServices/containers/blobs:path] StringEquals 'terraform/dev/applications/terraform.tfstate'
    )
  EOT
}
