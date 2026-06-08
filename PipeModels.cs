using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace WorkerService2.Model
{
    public class ServiceCommandRequest
    {
        public string Action { get; set; } = "";
        public string ServiceName { get; set; } = "";
    }

    public class ServiceCommandResponse
    {
        public bool Success { get; set; }
        public string Message { get; set; } = "";
        public string Status { get; set; } = "";
    }
}
