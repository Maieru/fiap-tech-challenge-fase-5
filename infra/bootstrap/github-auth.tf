locals {
  # GitHub inclui os IDs imutáveis do proprietário e do repositório no subject.
  github_repository = "Maieru@67087888/fiap-tech-challenge-fase-5@1494977146"
}

resource "azurerm_user_assigned_identity" "github_actions_infra" {
  name                = "id-fiapx-github-infra"
  resource_group_name = azurerm_resource_group.state.name
  location            = azurerm_resource_group.state.location
  tags                = merge(local.tags, { purpose = "github-actions-infra" })

  depends_on = [azurerm_resource_provider_registration.managed_identity]
}

resource "azurerm_federated_identity_credential" "github_actions_infra" {
  name                      = "github-infra-main"
  user_assigned_identity_id = azurerm_user_assigned_identity.github_actions_infra.id
  issuer                    = "https://token.actions.githubusercontent.com"
  audience                  = ["api://AzureADTokenExchange"]
  subject                   = "repo:${local.github_repository}:ref:refs/heads/main"
}
