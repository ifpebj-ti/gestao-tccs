# Terraform da VM na OCI

O projeto mantém duas configurações distintas em `infra/terraform`:

- `oci-vm`: módulo de exemplo para provisionar uma VM nova, com VCN e subnet próprias. Não foi aplicado à produção.
- `oci-vm-adoption`: configuração da instância existente `app-gradus-flow`, gerenciada pelo stack do OCI Resource Manager `adoption-app-gradus-flow`.

## Estado atual da VM existente

Em 13/12/2026, a instância existente foi importada no estado do Terraform pelo OCI Resource Manager. O Apply de importação registrou um recurso, sem criar, alterar ou destruir infraestrutura. Em seguida, o Plan retornou `No changes. Your infrastructure matches the configuration.`

A configuração versionada em `infra/terraform/oci-vm-adoption` é a versão pós-importação: não contém bloco `import`, OCID literal da instância nem arquivo de estado. Use-a somente para atualizar o stack existente, cujo estado já contém a instância. Não crie um stack novo com essa configuração: sem o estado importado, um Apply poderia provisionar uma nova VM.

O stack gerencia a instância de computação. VCN, subnet, tabelas de rota, listas de segurança, Nginx, containers, banco de dados, DNS e observabilidade não fazem parte desse estado e continuam fora do escopo desta adoção.

## Procedimento de validação

1. Em **Developer Services → Resource Manager → Stacks**, abra `adoption-app-gradus-flow`.
2. Para atualizar a configuração, envie o conteúdo de `infra/terraform/oci-vm-adoption` como ZIP, mantenha as variáveis da stack e salve sem executar Apply.
3. Execute **Plan** e confira `No changes` ou um resumo sem operações de criação, alteração ou destruição.
4. O Apply de importação já foi concluído. Não é necessário repeti-lo enquanto o recurso continuar no estado da stack.

O arquivo `resource-manager-config.zip`, quando gerado para upload, é derivado dos arquivos Terraform da pasta. Não versionamos arquivos de estado, credenciais OCI, `.env` nem chaves privadas.

## Autenticação e provider

O stack usa o provider OCI `oracle/oci` fixado na versão `9.15.0` e a autenticação disponível no ambiente do Resource Manager. Não é necessário inserir credenciais no código. Para execução local, configure autenticação OCI de forma segura antes de rodar comandos que consultem a tenancy; nunca inclua credenciais no repositório.

## Provisionamento de uma VM nova

O módulo `infra/terraform/oci-vm` descreve recursos novos e é independente da adoção da instância atual. Um Plan desse módulo pode propor novas VMs e recursos de rede. Não o aplique na tenancy de produção como forma de importar ou atualizar a VM existente.

## Referências

- [Terraform OCI VM adoption](../../infra/terraform/oci-vm-adoption/README.md)
- [Terraform OCI VM provisioning](../../infra/terraform/oci-vm/README.md)
- [OCI Resource Manager: adicionar recursos existentes](https://docs.oracle.com/en-us/iaas/Content/ResourceManager/Tasks/to_add_resources_stack.htm)
- [OCI Terraform provider](https://docs.oracle.com/en-us/iaas/tools/terraform-provider-oci/latest/)
