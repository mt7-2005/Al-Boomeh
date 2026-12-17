using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Al_BoomehServices.Interfaces
{
    public interface ISocketSender
    {
        Task SendToUserAsync(string userId, string title, string body);
    }
}
