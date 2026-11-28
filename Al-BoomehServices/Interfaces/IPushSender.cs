using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Al_BoomehServices.Interfaces
{
    public interface IPushSender
    {
        Task SendToDeviceAsync(string installationId, string title, string body);
        Task SendToUserAsync(Guid userId, string title, string body);
    }
}
