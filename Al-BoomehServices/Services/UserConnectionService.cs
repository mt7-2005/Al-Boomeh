using Al_BoomehDAL.Models;
using Al_BoomehServices.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Al_BoomehServices.Services
{
    public class UserConnectionService: IUserConnectionService, IConnectionStore
    {
        private readonly AppDbContext _context;
        private readonly ILogger<UserConnectionService> _logger;

        public UserConnectionService(AppDbContext context, ILogger<UserConnectionService> logger)
        {
            _context = context;
            _logger = logger;
        }
        public async Task AddUserConnection(UserConnectionDto connectionDto)
        {
            var connection = new UserConnection()
            {
                UserId=connectionDto.UserId,
                ConnectionId=connectionDto.ConnectionId,
                CopyName=connectionDto.CopyName,
                LastSeenAtUtc=DateTime.UtcNow
            };

            await _context.UserConnections.AddAsync(connection);

            await _context.SaveChangesAsync();

        }

        public async Task DeleteUserConnection(string connectionId)
        {
            await _context.UserConnections
                .Where(c => c.ConnectionId == connectionId)
                .ExecuteDeleteAsync();
        }
        public async Task<ConnectionState> GetStateAsync(string userId)
        {
            var newestSeen = await _context.UserConnections
                .Where(c => c.UserId == userId)
                .OrderByDescending(c => c.LastSeenAtUtc)
                .Select(c => (DateTime?)c.LastSeenAtUtc)
                .FirstOrDefaultAsync();

            if (newestSeen is null) return ConnectionState.NotConnected;

            var age = DateTime.UtcNow - newestSeen.Value;

            if (age < TimeSpan.FromSeconds(45)) return ConnectionState.Connected;
            if (age < TimeSpan.FromMinutes(2)) return ConnectionState.Unsure;

            return ConnectionState.NotConnected;
        }
    }
}
