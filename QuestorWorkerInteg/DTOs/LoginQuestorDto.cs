using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace QuestorWorkerInteg.DTOs
{
    public class LoginQuestorSettings
    {
        public string? LogonName { get; set; }
        public string? PlainPassword { get; set; }
    }
    public class QuestorEndPoints
    {
        public string? BaseUrl { get; set; }
        public string? LogonUrl { get; set; }
        public string? ImportacaoUrl { get; set; }
        public string? ExclusaoUrl { get; set; }
        public string? ContaContabilUrl { get; set; }
        public string? DisplayLength { get; set; }
    }
}
