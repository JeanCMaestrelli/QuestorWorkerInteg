# Manual da integração contábil Teknisa e Questor

Versão 1.0 | 03 de novembro de 2026

## Integração contábil Teknisa e Questor

### Objetivo

A integração transfere lançamentos contábeis disponibilizados pelo Teknisa para o Questor, com tradução das contas contábeis, envio dos rateios aplicáveis e registro da chave de destino no banco de origem. O processamento é executado por uma aplicação em segundo plano, chamada Worker.

Este manual orienta as equipes financeira, contábil e de suporte sobre os critérios de seleção, as etapas do envio, os comprovantes gerados e a conduta em caso de falha. A importação foi confirmada pelo responsável pelo projeto em execução realizada no ambiente.

### Como o processo funciona

1. A aplicação inicia e realiza a autenticação no Questor.
2. Verifica se existe um envio anterior que precisa de conferência ou retomada.
3. Consulta os lançamentos elegíveis no banco apiTeknisa e valida os dados e relacionamentos.
4. Monta o conteúdo contábil e o JSON com os leiautes NLI e registra a relação entre cada linha e sua origem.
5. Envia o lote ao Questor e salva o retorno recebido.
6. Confirma as linhas aceitas e grava o identificador Questor, o indicador e a data de integração na origem.

### Situação atual da operação

O envio de lançamentos está implementado. Na configuração consultada, há uma execução imediata ao iniciar o Worker e outra diariamente às 03h, pelo horário local do servidor. O limite atual é de um lançamento por execução, incluindo seus rateios. Reiniciar a aplicação pode, portanto, iniciar um novo envio.

A rotina de sincronização do plano de contas Questor existe separadamente, mas sua inicialização está desativada no Worker atual. Os mapeamentos já cadastrados são utilizados na importação.

## Seleção dos lançamentos e dados utilizados

### Critérios de seleção

A consulta considera os registros de APP_T_Lancamento_Contabil com EXC_TEKNISA = 0 e INT_QUESTOR = 0. EXC_TEKNISA = 1 identifica exclusão no Teknisa e impede a seleção. Valores nulos nesses indicadores não atendem ao filtro atual.

Antes do envio, o sistema confirma que a origem continua disponível, não está excluída, não foi integrada e não possui ID_QUESTOR preenchido. Um registro com chave Questor já existente é separado para conferência, evitando um novo envio automático.

| Origem | Uso na integração |
| --- | --- |
| APP_T_Lancamento_Contabil | Lançamento, filial, conta, natureza, data, valor, documento, histórico e HASH_CHAVE. |
| AppVFilial | Identificação da filial e seu CNPJ. |
| AppVContaContabil | Descrição da conta de origem. |
| APP_Q_Conta_Contabil_Mapeamento | Conversão da conta Teknisa para a conta Questor. |
| AppVHistoricoPadrao | Texto de referência para compor o complemento do histórico. |
| AppTRateio e AppVCentroCusto | Rateios associados ao lançamento e validação dos centros de custo. |
| APP_Q_Conta_Contabil | Cadastro local das contas Questor, utilizado como referência para o de/para. |

### Ordenação e validações

Os registros são ordenados por data, filial, número do lançamento, sequência e HASH_CHAVE. O limite configurado é aplicado aos lançamentos efetivamente gerados. Registros com inconsistências são ignorados nessa preparação e descritos no relatório de validação.

São verificados a identificação da origem, a natureza D ou C, a data, o código da conta, o código de histórico, o valor diferente de zero, o CNPJ da filial e o de/para contábil. Nos rateios, o sistema valida o centro de custo, os valores e o fechamento do total com o lançamento.

As entidades de clientes e fornecedores estão disponíveis no modelo do banco, mas não participam da montagem do arquivo na rotina atual. A seleção também não aplica um filtro prévio de período permitido no Questor; essa regra é validada pelo destino.

## Conversão das contas e montagem do envio

### De para de contas contábeis

A tabela APP_Q_Conta_Contabil_Mapeamento relaciona CdContCtblTeknisa, correspondente ao CD_CONT_CTBL da origem, com ContactbQuestor, correspondente ao código contábil do Questor. Cada conta Teknisa possui um mapeamento único na estrutura atual.

O de/para deve ser validado pela equipe contábil. Se a conta não estiver mapeada, o lançamento não entra no envio e o motivo fica no relatório de validação. O código de destino é enviado com prefixo Q, conforme o leiaute utilizado.

### Um registro de origem para cada linha contábil

Cada HASH_CHAVE gera uma linha do tipo C. Os registros de débito e crédito não são agrupados para formar uma única linha. A coluna ID_TIPO_LANC define o lado preenchido: D informa a conta de débito e C informa a conta de crédito; o lado oposto permanece vazio no formato atual.

A linha leva CNPJ da filial, data original do lançamento, documento, conta e descrição, valor absoluto com duas casas decimais, código do histórico com prefixo Q e complemento. A data segue dd/MM/aaaa e o separador decimal é vírgula. A importação não substitui automaticamente a data para enquadrar o lançamento em outro período.

