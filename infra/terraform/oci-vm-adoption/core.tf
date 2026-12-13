resource "oci_core_instance" "export_app-gradus-flow_1" {
  agent_config {
    are_all_plugins_disabled = "false"
    is_management_disabled   = "false"
    is_monitoring_disabled   = "false"
  }
  #async = <<Optional value not found in discovery>>
  availability_config {
    #is_live_migration_preferred = <<Optional value not found in discovery>>
    recovery_action = "RESTORE_INSTANCE"
  }
  availability_domain = var.availability_domain--NnsZ-SA-SAOPAULO-1-AD-1
  #capacity_reservation_id = <<Optional value not found in discovery>>
  #cluster_placement_group_id = <<Optional value not found in discovery>>
  compartment_id = var.compartment_ocid
  #compute_cluster_id = <<Optional value not found in discovery>>
  create_vnic_details {
    #assign_ipv6ip = <<Optional value not found in discovery>>
    #assign_private_dns_record = <<Optional value not found in discovery>>
    assign_public_ip = "true"
    defined_tags = {
      "Oracle-Tags.CreatedBy" = "gradusflow/mvms4@discente.ifpe.edu.br"
      "Oracle-Tags.CreatedOn" = "2026-11-15T20:46:01.029Z"
    }
    display_name = "app-gradus-flow"
    freeform_tags = {
    }
    hostname_label = "app-gradus-flow"
    nsg_ids = [
    ]
    private_ip = "10.0.0.197"
    #private_ip_id = <<Optional value not found in discovery>>
    security_attributes = {
    }
    skip_source_dest_check = "false"
    #subnet_cidr = <<Optional value not found in discovery>>
    subnet_id = var.adopt_subnet_ocid
    #vlan_id = <<Optional value not found in discovery>>
  }
  #dedicated_vm_host_id = <<Optional value not found in discovery>>
  defined_tags = {
    "Oracle-Tags.CreatedBy" = "gradusflow/mvms4@discente.ifpe.edu.br"
    "Oracle-Tags.CreatedOn" = "2026-11-15T20:46:00.936Z"
  }
  display_name = "app-gradus-flow"
  extended_metadata = {
  }
  fault_domain = var.fault_domain--FAULT-DOMAIN-2
  freeform_tags = {
  }
  #instance_configuration_id = <<Optional value not found in discovery>>
  instance_options {
    are_legacy_imds_endpoints_disabled = "true"
  }
  #ipxe_script = <<Optional value not found in discovery>>
  #is_ai_enterprise_enabled = <<Optional value not found in discovery>>
  #is_pv_encryption_in_transit_enabled = <<Optional value not found in discovery>>
  launch_options {
    boot_volume_type                    = "PARAVIRTUALIZED"
    firmware                            = "UEFI_64"
    is_consistent_volume_naming_enabled = "true"
    #is_encryption_in_transit_enabled = <<Optional value not found in discovery>>
    is_pv_encryption_in_transit_enabled = "true"
    network_type                        = "PARAVIRTUALIZED"
    remote_data_volume_type             = "PARAVIRTUALIZED"
  }
  #launch_volume_attachments = <<Optional value not found in discovery>>
  metadata = {
    "ssh_authorized_keys" = "ssh-rsa AAAAB3NzaC1yc2EAAAADAQABAAABAQDLuRGV+RqhyMOybS/RzF5xVoTGzQlxIlAYPuaDk9BBtWxvdotsJPGtJfdZPu8HPMrPq0/xPjw/HvV4WEXPHsoASNnv4IT0nid6Th8PBn6v/4fDEhmZmpKDHAqQyEbfm0Dl3m/SZ1PBkye6391/vcspjYb0l7cfiGK3vrQ2113DjEHFl1hkXejJ+UkLAjmWQy4nu88bgUiq+ey4a6NstkBlMjq9Pw89ZRZBk6DUSR7kTWUqd9nbLndc7YEj5GnKPwLtqIlU3pzN3BkVPzCx5vTVNLUn7CvQopZ/NVJjQqKOAT5m4VGMUDOsnuHy6CX6eFkU0WZWg9EuCpfAdHDlE4Mn ssh-key-2026-11-15"
  }
  #preserve_boot_volume = <<Optional value not found in discovery>>
  #preserve_data_volumes_created_at_launch = <<Optional value not found in discovery>>
  security_attributes = {
  }
  shape = "VM.Standard.E3.Flex"
  shape_config {
    baseline_ocpu_utilization = ""
    #local_volume_size_in_gbs = <<Optional value not found in discovery>>
    memory_in_gbs       = "8"
    nvmes               = "0"
    ocpus               = "2"
    resource_management = ""
    vcpus               = "4"
  }
  source_details {
    #boot_volume_size_in_gbs = <<Optional value not found in discovery>>
    boot_volume_vpus_per_gb = "10"
    #instance_source_image_filter_details = <<Optional value not found in discovery>>
    #is_preserve_boot_volume_enabled = <<Optional value not found in discovery>>
    #kms_key_id = <<Optional value not found in discovery>>
    source_id   = var.oci_core_instance--source_details-source_id--export_app-gradus-flow_1
    source_type = "image"
  }
  state = "RUNNING"
  #update_operation_constraint = <<Optional value not found in discovery>>
}


