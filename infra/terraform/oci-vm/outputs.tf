output "instance_ocid" {
  description = "OCID da VM criada pelo módulo."
  value       = oci_core_instance.app.id
}

output "instance_public_ip" {
  description = "IPv4 público atribuído à VM. Atualize DNS somente após validar o serviço."
  value       = oci_core_instance.app.public_ip
}

output "vcn_ocid" {
  description = "OCID da VCN criada pelo módulo."
  value       = oci_core_vcn.app.id
}

output "subnet_ocid" {
  description = "OCID da subnet pública criada pelo módulo."
  value       = oci_core_subnet.public.id
}
