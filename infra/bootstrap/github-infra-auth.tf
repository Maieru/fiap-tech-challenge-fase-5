resource "azurerm_role_assignment" "github_infra_reader" {
  scope                            = azurerm_resource_group.state.id
  role_definition_name             = "Reader"
  principal_id                     = azurerm_user_assigned_identity.github_actions_infra.principal_id
  principal_type                   = "ServicePrincipal"
  skip_service_principal_aad_check = true
}

resource "azurerm_role_assignment" "github_bootstrap_state_reader" {
  scope                            = azurerm_storage_container.state.id
  role_definition_name             = "Storage Blob Data Reader"
  principal_id                     = azurerm_user_assigned_identity.github_actions_infra.principal_id
  principal_type                   = "ServicePrincipal"
  skip_service_principal_aad_check = true

  # O contêiner também receberá estados de outros ambientes.
  condition_version = "2.0"
  condition         = <<-EOT
    (
      !(ActionMatches{'Microsoft.Storage/storageAccounts/blobServices/containers/blobs/read'} AND NOT SubOperationMatches{'Blob.List'})
      OR @Resource[Microsoft.Storage/storageAccounts/blobServices/containers/blobs:path] StringEquals 'terraform/bootstrap/terraform.tfstate'
    )
    AND
    (
      !(ActionMatches{'Microsoft.Storage/storageAccounts/blobServices/containers/blobs/read'} AND SubOperationMatches{'Blob.List'})
      OR @Request[Microsoft.Storage/storageAccounts/blobServices/containers/blobs:prefix] StringStartsWith 'terraform/bootstrap/'
    )
  EOT
}
