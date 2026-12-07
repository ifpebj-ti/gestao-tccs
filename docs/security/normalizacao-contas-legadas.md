# Regularização de e-mails legados antes dos índices de segurança

A migração `20261201120000_AddUniqueUserEmailIndex` verifica os dados antes de criar os índices únicos de e-mail. Ela mantém um bloqueio exclusivo na tabela `Users` durante essa operação, normaliza caixa e espaços nas extremidades quando não há conflitos e aborta a transação se encontrar e-mails vazios ou duplicados após a normalização. O erro informa apenas as quantidades; não inclui endereços nem outros dados de contas. Nenhuma conta é apagada, combinada ou recebe um endereço substituto automaticamente.

## Quando a migração parar

1. Faça e valide um backup do banco antes de alterar registros.
2. Em uma sessão administrativa restrita, identifique os grupos por e-mail normalizado e os usuários sem e-mail válido. Não copie endereços ou dados pessoais para logs, comentários de PR ou tickets.
3. Para cada grupo, confirme com os responsáveis qual conta deve manter cada endereço. Atualize as demais contas somente com endereços alternativos verificados. Não combine contas, troque papéis ou desative usuários automaticamente.
4. Confira novamente que não há grupos duplicados (ignorando caixa e espaços) nem e-mails vazios.
5. Reexecute a migração. Ela normalizará os valores restantes e criará os índices.

Exemplo de consulta para localizar grupos sem exibir os endereços no resultado:

```sql
SELECT array_agg("Id" ORDER BY "Id") AS user_ids, COUNT(*) AS account_count
FROM "Users"
GROUP BY LOWER(BTRIM("Email"))
HAVING COUNT(*) > 1;

SELECT "Id"
FROM "Users"
WHERE "Email" IS NULL OR BTRIM("Email") = ''
ORDER BY "Id";
```

Execute as consultas somente em uma sessão autorizada de operação de banco de dados. Os IDs resultantes servem para a revisão interna; não os publique em logs ou canais de suporte.
