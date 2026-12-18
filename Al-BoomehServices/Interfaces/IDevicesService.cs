using Al_BoomehServices.Dtos;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
namespace Al_BoomehServices.Interfaces
{
    public interface IDevicesService
    {
        Task Register(DevicesDto devicesDto);
        Task Unregister(UnregisterDeviceDto devicesDto);
        Task<List<DevicesDto>?> LoadActiveDevices(Guid userId);
        Task DeactivateAsync(string installationId);
    }
}
