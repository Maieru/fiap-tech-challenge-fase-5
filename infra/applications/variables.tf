variable "image_tag" {
  description = "Tag de versão comum às quatro imagens já publicadas no ACR."
  type        = string
  nullable    = false

  validation {
    condition     = can(regex("^[a-zA-Z0-9_][a-zA-Z0-9_.-]{0,127}$", var.image_tag)) && lower(var.image_tag) != "latest"
    error_message = "Informe uma tag de versão explícita, como o SHA do commit."
  }
}

variable "database_passwords" {
  description = "Senhas dos usuários SQL fiap_auth e fiap_videos, criados antes do deploy."
  type = object({
    auth-service  = string
    video-service = string
  })
  sensitive = true
  nullable  = false

  validation {
    condition     = alltrue([for password in values(var.database_passwords) : try(length(trimspace(password)) > 0, false)])
    error_message = "Informe as duas senhas de aplicação."
  }
}

variable "jwt_signing_key" {
  description = "Chave aleatória de pelo menos 32 bytes codificada em Base64, compartilhada pelas duas APIs."
  type        = string
  sensitive   = true
  nullable    = false

  validation {
    condition     = length(var.jwt_signing_key) > 44 || (length(var.jwt_signing_key) == 44 && !endswith(var.jwt_signing_key, "=="))
    error_message = "A chave deve representar pelo menos 32 bytes."
  }

  validation {
    condition     = can(regex("^([A-Za-z0-9+/]{4})*([A-Za-z0-9+/]{2}==|[A-Za-z0-9+/]{3}=)?$", var.jwt_signing_key))
    error_message = "Use Base64 válido."
  }
}
