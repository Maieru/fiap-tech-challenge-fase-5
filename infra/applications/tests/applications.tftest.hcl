mock_provider "azurerm" {
  mock_data "azurerm_client_config" {
    defaults = { subscription_id = "22222222-2222-2222-2222-222222222222" }
  }
}

override_data {
  target = data.terraform_remote_state.stage["shared"]
  values = {
    outputs = {
      resource_group               = { name = "rg-fiapx-dev", location = "brazilsouth" }
      container_app_environment_id = "/subscriptions/22222222-2222-2222-2222-222222222222/resourceGroups/rg-fiapx-dev/providers/Microsoft.App/managedEnvironments/cae-fiapx-dev"
      registry                     = { login_server = "fiapx.azurecr.io" }
      services = {
        auth-service = {
          identity_id = "/subscriptions/22222222-2222-2222-2222-222222222222/resourceGroups/rg-fiapx-dev/providers/Microsoft.ManagedIdentity/userAssignedIdentities/id-auth-service"
          repository  = "fiapx.azurecr.io/auth-service"
          environment = { AZURE_CLIENT_ID = "33333333-3333-3333-3333-333333333333" }
        }
        video-service = {
          identity_id = "/subscriptions/22222222-2222-2222-2222-222222222222/resourceGroups/rg-fiapx-dev/providers/Microsoft.ManagedIdentity/userAssignedIdentities/id-video-service"
          repository  = "fiapx.azurecr.io/video-service"
          environment = { AZURE_CLIENT_ID = "33333333-3333-3333-3333-333333333333", Storage__Container = "fiap-videos", Storage__ServiceUrl = "https://example.blob.core.windows.net/" }
        }
        video-processor = {
          identity_id = "/subscriptions/22222222-2222-2222-2222-222222222222/resourceGroups/rg-fiapx-dev/providers/Microsoft.ManagedIdentity/userAssignedIdentities/id-video-processor"
          repository  = "fiapx.azurecr.io/video-processor"
          environment = { AZURE_CLIENT_ID = "33333333-3333-3333-3333-333333333333", Storage__Container = "fiap-videos", Storage__ServiceUrl = "https://example.blob.core.windows.net/" }
        }
        frontend = {
          identity_id = "/subscriptions/22222222-2222-2222-2222-222222222222/resourceGroups/rg-fiapx-dev/providers/Microsoft.ManagedIdentity/userAssignedIdentities/id-frontend"
          repository  = "fiapx.azurecr.io/frontend"
          environment = { AZURE_CLIENT_ID = "33333333-3333-3333-3333-333333333333" }
        }
      }
    }
  }
}

override_data {
  target = data.terraform_remote_state.stage["database"]
  values = {
    outputs = {
      databases = {
        auth-service  = { host = "example.postgres.database.azure.com", port = 5432, database = "auth_db", ssl_mode = "VerifyFull" }
        video-service = { host = "example.postgres.database.azure.com", port = 5432, database = "fiap_videos", ssl_mode = "VerifyFull" }
      }
    }
  }
}

override_data {
  target = data.terraform_remote_state.stage["messaging"]
  values = {
    outputs = {
      kafka = {
        namespace = "evhns-test"
        policies  = { video-service = "rules/video-service", video-processor = "rules/video-processor" }
      }
    }
  }
}

override_data {
  target = data.azurerm_eventhub_namespace_authorization_rule.service
  values = { primary_connection_string = "mock-connection" }
}

override_data {
  target = data.terraform_remote_state.stage["notifications"]
  values = {
    outputs = {
      video_service_environment = {
        Email__Provider = "Azure"
        Email__Endpoint = "https://example.communication.azure.com"
        Email__From     = "DoNotReply@example.azurecomm.net"
      }
    }
  }
}

override_data {
  target = data.terraform_remote_state.stage["observability"]
  values = { outputs = { otlp_host = "telemetry.internal.example.test" } }
}

variables {
  image_tag          = "test-123"
  publisher_email    = "test@example.com"
  database_passwords = { auth-service = uuid(), video-service = uuid() }
  jwt_signing_key    = base64encode(uuid())
}

run "gateway_and_services" {
  command = plan

  assert {
    condition = alltrue([for name, app in azurerm_container_app.service :
      contains([for e in one(one(app.template).container).env : e.name], name == "frontend" ? "OTLP_HOST" : "OTEL_EXPORTER_OTLP_ENDPOINT")
    ])
    error_message = "Todos os serviços e o proxy do frontend precisam do destino de telemetria."
  }

  assert {
    condition = (
      length(azurerm_container_app.service) == 4 &&
      length(azurerm_container_app.service["video-processor"].ingress) == 0 &&
      one(azurerm_container_app.service["video-processor"].template).min_replicas == 2 &&
      one(azurerm_container_app.service["video-service"].template).min_replicas >= 1 &&
      one(one(one(azurerm_container_app.service["video-processor"].template).container).args) == "--kafka"
    )
    error_message = "Os consumidores precisam executar sem tráfego e o processador deve iniciar em modo Kafka."
  }

  assert {
    condition = (
      length(azurerm_api_management_api_operation.route) == 8 &&
      azurerm_api_management.gateway.sku_name == "Developer_1" &&
      alltrue([for name in ["video-service", "auth-service"] :
        one(one(azurerm_container_app.service[name].ingress).ip_security_restriction).action == "Allow" &&
        !one(azurerm_container_app.service[name].ingress).allow_insecure_connections
      ]) &&
      one(azurerm_container_app.service["frontend"].ingress).external_enabled &&
      length(azurerm_container_app.service["frontend"].secret) == 0
    )
    error_message = "O gateway deve publicar as oito operações e restringir o acesso direto às APIs."
  }

  assert {
    condition = (
      alltrue([for name, app in azurerm_container_app.service :
        one(app.registry).identity == local.shared.services[name].identity_id &&
        one(one(app.template).container).image == "fiapx.azurecr.io/${name}:test-123"
      ]) &&
      alltrue([for item in one(one(azurerm_container_app.service["video-service"].template).container).env :
        item.secret_name == local.apps["video-service"].secrets[item.name] if contains(keys(local.apps["video-service"].secrets), item.name)
      ])
    )
    error_message = "As imagens devem usar a identidade correta e as credenciais devem ser referenciadas por nome."
  }
}

run "reject_latest" {
  command = plan
  variables { image_tag = "latest" }
  expect_failures = [var.image_tag]
}

run "reject_short_key" {
  command = plan
  variables { jwt_signing_key = base64encode("invalid") }
  expect_failures = [var.jwt_signing_key]
}
