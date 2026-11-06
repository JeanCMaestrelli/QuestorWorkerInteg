# Controle da integração

O Worker utiliza somente o banco para controlar importações e exclusões.
Não existe seleção entre modo Banco e Arquivo. O Serilog continua em arquivos.
Nenhum arquivo de controle é gerado no funcionamento normal.

## Tabelas

| Tabela | Conteúdo |
| --- | --- |
| APP_Q_Integracao_Lote | Empresa, operação, situação, datas, quantidades e validações |
| APP_Q_Integracao_Item | LoteId, HASH_CHAVE, NumeroLinha, filial, número do lançamento, chave Questor, situação e erro |
| APP_Q_Integracao_Tentativa | LoteId, etapa, requisição, resposta, HTTP e datas |

Os IDs são BIGINT AUTO_INCREMENT. Não há ContextoJson, OrigemJson, IdLegado ou SHA256.
A camada EF protege a identificação dos itens e a requisição já registrada.
Os parsers e repositórios utilizam os itens e a requisição do lote, sem recriar
o envio com os dados atuais da origem.

## Execução e retomada

1. Obtém o bloqueio MySQL da empresa e recupera contingências existentes.
2. Procura uma operação pendente antes de preparar outra.
3. Registra lote, itens e tentativa no banco.
4. Revalida a origem e confirma ENVIANDO no banco antes de chamar o Questor.
5. Salva o retorno antes de atualizar os indicadores da origem.
6. Registra o resultado ou mantém a pendência para conferência.

Tentativa PREPARADO ainda sem envio pode prosseguir. Com retorno salvo, a retomada
reaplica apenas o processamento local. ENVIANDO sem retorno confirmado bloqueia
o reenvio até conferência no Questor. Não executar versões diferentes do Worker
simultaneamente nem limpar tentativas incertas para liberar um novo envio.

## Outbox de erros e contingência

`ControleIntegracao:DiretorioContingencia` define a saída, por padrão
`outbox/contingencia`, relativa à pasta do executável.

- `erro_*.json`: falha de consulta ou preparação, falha no banco sem resposta ou
  falha de transporte com resultado incerto. É diagnóstico; não executa operações.
- `contingencia_*.json`: resposta do Questor que precisa ser preservada por falha
  na gravação do banco. Contém ID do lote, ID da tentativa e retorno completo.

Uma falha antes do envio encerra a execução sem chamar a API. O próximo agendamento
pode tentar consultar novamente. Falhas com resultado incerto preservam a tentativa
pendente e bloqueiam um novo envio.

Na recuperação da contingência, confere lote e tentativa, grava a resposta no banco
e só então remove o arquivo. Não faz POST para recuperar um retorno. Temporários
incompletos de contingência bloqueiam o fluxo; arquivos de diagnóstico não são
interpretados como retornos e não provocam reenvios.

Se também houver falha ao gravar em disco, o Serilog recebe o erro. Sem retorno
confirmado, a tentativa enviada permanece bloqueada no banco para conferência.
Recusas de negócio confirmadas pelo Questor ficam registradas no banco e no log,
sem criar um arquivo de erro para cada lançamento.

## Operação

Agendas, limites e ativação da exclusão continuam no appsettings. Os arquivos NLI
continuam necessários como recursos da aplicação. Arquivos históricos da versão
anterior foram preservados e não são mais usados como controle automático.

Nenhuma tabela de origem contábil é limpa por este fluxo. A limpeza dos dados de
teste das três tabelas de controle ocorreu somente na migration autorizada
SimplificarControlePorLote. A política de retenção do novo histórico deve ser
definida antes de aplicar expurgos.
