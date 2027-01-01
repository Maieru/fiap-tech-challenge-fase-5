variable "publisher_email" {
  description = "Endereço de contato administrativo do API Management."
  type        = string
  nullable    = false

  validation {
    condition     = can(regex("^[^@[:space:]]+@[^@[:space:]]+\\.[^@[:space:]]+$", var.publisher_email))
    error_message = "Informe um endereço de e-mail válido para o editor das APIs."
  }
}

# A deleted gateway reserves its name. Keep the suffix stable until destroy.
resource "terraform_data" "gateway" {}

resource "azurerm_api_management" "gateway" {
  name                = "apim-fiapx-dev-${substr(replace(terraform_data.gateway.id, "-", ""), 0, 12)}"
  location            = local.shared.resource_group.location
  resource_group_name = local.shared.resource_group.name
  publisher_name      = "FIAP X"
  publisher_email     = var.publisher_email
  sku_name            = "Developer_1"
  tags                = local.tags

  identity {
    type = "SystemAssigned"
  }

  lifecycle {
    precondition {
      condition     = local.valid_environment
      error_message = "Confira a assinatura, o workspace e o platform de dev antes de criar o gateway."
    }
  }
}

locals {
  routes = {
    auth   = "auth-service"
    videos = "video-service"
  }

  operations = {
    register       = { api = "auth", method = "POST", path = "/register" }
    login          = { api = "auth", method = "POST", path = "/login" }
    list-videos    = { api = "videos", method = "GET", path = "/" }
    upload-video   = { api = "videos", method = "POST", path = "/" }
    get-video      = { api = "videos", method = "GET", path = "/{videoId}" }
    video-details  = { api = "videos", method = "GET", path = "/{videoId}/details" }
    download-video = { api = "videos", method = "GET", path = "/{videoId}/download" }
    delete-video   = { api = "videos", method = "DELETE", path = "/{videoId}" }
  }
}

resource "azurerm_api_management_api" "service" {
  for_each = local.routes

  name                  = each.value
  resource_group_name   = local.shared.resource_group.name
  api_management_name   = azurerm_api_management.gateway.name
  revision              = "1"
  display_name          = each.value
  path                  = each.key
  protocols             = ["https"]
  subscription_required = false
  service_url           = "https://${one(azurerm_container_app.service[each.value].ingress).fqdn}/${each.key}"
}

resource "azurerm_api_management_api_operation" "route" {
  for_each = local.operations

  resource_group_name = local.shared.resource_group.name
  api_management_name = azurerm_api_management.gateway.name
  api_name            = azurerm_api_management_api.service[each.value.api].name
  operation_id        = each.key
  display_name        = each.key
  method              = each.value.method
  url_template        = each.value.path

  dynamic "template_parameter" {
    for_each = strcontains(each.value.path, "{videoId}") ? ["videoId"] : []
    content {
      name     = template_parameter.value
      type     = "string"
      required = true
    }
  }
}

resource "azurerm_api_management_api_policy" "stream" {
  for_each = azurerm_api_management_api.service

  resource_group_name = local.shared.resource_group.name
  api_management_name = azurerm_api_management.gateway.name
  api_name            = each.value.name
  xml_content         = <<-XML
    <policies>
      <inbound><base /></inbound>
      <backend>
        <forward-request timeout="230" buffer-request-body="false" buffer-response="false" />
      </backend>
      <outbound><base /></outbound>
      <on-error><base /></on-error>
    </policies>
  XML
}

output "api_url" {
  description = "URL HTTPS do gateway das APIs."
  value       = azurerm_api_management.gateway.gateway_url
}
