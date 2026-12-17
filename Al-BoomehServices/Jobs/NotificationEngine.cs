using Al_BoomehDAL.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Al_BoomehServices.Interfaces;

namespace Al_BoomehServices.Jobs
{
    public class NotificationEngine:INotificationEngine
    {
        private readonly ILogger<INotificationEngine> _logger;
        private readonly IConnectionStore _connection;
        private readonly IPushSender _pushSender;
        private readonly ISocketSender _socketSender;
        public NotificationEngine( ILogger<INotificationEngine> logger, IConnectionStore connection, IPushSender pushSender, ISocketSender socketSender)
        {
            _logger = logger;
            _connection = connection;
            _pushSender = pushSender;
            _socketSender = socketSender;
        }

        public Task SendAsync(string recipientEmail, string subject, string body)
        {
            _logger.LogInformation("Notification to {RecipientEmail}: {Subject} {Body}", recipientEmail, subject, body);
            return Task.CompletedTask;
        }
        public async Task NotifyAsync(string userId, NotificationKind kind, string title, string body)
        {
            var state = await _connection.GetStateAsync(userId);

            switch (state)
            {
                case ConnectionState.Connected:
                    await _socketSender.SendToUserAsync(userId, title, body); break;
                case ConnectionState.NotConnected:
                    await _pushSender.SendToUserAsync(Guid.Parse(userId), title, body); break;
                case ConnectionState.Unsure:
                    await _pushSender.SendToUserAsync(Guid.Parse(userId), title, body);
                    await _socketSender.SendToUserAsync(userId, title, body);
                    break;

            }
        }

    }
}
