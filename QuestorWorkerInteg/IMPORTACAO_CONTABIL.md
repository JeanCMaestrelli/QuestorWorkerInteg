# Importação de lançamentos pelo Worker

`JobLancamentoContabil` chama `IntegracaoBancoService.ImportarAsync`.
O job executa ao iniciar o Worker e depois conforme
`Schedulers:TriggerLancamentosContabeis`.

`LancamentoContabilLayoutService.PrepararLoteAsync` prepara o JSON em memória,
utilizando os arquivos C_LctoCtb.nli e XX_LctoGer.nli da pasta NLI.
O limite é `LancamentosContabeis:LimiteLancamentosPorExecucao`; zero remove o limite.

## Origem e retorno

- Seleciona EXC_TEKNISA = 0 e INT_QUESTOR = 0. A consulta atual também possui o
  corte de teste DT_LANC_CONT >= 30/12/2026, mantido nesta simplificação.
- Cada registro de origem gera uma linha C; os rateios geram linhas XX seguintes.
- ID_TIPO_LANC D preenche débito; C preenche crédito. O lado oposto fica vazio.
- O item preserva LoteId, NumeroLinha, HASH_CHAVE, filial e número Teknisa.
- A tentativa preserva requisição e resposta. A numeração inclui linhas C e XX.
- Um retorno aceito atualiza ID_QUESTOR, INT_QUESTOR e DT_INT_QUESTOR exclusivamente
  na origem correspondente. Uma chave diferente não sobrescreve a existente.

A resposta é salva antes da atualização local. Retomar uma resposta já recebida
não envia o JSON novamente. Uma tentativa enviada sem resultado confirmado exige
conferência; o sistema não presume que o Questor deixou de importar.

Falhas ao consultar ou preparar geram um diagnóstico na outbox e encerram a execução.
Recusas explícitas encerram o lote com erro e deixam a origem não integrada para a
próxima execução. O primeiro registro recusado pode voltar a ocupar o limite do lote.

## Pontos para depuração

1. IntegracaoBancoService.ObterRespostaAsync: antes da confirmação de envio.
2. ApiMethods.EnviarOperacaoControladaAsync: requisição e autenticação.
3. QuestorImportacaoRetornoParser.Processar: associação das linhas retornadas.
4. LancamentoContabilRepository.RegistrarRetornosAsync: atualização da origem.

Consultar [controle e contingência](CONTROLE_INTEGRACAO.md) para retomada e arquivos de erro.
