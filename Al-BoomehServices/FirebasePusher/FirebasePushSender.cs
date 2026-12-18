using Al_BoomehServices.Interfaces;
using FirebaseAdmin.Messaging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using FirebaseAdmin.Messaging;
using Microsoft.Extensions.Logging;

namespace Al_BoomehServices.FirebasePusher
{
    public class FirebasePushSender : IPushSender
    {
        private readonly IDevicesService _devicesService;
        private readonly ILogger<FirebasePushSender> _logger;
        public FirebasePushSender(IDevicesService devicesService, ILogger<FirebasePushSender> logger)
        {
            _devicesService = devicesService;
            _logger = logger;
        }
        //sends one push to one FID.
        public async Task SendToDeviceAsync(string installationId, string title, string body)
        {
            var message = new Message
            {
                Fid = installationId,
                Notification = new Notification
                {
                    Title = title,
                    Body = body
                }
            };

            await FirebaseMessaging.DefaultInstance.SendAsync(message);

        }
        // loads every active device of the user, and calls SendToDeviceAsync for each one.
        public async Task SendToUserAsync(Guid userId, string title, string body)
        {


            var devices = await _devicesService.LoadActiveDevices(userId);

            if (devices == null || devices.Count == 0)
            {
                _logger.LogInformation("User {UserId} has no active devices, skipping push", userId);
                return;
            }

            foreach (var device in devices)
            {
                try
                {
                    await SendToDeviceAsync(device.InstallationId, title, body);

                }
                catch (FirebaseMessagingException ex)
                                 when (ex.MessagingErrorCode == MessagingErrorCode.Unregistered)
                {
                   await _devicesService.Unregister(new Dtos.UnregisterDeviceDto { InstallationId = device.InstallationId });
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Push to device {FID} failed", device.InstallationId);
                }
            }
        }
    }
}
