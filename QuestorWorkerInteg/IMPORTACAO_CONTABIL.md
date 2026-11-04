# Importação de lançamentos pelo worker

O agendamento de lançamentos executa ao iniciar o worker e depois conforme `Schedulers:TriggerLancamentosContabeis`. `JobLancamentoContabil.ExecuteAsync` prepara e envia o body usando `ApiMethods.ImportarLancamentosContabeisAsync`.

## Primeiro debug

`LancamentosContabeis:LimiteLancamentosPorExecucao` está em **1**: um registro Teknisa por execução, com todos os seus rateios. Zero remove o limite. A data enviada é a data real do registro de origem.

Pontos de parada úteis:

1. `JobLancamentoContabil.ExecuteAsync`, antes de `ImportarLancamentosContabeisAsync`: conferir o body gerado.
2. `ApiMethods.EnviarBodyImportacaoAsync`, antes de `SendAsync`: conferir a requisição final.
3. `ApiMethods.ProcessarEnvioSalvoAsync`: conferir o response antes de registrar a integração.
4. `LancamentoContabilRepository.RegistrarRetornosAsync`: conferir HASH_CHAVE, ID_QUESTOR e a atualização.

## Seleção e relação com a origem

- Seleciona somente `EXC_TEKNISA = 0` e `INT_QUESTOR = 0`.
- Cada registro gera uma linha C com um único HASH_CHAVE no arquivo de correlação.
- `ID_TIPO_LANC = D`: preenche a conta de débito; a conta de crédito fica vazia.
- `ID_TIPO_LANC = C`: preenche a conta de crédito; a conta de débito fica vazia.
- Esse formato com o lado oposto vazio será validado no teste real da API, conforme orientação do usuário.
- Os rateios XX seguem a linha C da origem, contando a numeração física do campo `dados`.
- A resposta aceita atualiza somente o registro identificado por aquele HASH_CHAVE: `ID_QUESTOR = chavelctoctb`, `INT_QUESTOR = 1`, `DT_INT_QUESTOR = data/hora local`.
- Respostas repetidas com a mesma chave preservam a data original de integração. Uma chave diferente nunca sobrescreve a existente.

## Arquivos e retomada

Os arquivos ficam em `LancamentosContabeis:DiretorioSaida`, relativo à pasta do executável quando o caminho não é absoluto. No debug, normalmente fica dentro de `bin/Debug/net8.0/outbox/lancamentos`.

Cada lote preserva body, dados, correlação, validação, response e estado do envio. `envio_pendente.json` identifica uma tentativa ainda não encerrada.

- O response é salvo antes da atualização no banco.
- Se a gravação no banco falhar, a próxima execução tenta registrar o response salvo, sem reenviar o JSON.
- Uma falha de transporte sem resposta, um resultado incompleto ou uma chave com erro em rateio mantém o envio pendente e bloqueia outro envio até conferência no Questor. A API pode criar duplicados se um POST já aceito for repetido.
- Somente rejeição por expiração confirmada da sessão permite autenticar e repetir o POST uma vez. Erros genéricos e HTML inesperado não provocam repetição.
- O cookie QuestorCloud recebido com caminho /home é aplicado explicitamente às requisições /api do mesmo servidor. Antes de um novo login, o cookie anterior é removido para evitar HTTP 400 em LoginModulo.
- JSON válido retornado com Content-Type text/html é interpretado pelo conteúdo, sem ser confundido com sessão expirada.
- Linhas explicitamente recusadas ficam pendentes no banco; linhas integralmente aceitas são marcadas. O log informa os erros e o caminho do response.

Nenhuma tabela ou migration adicional é necessária para o vínculo 1:1.
