# OCI app-gradus-flow adoption configuration

This Terraform configuration describes the existing `app-gradus-flow` compute instance after its state import into OCI Resource Manager.

- Use it with the existing `adoption-app-gradus-flow` Resource Manager stack, whose state already contains the instance.
- It intentionally has no `import` block or instance OCID literal. Do not apply it as a new stack to provision a replacement VM.
- Keep the stack's existing variable values, including the adopted subnet OCID, in Resource Manager.
- Create a Plan first. Expected result after adoption: no changes.
- Do not store Terraform state files, OCI credentials, `.env` files, or private keys in this directory.
