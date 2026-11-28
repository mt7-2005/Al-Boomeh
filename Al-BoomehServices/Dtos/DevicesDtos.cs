using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace Al_BoomehServices.Dtos
{
    public class DevicesDto
    {
        public string InstallationId { get; set; } = string.Empty;

        [JsonConverter(typeof(JsonStringEnumConverter))]
        public Al_BoomehServices.Services.DevicesService.Platform Platform { get; set; }
    }
    public class UnregisterDeviceDto
    {
        public string InstallationId { get; set; } = string.Empty;
    }
    public class SendToDeviceDto
    {
        public string InstallationId { get; set; } = string.Empty;
        public string Body { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
    }
}
