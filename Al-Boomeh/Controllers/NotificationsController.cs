using Al_BoomehServices.Dtos;
using Al_BoomehServices.Interfaces;
using Al_BoomehServices.Jobs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Al_Boomeh.Controllers
{
    [Authorize]
    [Route("api/[controller]")]
    [ApiController]
    public class NotificationsController : ControllerBase
    {
        private readonly IPushSender _sender;
        private readonly INotificationEngine _notification;
        public NotificationsController(IPushSender sender, INotificationEngine notification)
        {
            _sender = sender;
            _notification = notification;
        }

        [Authorize(Roles = "Admin")]
        [HttpPost("test")]
        public async Task<ActionResult> SendToDevice([FromBody] SendToDeviceDto deviceDto)
        {
            try
            {
                await _sender.SendToDeviceAsync(deviceDto.InstallationId, deviceDto.Title, deviceDto.Body);

            }
            catch (Exception ex)
            {
                throw new Exception("Failed to send notification "+ex.Message);
            }
            return Ok(deviceDto);
        }

        [Authorize(Roles = "Admin")]
        [HttpPost("marketing")]

        public async Task<ActionResult> SentMarketingNotifications([FromBody] MarketingNotificationDto notificationDto)
        {
            
            await _notification.NotifyAsync(notificationDto.UserId, NotificationKind.Marketing,notificationDto.Title, notificationDto.Body);

            return Accepted();

        }

    }
}
