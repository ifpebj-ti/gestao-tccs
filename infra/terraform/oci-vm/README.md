# Terraform para uma VM OCI

Esta configuração descreve uma **VM nova**, sua VCN, subnet pública, Internet Gateway, rota e regras de rede. Ela demonstra o provisionamento reproduzível da infraestrutura de aplicação e não altera a VM que já está em uso.

## Rede e exposição

- SSH (22/TCP) é permitido somente a partir de `ssh_source_cidr`; informe um CIDR administrativo restrito, de preferência `/32`.
- HTTP e HTTPS (80/443) são acessíveis publicamente.
- PostgreSQL, portas de containers e endpoints internos não são publicados na internet.
- A VCN usa CIDRs privados configuráveis. Confirme que não sobrepõem redes existentes antes de planejar.
- `prevent_destroy` protege a instância contra destruição acidental pelo Terraform.

O módulo não instala Docker, Nginx ou a aplicação. O escopo e a adoção segura estão descritos em [Provisionamento OCI com Terraform](../../../docs/infra/terraform-oci-vm.md). O IP emitido é dinâmico; o módulo não altera registros DNS.

## Requisitos e autenticação

- Terraform CLI `>= 1.9.0`.
- Uma configuração OCI CLI já autenticada e um perfil com permissões para criar VCN, subnet, regras de segurança e instância no compartment escolhido.
- Um OCID de imagem compatível com a arquitetura do shape e uma chave **pública** OpenSSH.

O provider usa o perfil local indicado por `oci_profile` (por padrão `DEFAULT`) e a região configurada. A autenticação fica no perfil do OCI CLI ou no mecanismo de credenciais do operador, nunca neste repositório. A chave privada não é variável do Terraform.

## Preparar e validar

Na pasta `infra/terraform/oci-vm`:

```powershell
Copy-Item terraform.tfvars.example terraform.tfvars
# Edite terraform.tfvars localmente e substitua todos os exemplos por valores válidos.
terraform init
terraform fmt -check
terraform validate
terraform plan -out=oci-vm.tfplan
```

Revise o plano antes de qualquer aprovação. A primeira execução deve mostrar recursos novos; não execute `terraform apply` como forma de adotar a produção. Aplicar este plano criaria uma VM e rede adicionais e pode gerar cobrança.

## Estado e proteção de dados

O estado Terraform pode conter dados sensíveis de infraestrutura. `terraform.tfstate`, arquivos `.tfvars` e planos estão ignorados pelo Git. Não os envie em commits, issues, PRs, artefatos públicos ou capturas. Para trabalho em equipe, configure backend remoto OCI Object Storage com controle de acesso, criptografia, versionamento e política de backup antes de aplicar recursos compartilhados. Não commite credenciais OCI.

## Relação com a VM existente

Este código **não é ainda um estado Terraform da VM atual**. A configuração cria uma VCN e uma VM novas; importar somente o OCID da instância seria insuficiente e pode produzir um plano que tenta alterar recursos existentes. Para adotar a infraestrutura atual sem recriá-la:

1. Faça inventário não destrutivo da instância, imagem, shape, VNIC, subnet, VCN, Internet Gateway, rotas e security lists.
2. Prepare a configuração Terraform com os valores reais e mantenha state remoto protegido.
3. Importe cada recurso existente para o endereço Terraform correspondente.
4. Rode `terraform plan` até não haver alterações inesperadas, destruição ou substituição. Não aplique enquanto o plano não for revisado por outra pessoa.
5. Só então declare a VM como gerenciada pelo Terraform. Nenhuma migração de aplicação ou DNS faz parte desta adoção.

Não execute descoberta ou importação apontando para produção sem uma janela de revisão e sem confirmar o compartment e a conta corretos.

## Referências

- [Autenticação do provider Terraform OCI](https://docs.oracle.com/en-us/iaas/Content/dev/terraform/configuring.htm)
- [Recurso `oci_core_instance`](https://registry.terraform.io/providers/oracle/oci/latest/docs/resources/core_instance.html)
- [Recurso `oci_core_vcn`](https://registry.terraform.io/providers/oracle/oci/latest/docs/resources/core_vcn)
