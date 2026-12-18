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
    public class NotificationEngine : INotificationEngine
    {
        private readonly ILogger<INotificationEngine> _logger;
        private readonly IConnectionStore _connection;
        private readonly IPushSender _pushSender;
        private readonly ISocketSender _socketSender;
        private readonly IUserService _userService;
        private readonly ICustomerService _customerService;
        public NotificationEngine(ILogger<INotificationEngine> logger, IConnectionStore connection, IPushSender pushSender, ISocketSender socketSender
            , IUserService userService, ICustomerService customerService)
        {
            _logger = logger;
            _connection = connection;
            _pushSender = pushSender;
            _socketSender = socketSender;
            _userService = userService;
            _customerService = customerService;
        }

        public Task SendAsync(string recipientEmail, string subject, string body)
        {
            _logger.LogInformation("Notification to {RecipientEmail}: {Subject} {Body}", recipientEmail, subject, body);
            return Task.CompletedTask;
        }
        public async Task NotifyAsync(string userId, NotificationKind kind, string title, string body)
        {
            
            if (kind == NotificationKind.Marketing)
            {
                var user = await _userService.GetUser(Guid.Parse(userId));

                if (user is null) throw new NotFoundException($"No user found with id {userId}");

                if (!user.CustomerId.HasValue) throw new InvalidOperationException($"User {userId} is not a customer");

                if (!await _customerService.IsAllowMarketingNotifications(user.CustomerId.Value))
                {
                    return;
                }
            }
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
