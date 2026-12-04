# Atualização dos badges com branches protegidas

Relacionada à #871. A #748 registra o fluxo anterior, com um único badge.

O README mostra a cobertura de linhas e branches do backend para o commit publicado. Esses valores não substituem o gate de cobertura de sequências.

## Funcionamento

Após a publicação e a verificação das imagens, o script `scripts/badge-pull-request.cjs` usa o GitHub App da release para preparar uma alteração somente nas linhas `COVERAGE_LINES_BADGE` e `COVERAGE_BRANCHES_BADGE`. Os percentuais vêm dos contadores do relatório Cobertura do mesmo CI e são arredondados para baixo. O gate de 95% continua usando o OpenCover. A automação cria uma branch vinculada ao SHA e à execução e abre um PR para `main` com a opção `outros`. Não aprova, integra ou habilita auto-merge.

Se ambos os badges já contêm os percentuais medidos, não é necessário abrir outro PR. Se a `main` avançou antes da criação da branch, o script interrompe a atualização para não propor uma medição antiga sobre alterações posteriores. Nesse caso, revisar a situação e preparar uma atualização por PR, identificando o commit medido.

Uma reexecução reutiliza a branch e a PR abertas somente após conferir que a branch contém um único commit adicional e apenas a alteração esperada no README. Branch alterada ou PR fechada exige revisão manual; o script não força atualizações nem reabre PRs.

## Configuração do GitHub

O passo dos badges usa o token de instalação do GitHub App do Release Please, já restrito a este repositório. O App precisa poder escrever em Contents e Pull requests. Não é necessário habilitar a criação de PRs pelo token padrão do Actions nem adicionar exceções nas regras de proteção. O PR de badges passa pelas checagens e pela revisão normal.

## Validação após integrar

1. Publicar uma release pelo fluxo normal, respeitando os checks e as aprovações.
2. Conferir no resumo se o badge já corresponde à medição ou se foi aberta uma PR.
3. Quando houver PR, conferir versão, SHA e link da medição na descrição.
4. Confirmar que o diff altera somente as linhas dos badges no README.
5. Autorizar os workflows se solicitado e confirmar que o merge continua bloqueado até os requisitos serem atendidos.
6. Após revisão e checks, integrar e conferir o README.
7. Registrar as evidências na #871. Não iniciar outra release apenas por existir um PR de documentação dos badges.

A falha administrativa dessa etapa continua não bloqueante para a release já publicada, mas aparece no step e no resumo da execução. Em caso de falha, o badge pode permanecer com o valor anterior e precisa de acompanhamento. Não contornar a proteção com push direto ou bypass amplo.
