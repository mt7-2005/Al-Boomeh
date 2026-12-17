using Al_BoomehDAL.Models;
using Microsoft.EntityFrameworkCore;

namespace Al_Boomeh.Hubs
{

    public class ConnectionHeartbeat : BackgroundService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly AppCopy _appCopy;

        public ConnectionHeartbeat(IServiceScopeFactory scopeFactory, AppCopy appCopy)
        {
            _scopeFactory = scopeFactory;
            _appCopy = appCopy;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            using var timer = new PeriodicTimer(TimeSpan.FromSeconds(30));

            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                using var scope = _scopeFactory.CreateScope();
                var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

                await context.UserConnections
                    .Where(c => c.CopyName == _appCopy.Name)
                    .ExecuteUpdateAsync(s => s.SetProperty(c => c.LastSeenAtUtc, DateTime.UtcNow), stoppingToken);
            }
        }
    }
}
