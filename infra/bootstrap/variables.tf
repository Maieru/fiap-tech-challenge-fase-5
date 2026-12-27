variable "location" {
  description = "Região permitida pela assinatura para o armazenamento do estado."
  type        = string
  default     = "brazilsouth"
  nullable    = false

  validation {
    condition     = can(regex("^[a-z][a-z0-9]+$", var.location))
    error_message = "Use o identificador de região do Azure, como brazilsouth."
  }
}

variable "register_storage_provider" {
  description = "Gerencia o registro de Microsoft.Storage nesta assinatura. Desative antes do primeiro plano se já estiver registrado."
  type        = bool
  default     = true
  nullable    = false
}

variable "register_managed_identity_provider" {
  description = "Gerencia o registro de Microsoft.ManagedIdentity nesta assinatura. Desative antes da primeira aplicação do OIDC se já estiver registrado externamente."
  type        = bool
  default     = true
  nullable    = false
}

variable "externally_registered_shared_providers" {
  description = "Provedores do shared que já têm registro gerenciado fora deste bootstrap."
  type        = set(string)
  default     = []
  nullable    = false
}

variable "state_principal_id" {
  description = "Object ID do principal do Entra ID que acessará o estado. Por padrão usa a identidade autenticada."
  type        = string
  default     = null

  validation {
    condition     = var.state_principal_id == null || can(regex("(?i)^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$", var.state_principal_id))
    error_message = "Use o Object ID do principal, em formato UUID."
  }
}
