# Exclusão de lançamentos no Questor

O job de exclusão utiliza o banco como controle, com agenda independente via NCrontab.

## Configuração

- `ExclusaoLancamentosContabeis:Ativo`: habilita a rotina.
- `ExclusaoLancamentosContabeis:ExecutarAoIniciar`: executa também na inicialização, se ativa.
- `ExclusaoLancamentosContabeis:LimiteLancamentosPorExecucao`: zero remove o limite.
- `Schedulers:TriggerExclusaoLancamentosContabeis`: expressão cron, no horário local do servidor.
- Empresa: `LancamentosContabeis:CodigoEmpresaQuestor`.
- Endpoint: `QuestorEndPoints:ExclusaoUrl`.

## Seleção e confirmação

Seleciona EXC_TEKNISA = 1, INT_QUESTOR = 1 e EXC_QUESTOR = 0.
Cada registro gera um lote e utiliza uma chave Questor exata:
PCHAVEINICIAL = PCHAVEFINAL = ID_QUESTOR, datas inicial e final iguais e origem QS.
A mesma chave associada a mais de um HASH_CHAVE é bloqueada para conferência.

1. Registra e envia a tentativa SOLICITACAO.
2. Confere MESSAGE_2D76, tipo mtConfirmation ou nmtConfirmation e opções SIM e NÃO.
3. Registra a tentativa CONFIRMACAO, repetindo os filtros e respondendo `Resposta = "0"`.
4. Confirma HTTP e a mensagem de exatamente um lançamento excluído.
5. Atualiza EXC_QUESTOR e DT_EXC_QUESTOR no HASH_CHAVE correspondente.

A data precisa coincidir com a efetivamente importada. A retomada utiliza a data
da primeira requisição salva. Zero exclusões não marca a origem como excluída.
Os rateios são excluídos pelo Questor junto ao lançamento, conforme a documentação.
ID_QUESTOR, INT_QUESTOR e DT_INT_QUESTOR são preservados para histórico.

## Retomada

Com a primeira resposta salva, pode prosseguir para a confirmação sem repetir a
solicitação. Com a resposta final salva, apenas reaplica a atualização local.
Sem resposta confirmada após iniciar uma chamada, bloqueia novos envios até conferência.
Após uma retomada, o job encerra a rodada; os próximos registros ficam para a seguinte.
A rotina para no primeiro erro, mantendo o tratamento operacional existente.

Consultar [controle e contingência](CONTROLE_INTEGRACAO.md) para arquivos de erro e falhas no banco.
