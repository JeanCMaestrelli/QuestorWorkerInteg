using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.RazorPages;
namespace QuestorDashboard.Pages;
[AllowAnonymous]
public sealed class StatusModel : PageModel
{
    public int Codigo { get; private set; }
    public string Titulo => Codigo switch { 403 => "Acesso de edição restrito.", 401 => "Entre com sua conta Windows.", 404 => "Não encontramos esta página.", _ => "Não foi possível concluir." };
    public string Descricao => Codigo switch
    {
        403 => "Seu usuário não pertence a um grupo autorizado a editar os relacionamentos. Solicite o acesso ao administrador.",
        401 => "Este painel exige autenticação Windows. Acesse pela rede da organização com uma conta autorizada.",
        404 => "O endereço ou registro solicitado não está disponível para a empresa configurada.",
        _ => "Tente novamente ou entre em contato com o suporte."
    };
    public void OnGet(int codigo) => Codigo = codigo;
}
