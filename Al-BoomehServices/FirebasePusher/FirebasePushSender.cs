using Al_BoomehServices.Interfaces;
using FirebaseAdmin.Messaging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using FirebaseAdmin.Messaging;

namespace Al_BoomehServices.FirebasePusher
{
    public class FirebasePushSender: IPushSender
    {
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
        public async Task  SendToUserAsync(Guid userId, string title, string body)
        {

        }
    }
}
