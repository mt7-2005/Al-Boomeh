using Al_BoomehDAL.Models;
using Al_BoomehServices.Interfaces;
using Microsoft.AspNetCore.SignalR;
using static Microsoft.EntityFrameworkCore.DbLoggerCategory;

namespace Al_Boomeh.Hubs
{
    public class SignalRSocketSender: ISocketSender
    {
        private readonly IHubContext<OrdersHub> _hub;

        public SignalRSocketSender(IHubContext<OrdersHub> hub)
        {
            _hub = hub;
        }

        public async Task SendToUserAsync(string userId, string title, string body)
        {
            await _hub.Clients
                .Group($"user-{userId}")
                .SendAsync("Notification", new { Title = title, Body = body });
        }
    }
}
