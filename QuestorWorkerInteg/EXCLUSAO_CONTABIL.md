# Exclusão de lançamentos no Questor

## Ativação e agendamento

A rotina foi entregue desativada. O Worker não efetua chamadas de exclusão enquanto
`ExclusaoLancamentosContabeis:Ativo` estiver em `false`.

- `Schedulers:TriggerExclusaoLancamentosContabeis`: `0 4 * * *`, diariamente às 04h no horário local do servidor.
- `ExclusaoLancamentosContabeis:ExecutarAoIniciar`: `false`. Com `true`, executa também ao iniciar, desde que a rotina esteja ativa.
- `ExclusaoLancamentosContabeis:LimiteLancamentosPorExecucao`: `1`. Zero remove o limite.
- `ExclusaoLancamentosContabeis:DiretorioSaida`: `outbox/exclusoes`, relativo à pasta do executável.
- Empresa: `LancamentosContabeis:CodigoEmpresaQuestor`, a mesma da importação.
- Endpoint: `QuestorEndPoints:ExclusaoUrl`, no servidor Questor já configurado.

Para depurar, ativar a rotina e, se desejado, habilitar `ExecutarAoIniciar`.
Rodar o Worker também continua acionando a importação conforme seu comportamento atual.
Não é necessário alterar o banco nem gerar migration.

## Seleção e atualização

Seleciona `APP_T_Lancamento_Contabil` com `EXC_TEKNISA = 1`, `INT_QUESTOR = 1`
e `EXC_QUESTOR = 0`, ordenando pela data de exclusão na origem e pelo `HASH_CHAVE`.
Indicadores nulos não atendem a esse filtro.

Antes de cada chamada, valida `HASH_CHAVE`, `ID_QUESTOR` numérico positivo,
data e empresa. Reconfere os indicadores e a identidade da origem.
Se a mesma chave Questor estiver associada a outro HASH_CHAVE, bloqueia a exclusão
para conferência, inclusive nos testes históricos que agruparam débitos e créditos.

Cada requisição usa uma chave exata: `PCHAVEINICIAL = PCHAVEFINAL = ID_QUESTOR`.
Usa `PDATAINICIAL = PDATAFINAL = DT_LANC_CONT`, empresa configurada e
`PORIGEMLCTO = "QS"`. Não gera faixas de chaves entre registros distintos.

**A data precisa coincidir com a efetivamente importada.** Testes manuais com data
alterada, como 31/12/2026, não devem ser tratados como se tivessem usado a data
original. Zero exclusões não marca o registro local como excluído; exige conferência.

Depois de um retorno HTTP de sucesso com a mensagem de limpeza concluída e
exatamente um lançamento excluído, o repositório atualiza exclusivamente a origem:

- `EXC_QUESTOR = 1`;
- `DT_EXC_QUESTOR = data/hora local`.

`ID_QUESTOR`, `INT_QUESTOR`, `DT_INT_QUESTOR` e os dados contábeis são preservados.
A gravação é transacional e reapresentar o mesmo retorno preserva uma exclusão
já registrada. Os rateios são excluídos pelo próprio Questor junto ao lançamento,
conforme o contrato documentado.

## Duas chamadas e autenticação

1. Envia os filtros exatos e preserva o retorno da solicitação.
2. Se houver o diálogo `MESSAGE_2D76`, do tipo `mtConfirmation` (documentação)
   ou `nmtConfirmation` (retorno observado no ambiente),
   com opções `SIM` e `NÃO`, repete os filtros e o diálogo com `Resposta = "0"`.
3. Salva a resposta final antes da atualização local.

Diálogos diferentes ou repetidos não são confirmados automaticamente. HTTP 200
sozinho não representa sucesso. A análise procura a quantidade efetivamente excluída
no `MsgLista.Items` retornado pelo Questor.

Reutiliza a sessão e a autenticação existentes. Uma rejeição confirmada por sessão
expirada permite renovar o login e repetir a chamada uma única vez.
Timeout e retorno desconhecido não provocam repetição automática.

## Arquivos e retomada

Os arquivos `*_solicitacao_body.json`, `*_solicitacao_response.json`,
`*_confirmacao_body.json` e `*_confirmacao_response.json` permitem acompanhar as etapas.
Os responses são JSON indentado: um envelope com HTTP, indicador de sessão e
`Conteudo` contendo a resposta estruturada ou o texto original quando não for JSON.

`exclusao_pendente.json` mantém a origem, a etapa e o arquivo de retorno esperado.

- Retorno salvo com um excluído: retoma apenas a atualização no banco.
- Primeira resposta com diálogo salvo: pode prosseguir para a confirmação, sem repetir a solicitação.
- Etapa preparada e ainda não iniciada: pode enviar após revalidar a origem.
- Etapa iniciada sem retorno: bloqueia novas exclusões até conferência no Questor.
- Retorno desconhecido, diálogo inesperado ou quantidade maior que um: mantém a pendência e bloqueia o fluxo.
- Zero excluídos ou rejeição confirmada por sessão expirada: arquiva a tentativa sem marcar a origem.
- Erro de validação local antes da primeira chamada: arquiva como cancelado antes do envio.

O encerramento da tentativa move o marcador para `*_estado.json`.
A execução interrompe no primeiro erro. Após uma retomada, o job termina;
os próximos registros são tratados na próxima execução.

Não remover o marcador para contornar um resultado incerto. Conferir as respostas
e o registro no Questor antes de liberar uma nova tentativa.

## Concorrência e encerramento

O semáforo compartilhado com a importação serializa envio, retomada e exclusão
na mesma instância de `ApiMethods`. O arquivo `exclusao.lock` mantém acesso exclusivo
entre processos que usam a mesma outbox, incluindo a retomada. Sua presença em disco
é normal: a trava depende do handle aberto e é liberada quando a operação termina.

O agendador não sobrepõe execuções. Na parada do Worker, os dois agendadores
interrompem novos disparos e aguardam suas tarefas, respeitando o prazo de parada do serviço.

## Organização

- `JobExclusaoLancamentoContabil`: seleção e fluxo da tarefa.
- `SchedulerExclusaoLancamentosContabeis`: agenda independente via NCrontab.
- `ApiMethods.ExclusaoLancamentosContabeis`: sessão, chamadas, arquivos e retomada.
- `QuestorExclusaoRetornoParser`: validação do diálogo e confirmação da quantidade excluída.
- `ExclusaoLancamentoContabilRepository`: consulta e atualização da origem via EF.

A implementação não executa consultas ou exclusões na API por si só durante a compilação.
