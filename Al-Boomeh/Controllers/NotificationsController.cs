using Al_BoomehServices.Dtos;
using Al_BoomehServices.Interfaces;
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
        public NotificationsController(IPushSender sender)
        {
            _sender = sender;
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
    }
}
