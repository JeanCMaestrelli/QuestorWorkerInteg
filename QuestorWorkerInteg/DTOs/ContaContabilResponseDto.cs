using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace QuestorWorkerInteg.DTOs
{
    public class ContaContabilResponseDto
    {
        public string? sEcho { get; set; }
        public List<string>? aoColumns { get; set; }
        public List<string>? aoLabels { get; set; }
        public List<List<string>>? aaData { get; set; }
        public int iTotalDisplayRecords { get; set; }
        public int RecordCount { get; set; }
        public string? Message { get; set; }
    }

}
