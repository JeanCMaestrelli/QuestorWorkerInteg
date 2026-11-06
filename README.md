# QuestorWorkerInteg

Integração contábil entre Teknisa e Questor, desenvolvida como Worker em .NET 8,
com Entity Framework Core, MySQL, NCrontab e Serilog.

## Funcionalidades

- Importação de lançamentos contábeis e seus rateios pelo leiaute NLI.
- De/para das contas contábeis Teknisa e Questor.
- Correlação individual entre `HASH_CHAVE`, linha enviada e `ID_QUESTOR`.
- Atualização dos indicadores de integração após confirmação do destino.
- Exclusão de lançamentos excluídos na origem, com confirmação em duas chamadas.
- Agendas independentes de importação e exclusão.
- Preservação de respostas e controle de operações pendentes para retomada.

## Dashboard web

O projeto `QuestorDashboard` é uma aplicação Razor Pages independente do Worker,
com monitoramento dos lotes, lançamentos, exclusões e cadastro de de/para.
Consultar [configuração, acesso e publicação no IIS](QuestorDashboard/README.md).
Publicar e executar cada projeto separadamente. Iniciar o Dashboard não inicia os jobs.

## Configuração local

O `appsettings.json` versionado contém as configurações da aplicação sem credenciais.
Criar `QuestorWorkerInteg/appsettings.Local.json` com os dados do ambiente:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=SERVIDOR;Port=3306;Database=apiTeknisa;User=USUARIO;Password=SENHA;"
  },
  "LoginQuestor": {
    "LogonName": "USUARIO_QUESTOR",
    "PlainPassword": "SENHA_QUESTOR"
  },
  "QuestorEndPoints": {
    "BaseUrl": "http://SERVIDOR:PORTA"
  }
}
```

Esse arquivo fica fora do Git e do contexto do Docker. Ele é copiado para a pasta
de build para execução local, mas não é incluído em `dotnet publish`.
Na implantação, fornecer o arquivo local diretamente no ambiente ou utilizar
variáveis de ambiente, que têm precedência, por exemplo:

- `ConnectionStrings__DefaultConnection`;
- `LoginQuestor__LogonName`;
- `LoginQuestor__PlainPassword`;
- `QuestorEndPoints__BaseUrl`.

A factory do EF também lê o arquivo local e variáveis de ambiente.

## Compilação e execução

Requer SDK .NET 8 e acesso ao MySQL e à API Questor.

```powershell
dotnet restore QuestorWorkerInteg.sln
dotnet build QuestorWorkerInteg.sln
dotnet run --project QuestorWorkerInteg
```

**Executar a aplicação pode enviar ou excluir lançamentos reais.** Conferir os
agendamentos, limites e indicadores antes de iniciar. A importação executa também
ao iniciar. A exclusão depende de `ExclusaoLancamentosContabeis:Ativo` e pode
executar ao iniciar quando `ExecutarAoIniciar` estiver habilitado.

As tabelas do banco existente estão mapeadas em `ApiTeknisaDbContext`.
Não aplicar migrations sem conferir o banco de destino e o histórico existente.

## Documentação

- [Manual inicial da integração com arquivos](documentacao/Manual_Integracao_Teknisa_Questor.pdf)
- [Fluxo de importação](QuestorWorkerInteg/IMPORTACAO_CONTABIL.md)
- [Fluxo de exclusão](QuestorWorkerInteg/EXCLUSAO_CONTABIL.md)
- [Controle em tabelas e contingência](QuestorWorkerInteg/CONTROLE_INTEGRACAO.md)

Logs, outbox, configurações locais e arquivos de build não são versionados.
O controle utiliza somente o banco. A outbox guarda erros e contingências;
tentativas com resultado incerto devem ser conciliadas antes de liberar um novo envio.