### Rateios por centro de custo

Os rateios geram linhas XX logo após sua linha C. O relacionamento utiliza filial, número do lançamento e natureza, considerando também a conta quando informada no rateio. Se essa combinação não identificar a origem de forma única, o lançamento é ignorado para conferência. A soma dos rateios deve coincidir com o valor absoluto do lançamento, arredondado para duas casas.

### Conteúdo do JSON

| Campo | Conteúdo atual |
| --- | --- |
| leiautes | Nome e conteúdo integral de C_LctoCtb.nli e XX_LctoGer.nli. |
| filtro | Texto vazio. |
| dados | Linhas C e XX separadas por quebras de linha CRLF. |
| podealterardados | false. |
| executarvalidacaofinal | false. |

Os arquivos NLI devem acompanhar a publicação da aplicação. As opções acima são encaminhadas ao Questor; a interpretação e as regras contábeis aplicadas no destino dependem do próprio Questor.

## Autenticação e agendamento

### Sessão de acesso ao Questor

O Worker tenta autenticar assim que inicia. A sessão obtida é compartilhada pelas chamadas da integração. O cookie QuestorCloud é aplicado às requisições da API no mesmo servidor, inclusive quando o caminho recebido no login é diferente do caminho dos endpoints de importação.

Se o Questor confirmar que a sessão expirou, o sistema limpa o cookie anterior, realiza novo login e repete a requisição rejeitada uma única vez. A detecção considera os formatos de erro conhecidos, incluindo respostas com errorCode 401 e mensagens de sessão expirada dentro de estruturas de erro.

Falhas genéricas, ausência de resposta e conteúdo inesperado não provocam repetição automática do POST. Um JSON válido é analisado pelo conteúdo mesmo quando o Questor o identifica como text/html.

### Execuções independentes

A importação de lançamentos e a sincronização de contas contábeis possuem agendadores separados, baseados em NCrontab. A rotina de lançamentos executa ao iniciar e calcula os próximos horários usando a data e a hora locais do servidor. Não há execução paralela da mesma rotina dentro da instância do Worker.

| Parâmetro | Valor observado e significado |
| --- | --- |
| Schedulers:TriggerLancamentosContabeis | 0 3 * * * — execução diária às 03h. |
| Schedulers:TriggerQuestor | 0 2 * * * — configurado, porém o início da rotina está desativado no Worker. |
| LimiteLancamentosPorExecucao | 1 — um registro de origem por execução; 0 remove o limite. |
| CodigoEmpresaQuestor | 1075 — empresa esperada na conferência do retorno. |
| DiretorioSaida | outbox/lancamentos — relativo à pasta do executável. |
| DiretorioNli | NLI — relativo à pasta do executável. |

Os quatro últimos parâmetros pertencem à seção LancamentosContabeis do appsettings.json. Os valores efetivos podem ser substituídos pela configuração do ambiente de execução.

### Cuidados na implantação

O Worker precisa permanecer ativo para cumprir a agenda. Se estiver desligado, o horário programado não será executado naquele momento. Ao voltar a iniciar, ocorre a execução imediata. A alteração de limite, horário ou ativação da sincronização deve ser feita pelo suporte responsável e acompanhada da conferência dos resultados.

## Retorno do Questor e atualização da origem

### Como cada retorno encontra o registro correto

O Questor identifica os resultados pela posição física da linha enviada. Para preservar o vínculo, a aplicação salva um arquivo de correlação contendo número da linha C, HASH_CHAVE, filial, número do lançamento e o texto enviado naquela linha. As linhas XX também entram na contagem física.

| Linha enviada | Conteúdo | Origem |
| --- | --- | --- |
| 1 | C — lançamento A | HASH_CHAVE A |
| 2 | XX — rateio de A | Detalhe da linha 1 |
| 3 | C — lançamento B | HASH_CHAVE B |

Nesse exemplo, um sucesso na linha 3 atualiza exclusivamente HASH_CHAVE B. O vínculo usa o arquivo da tentativa correspondente, sem depender da ordem de uma nova consulta ao banco. Um resumo SHA256 do campo dados e a comparação das linhas protegem a relação contra alterações do conteúdo.

### Critérios para confirmar a integração

O retorno precisa identificar a linha esperada, a empresa configurada e a chave contábil numérica chavelctoctb. A aplicação também verifica os detalhes de rateio aplicáveis. HTTP 200, isoladamente, não significa que os lançamentos foram aceitos: o conteúdo pode apresentar erros de negócio por linha.

| Campo na origem | Atualização após confirmação |
| --- | --- |
| ID_QUESTOR | Recebe chavelctoctb retornado pelo Questor. |
| INT_QUESTOR | Recebe 1. |
| DT_INT_QUESTOR | Recebe data e hora locais da confirmação. |

