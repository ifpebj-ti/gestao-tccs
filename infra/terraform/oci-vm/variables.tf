variable "oci_profile" {
  description = "Nome do perfil já configurado no OCI CLI. A autenticação permanece fora do repositório."
  type        = string
  default     = "DEFAULT"
}

variable "region" {
  description = "Região OCI onde a rede e a instância serão criadas."
  type        = string
}

variable "compartment_ocid" {
  description = "OCID do compartment de destino."
  type        = string
}

variable "availability_domain" {
  description = "Availability Domain válido para a região e o compartment."
  type        = string
}

variable "image_ocid" {
  description = "OCID de uma imagem compatível com a arquitetura e o shape escolhidos."
  type        = string
}

variable "shape" {
  description = "Shape OCI da instância. Para shapes flexíveis, informe também shape_config."
  type        = string

  validation {
    condition     = endswith(var.shape, ".Flex") == (var.shape_config != null)
    error_message = "Informe shape_config para shapes Flex e deixe-o nulo para shapes fixos."
  }
}

variable "shape_config" {
  description = "Configuração opcional para shapes flexíveis. OCPUs e memória em GiB."
  type = object({
    ocpus         = number
    memory_in_gbs = number
  })
  default = null

  validation {
    condition = var.shape_config == null || (
      var.shape_config.ocpus > 0 && var.shape_config.memory_in_gbs > 0
    )
    error_message = "O shape_config deve informar OCPUs e memória maiores que zero."
  }
}

variable "boot_volume_size_in_gbs" {
  description = "Tamanho do volume de boot em GiB; deve respeitar o mínimo exigido pela imagem."
  type        = number
  default     = 50

  validation {
    condition     = var.boot_volume_size_in_gbs >= 50
    error_message = "O volume de boot precisa ter pelo menos 50 GiB; confira também o mínimo exigido pela imagem OCI."
  }
}

variable "vcn_cidr" {
  description = "CIDR privado da VCN nova; confira que não sobrepõe redes existentes."
  type        = string
  default     = "10.240.0.0/16"

  validation {
    condition     = can(cidrnetmask(var.vcn_cidr))
    error_message = "Informe um CIDR IPv4 válido para a VCN."
  }
}

variable "subnet_cidr" {
  description = "CIDR IPv4 da subnet pública, contido no CIDR da VCN."
  type        = string
  default     = "10.240.1.0/24"

  validation {
    condition     = can(cidrnetmask(var.subnet_cidr))
    error_message = "Informe um CIDR IPv4 válido para a subnet."
  }
}

variable "ssh_source_cidr" {
  description = "CIDR público autorizado a conectar por SSH. Use o IP administrativo atual com /32 quando possível."
  type        = string

  validation {
    condition = can(cidrnetmask(var.ssh_source_cidr)) && try(
      tonumber(split("/", var.ssh_source_cidr)[1]) >= 24,
      false
    )
    error_message = "Informe um CIDR IPv4 restrito a no máximo 256 endereços; prefira o IP administrativo com /32."
  }
}

variable "ssh_public_key" {
  description = "Chave pública SSH que será instalada na instância. Nunca informe uma chave privada."
  type        = string

  validation {
    condition     = can(regex("^ssh-(ed25519|rsa) [A-Za-z0-9+/=]+", trimspace(var.ssh_public_key)))
    error_message = "Informe uma chave pública SSH no formato OpenSSH (ssh-ed25519 ou ssh-rsa)."
  }
}
