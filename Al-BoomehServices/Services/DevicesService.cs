using Al_BoomehDAL.Classes;
using Al_BoomehDAL.Interfaces;
using Al_BoomehDAL.Models;
using Al_BoomehServices.Dtos;
using Al_BoomehServices.Interfaces;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Al_BoomehServices.Services
{
    public class DevicesService: IDevicesService
    {
        private readonly AppDbContext _context;
        private readonly ILogger<DevicesService> _logger;
        private readonly ICurrentUser _user;
        public DevicesService(AppDbContext context, ILogger<DevicesService> logger,ICurrentUser user)
        {
            _context = context;
            _logger = logger;
            _user = user;
        }
        public enum Platform
        {
            Web,
            Android,
            Ios
        }

        public async Task Register(DevicesDto devicesDto)
        {
            if (!_user.UserId.HasValue)
            {
                throw new InvalidOperationException("Current user does not have a valid UserId.");
            }

            var device =await _context.PushDevices
                .Where(d=>d.InstallationId == devicesDto.InstallationId)
                .FirstOrDefaultAsync();
            if (device == null)
            {
                var newDevice = new PushDevice()
                {
                    InstallationId = devicesDto.InstallationId,
                    UserId = _user.UserId.Value.ToString(),
                    Platform=(int)devicesDto.Platform,
                    IsActive=true
                };
                await _context.PushDevices.AddAsync(newDevice);
            }
            else
            {
                device.LastSeenAtUtc = DateTime.UtcNow;
                device.UserId= _user.UserId.Value.ToString();
                device.IsActive = true;
            }
            int rowEffected=await _context.SaveChangesAsync();
            if (rowEffected > 0)
            {
                _logger.LogInformation("Device register successfully with FID {FID}",
                    devicesDto.InstallationId);
                 await Task.CompletedTask;
                return;
            }

            _logger.LogWarning("Device register failed with FID {FID}",
                devicesDto.InstallationId);
            throw new Exception("Failed to register the device");
        }
        public async Task Unregister( UnregisterDeviceDto devicesDto)
        {
            if (!_user.UserId.HasValue)
            {
                throw new InvalidOperationException("Current user does not have a valid UserId.");
            }
            var device=await _context.PushDevices
                .Where(d=>d.InstallationId== devicesDto.InstallationId)
                .FirstOrDefaultAsync();
            if (device == null)
            {
                throw new NotFoundException("No device found");
            }
            if (device.UserId != _user.UserId.ToString())
            {
                throw new ForbiddenException("You don't have access to this device");
            }
            device.IsActive = false;
            int rowEffected = await _context.SaveChangesAsync();
            if (rowEffected > 0)
            {
                _logger.LogInformation("Device unregister successfully with FID {FID}",
                    devicesDto.InstallationId);
                await Task.CompletedTask;
                return;
            }
            _logger.LogWarning("Device unregister failed with FID {FID}",
               devicesDto.InstallationId);
            throw new Exception("Failed to unregister  the device");
        }

        public async Task<List<DevicesDto>?> LoadActiveDevices(Guid userId)
        {
            var devices=await _context.PushDevices
                .Where(d=>d.UserId==userId.ToString()&&d.IsActive)
                .Select(d=>new DevicesDto()
                {
                    InstallationId = d.InstallationId,
                    Platform=(Platform)d.Platform
                })
                .ToListAsync();
            return devices;
        }
        public async Task DeactivateAsync(string installationId)
        {
            var device = await _context.PushDevices
                .FirstOrDefaultAsync(d => d.InstallationId == installationId);

            if (device is null || !device.IsActive) return;

            device.IsActive = false;
            await _context.SaveChangesAsync();

            _logger.LogInformation("Device {FID} deactivated: Firebase says it is unregistered", installationId);
        }
    }
}
