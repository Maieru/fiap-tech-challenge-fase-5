data "azurerm_user_assigned_identity" "github" {
  name                = "id-fiapx-github-infra"
  resource_group_name = data.azurerm_resource_group.bootstrap.name
}

resource "azurerm_role_definition" "platform" {
  name  = "fiapx-dev-platform-${local.suffix}"
  scope = azurerm_resource_group.application.id

  permissions {
    actions = [
      "*/read",
      "Microsoft.ApiManagement/service/*",
      "Microsoft.App/containerApps/*",
      "Microsoft.App/jobs/*",
      "Microsoft.App/managedEnvironments/join/action",
      "Microsoft.App/managedEnvironments/write",
      "Microsoft.App/managedEnvironments/delete",
      "Microsoft.ContainerRegistry/registries/write",
      "Microsoft.ContainerRegistry/registries/delete",
      "Microsoft.Communication/communicationServices/*",
      "Microsoft.Communication/emailServices/*",
      "Microsoft.DBforPostgreSQL/flexibleServers/*",
      "Microsoft.EventHub/namespaces/*",
      "Microsoft.Insights/diagnosticSettings/*",
      "Microsoft.ManagedIdentity/userAssignedIdentities/assign/action",
      "Microsoft.Network/privateDnsZones/*",
      "Microsoft.Network/virtualNetworks/join/action",
      "Microsoft.Network/virtualNetworks/subnets/*",
      "Microsoft.OperationalInsights/workspaces/*",
    ]
  }
}

resource "azurerm_role_assignment" "platform" {
  scope              = azurerm_resource_group.application.id
  role_definition_id = azurerm_role_definition.platform.role_definition_resource_id
  principal_id       = data.azurerm_user_assigned_identity.github.principal_id
  principal_type     = "ServicePrincipal"
}

resource "azurerm_role_assignment" "image_push" {
  scope                = azurerm_resource_group.application.id
  role_definition_name = "Container Registry Repository Writer"
  principal_id         = data.azurerm_user_assigned_identity.github.principal_id
  principal_type       = "ServicePrincipal"
}

# Keep the role definition with shared. The CI identity may assign only this
# specific role to the Video Service when recreating the email resource.
resource "azurerm_role_definition" "email_sender" {
  name  = "fiapx-dev-email-sender-${local.suffix}"
  scope = azurerm_resource_group.application.id
  permissions {
    actions = [
      "Microsoft.Communication/CommunicationServices/Read",
      "Microsoft.Communication/CommunicationServices/Write",
    ]
  }
}

resource "azurerm_role_assignment" "email_delegation" {
  scope                = azurerm_resource_group.application.id
  principal_id         = data.azurerm_user_assigned_identity.github.principal_id
  principal_type       = "ServicePrincipal"
  role_definition_name = "Role Based Access Control Administrator"
  condition_version    = "2.0"
  condition            = <<-EOT
    (
      !(ActionMatches{'Microsoft.Authorization/roleAssignments/write'})
      OR (
        @Request[Microsoft.Authorization/roleAssignments:RoleDefinitionId] GuidEquals ${azurerm_role_definition.email_sender.role_definition_id}
        AND @Request[Microsoft.Authorization/roleAssignments:PrincipalId] GuidEquals ${azurerm_user_assigned_identity.service["video-service"].principal_id}
      )
    )
    AND
    (
      !(ActionMatches{'Microsoft.Authorization/roleAssignments/delete'})
      OR (
        @Resource[Microsoft.Authorization/roleAssignments:RoleDefinitionId] GuidEquals ${azurerm_role_definition.email_sender.role_definition_id}
        AND @Resource[Microsoft.Authorization/roleAssignments:PrincipalId] GuidEquals ${azurerm_user_assigned_identity.service["video-service"].principal_id}
      )
    )
  EOT
}

output "email_sender_role_id" {
  value = azurerm_role_definition.email_sender.role_definition_resource_id
}
