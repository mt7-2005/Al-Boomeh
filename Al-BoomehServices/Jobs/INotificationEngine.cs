using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Al_BoomehServices.Jobs
{
    public enum NotificationKind
    {
        OrderUpdate,
        Marketing
    }

    public interface INotificationEngine
    {
        Task SendAsync(string recipientEmail, string subject, string body);
        Task NotifyAsync(string userId, NotificationKind kind, string title, string body);

    }
}