A gravação dos sucessos é feita em transação no banco. Se houver falha nessa gravação, o retorno salvo permite uma nova tentativa local. Um retorno reapresentado com a mesma chave não deve sobrescrever uma integração já completa nem sua data original. Uma chave diferente da já registrada bloqueia a atualização para conferência.

O fluxo de importação não exclui registros da origem e não altera EXC_TEKNISA, EXC_QUESTOR ou DT_EXC_QUESTOR. Exclusão ou estorno no Questor não faz parte desta rotina.

## Falhas e retomada segura

### Função do marcador pendente

O arquivo envio_pendente.json registra uma tentativa ainda não encerrada. Ele é criado antes do envio e consultado antes da preparação de novos lotes. Seu objetivo é evitar repetir uma importação que pode já ter sido aceita pelo Questor.

| Situação | Comportamento na execução seguinte |
| --- | --- |
| Sucesso confirmado | Os sucessos são registrados na origem e o marcador é movido para o arquivo de estado do lote. |
| Recusa explícita sem chave aceita | O estado é arquivado com erro. A origem continua não integrada e pode ser selecionada novamente, inclusive se a causa persistir. |
| Retorno salvo e falha ao gravar no banco | O sistema tenta processar o retorno salvo e gravar no banco, sem novo POST. Essa execução é dedicada à retomada. |
| Envio sem retorno salvo | O marcador permanece e novos envios ficam bloqueados até conferência do que ocorreu no Questor. |
| Retorno incompleto ou inválido | A conferência é necessária. O lote não é reenviado automaticamente. |
| Chave retornada com erro na linha ou rateio | Mantém a pendência para conferir o lançamento no Questor antes de qualquer nova tentativa. |

### Erros de negócio frequentes

Período contábil ou limite de data do usuário: o Questor pode recusar uma data fora do intervalo permitido. A equipe contábil deve conferir o período e as permissões. O sistema mantém a data original; não a altera para contornar a regra.

Conta sem de/para ou rateio inconsistente: corrigir o cadastro de mapeamento ou os dados da origem antes da próxima execução. A ausência de confirmação de um detalhe pode impedir que o lançamento seja marcado como integrado.

### Orientação ao suporte

Preservar os arquivos da tentativa e consultar o retorno e o Questor antes de liberar um resultado incerto. Não excluir envio_pendente.json como procedimento rotineiro: isso pode permitir duplicação. A conferência deve identificar o lançamento por empresa, data, documento, valor e eventual chave retornada, confrontando a correlação com o HASH_CHAVE da origem.

Se uma importação foi confirmada e a gravação local falhou, restaurar a disponibilidade do banco e manter os arquivos para a retomada. A exclusão manual de um lançamento no Questor exige conciliação com os indicadores locais antes de autorizar uma nova integração.

## Acompanhamento e responsabilidades

### Arquivos para rastreabilidade

Cada lote recebe um identificador próprio. Os artefatos são preservados no diretório de saída configurado, com os seguintes conteúdos:

| Arquivo ou sufixo | Finalidade |
| --- | --- |
| lancamentos_….txt | Conteúdo contábil gerado, com linhas C e XX. |
| *_body.json | JSON preparado para envio ao Questor. |
| *_correlacao.json | Relação da linha enviada com HASH_CHAVE e verificação do conteúdo. |
| *_validacao.json | Quantidades e inconsistências identificadas na preparação. |
| *_body_response.json | Retorno recebido do Questor, salvo antes da gravação na origem. |
| envio_pendente.json | Marcador ativo de tentativa ainda não encerrada. |
| *_body_envio.json | Estado arquivado após encerramento da tentativa. |

Os logs registram início, autenticação, quantidades preparadas, caminhos dos arquivos, erros por linha e HASH_CHAVE, resultados e próxima execução. Na configuração de código consultada, os arquivos de log são diários e a retenção está limitada a sete arquivos. Os comprovantes da outbox precisam de política própria de armazenamento e cópia de segurança.

### Rotina de acompanhamento

1. Conferir nos logs se a execução prevista foi iniciada e concluída.
2. Revisar o relatório de validação quando houver registros ignorados ou nenhum registro apto.
3. Conferir recusas no retorno e encaminhar a causa à equipe responsável.
4. Verificar no banco ID_QUESTOR, INT_QUESTOR e DT_INT_QUESTOR e conciliar os lançamentos aceitos no Questor.
5. Em caso de pendência, acionar o suporte preservando os arquivos da tentativa.

### Responsabilidades e limites do fluxo

A equipe contábil valida contas, de/para, históricos, centros de custo e períodos. A equipe de suporte mantém a aplicação ativa, credenciais, acesso ao banco e à API, permissões de gravação, leiautes e disponibilidade dos arquivos de rastreabilidade.

A rotina atual importa registros ainda não integrados. Não existe neste fluxo atualização automática, estorno ou exclusão de lançamentos já aceitos. Alterações posteriores na origem exigem definição de tratamento contábil e técnico. Os arquivos podem conter dados contábeis e devem ter acesso restrito às equipes autorizadas.
