# Conecta · Dashboard de integração

Aplicação ASP.NET Core 8 com Razor Pages, publicada separadamente do Worker.
Interface responsiva em português, com CSS, JavaScript e ícones locais, sem CDN,
Node.js ou dependências de frontend para executar no servidor.

## Telas

- **Visão geral:** indicadores do período, gráfico diário, confirmação dos envios,
  últimos lotes e atualização automática opcional a cada 30 segundos.
- **Lotes:** filtros de data, operação, situação e busca por lote, lançamento,
  HASH_CHAVE ou ID Questor. Paginação com 20 registros.
- **Detalhes:** itens paginados, inconsistências, etapas de comunicação, datas,
  HTTP e download autenticado da requisição e da resposta de cada tentativa.
- **Lançamentos:** ocorrências dos registros por lote, chave de origem e destino.
- **Relacionar contas:** consulta dos planos e cadastro/alteração de de/para,
  com busca no plano Questor, validação no servidor e proteção contra edição concorrente.

O painel não inicia o Worker, não chama a API Questor, não executa migrations,
não altera os indicadores contábeis e não libera reenvios. Somente o cadastro de
de/para pode ser editado, por usuários autorizados. Não há remoção de mapeamentos.

Os modelos e mapeamentos EF são compartilhados por inclusão dos arquivos de
origem no projeto. Não há referência ao executável do Worker. A conexão e as
configurações do Dashboard são próprias e não carregam o appsettings do Worker.

## Configuração local

Criar `QuestorDashboard/appsettings.Local.json` (ignorado pelo Git):

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=SERVIDOR;Port=3306;Database=apiTeknisa;User=USUARIO;Password=SENHA;"
  },
  "Dashboard": {
    "NomeCliente": "Madalosso",
    "CodigoEmpresa": "1075"
  }
}
```

```powershell
dotnet run --project QuestorDashboard --launch-profile Dashboard
```

Endereço local: `http://localhost:5180`. O perfil usa Development com identidade
local e permissão de edição. Usar somente na máquina de desenvolvimento.
O arquivo local não é levado ao publish. Variáveis de ambiente e argumentos têm
precedência. Nenhuma credencial Questor é necessária no Dashboard.

## Acesso no IIS

Produção exige autenticação Windows. Ativar **Windows Authentication** e desativar
**Anonymous Authentication** no site do IIS. Usar HTTPS. Usuários autenticados
consultam o painel. A edição exige um dos grupos Windows configurados:

```json
{
  "Dashboard": {
    "GruposEditores": [ "DOMINIO\\IntegracaoContabilEditores" ]
  }
}
```

Sem grupo configurado, a edição permanece bloqueada em produção. O atalho de
desenvolvimento é ignorado fora de Development. Não publicar com ambiente
Development. Configurar o site para acesso apenas às pessoas da organização.
Os arquivos de requisição/resposta contêm dados contábeis e respeitam a mesma
autorização das demais páginas. POSTs usam antiforgery nativo do Razor Pages.

## Publicação no IIS

1. Instalar IIS com Windows Authentication e o **Hosting Bundle do .NET 8**.
2. Publicar somente o projeto Dashboard:

   ```powershell
   dotnet publish QuestorDashboard/QuestorDashboard.csproj -c Release -o artifacts/dashboard
   ```

   Ou usar o perfil `IIS` pelo Visual Studio. O publish gera o `web.config` para
   ASP.NET Core Module e os arquivos estáticos. Nunca apontar o site à pasta do Worker.

3. Copiar o conteúdo publicado para a pasta do site. Usar um application pool
   dedicado, integrado, com **No Managed Code** e **Load User Profile = True**.
   Dar leitura/execução à identidade do pool. O perfil de usuário permite persistir
   as chaves de proteção usadas pelos tokens antiforgery.
4. Configurar autenticação Windows, binding HTTPS e hostname do site.
5. Criar no servidor `appsettings.Local.json` com a conexão do Dashboard, empresa
   e grupos editores. Alternativamente usar `ConnectionStrings__DefaultConnection`
   e `Dashboard__GruposEditores__0` nas variáveis do application pool.
6. Manter `ASPNETCORE_ENVIRONMENT=Production`. Reciclar o pool após alterar a
   configuração. Para atualizar binários, usar `app_offline.htm` durante a cópia.

O Worker continua rodando no processo/serviço próprio e com seus agendamentos.
O Dashboard não interfere no ciclo de vida ou nas sessões da API do Worker.

Referência: [Hospedar ASP.NET Core no IIS](https://learn.microsoft.com/aspnet/core/host-and-deploy/iis/?view=aspnetcore-8.0).

## Banco e interpretação dos indicadores

Não foram criadas tabelas ou migrations para o painel. O banco precisa estar
atualizado até `20261105232726_RemoverOrigemJsonControle` antes de usar esta versão.
Permissões mínimas da conexão do painel:

- SELECT em `APP_Q_Integracao_Lote`, `APP_Q_Integracao_Item`,
  `APP_Q_Integracao_Tentativa`, `app_v_conta_contabil`, `APP_Q_Conta_Contabil` e
  `APP_Q_Conta_Contabil_Mapeamento`.
- INSERT e UPDATE em `APP_Q_Conta_Contabil_Mapeamento` para a edição do de/para.
- Nenhuma permissão de CREATE, ALTER ou DELETE é exigida pelo painel.

As consultas ficam restritas à empresa configurada. O cadastro de de/para segue
o esquema existente: **uma conta Teknisa por relacionamento global**, sem coluna
de empresa. A conta Questor selecionada é validada contra a empresa do painel.
Em cenário com várias empresas e planos diferentes, o modelo do de/para deverá
ganhar empresa antes de oferecer edição independente por empresa.

Indicadores e datas referem-se à criação dos lotes. Pendentes considera todo o
histórico da empresa. Confirmados contam itens integrados ou excluídos, conforme
a operação. Inconsistências e recusas contam **ocorrências**, não HASH_CHAVE únicos:
o mesmo registro pode aparecer em vários lotes. A taxa de confirmação considera
confirmados / (confirmados + recusados), sem inconsistências anteriores ao envio.
Não há indicador de disponibilidade do Worker: os dados mostram suas execuções,
não a saúde do processo. Datas gravadas pelo Worker são exibidas sem conversão;
o relógio do painel usa Brasília. Manter o Worker configurado no mesmo fuso.

Payloads completos só são consultados ao solicitar o download de uma tentativa.
Alterações de de/para registram usuário, conta anterior e nova nos logs da aplicação;
configurar a coleta de logs no servidor caso seja necessário manter esse histórico.
