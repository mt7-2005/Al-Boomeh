using Al_BoomehDAL.Interfaces;
using Al_BoomehDAL.Models;
using Al_BoomehServices.Interfaces;
using Al_BoomehServices.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using System;

namespace Al_Boomeh.Hubs
{

    [Authorize]
    public class OrdersHub : Hub
    {
        private readonly ICurrentUser _user;
        private readonly IOrderService _orderService;
        private readonly IUserService _userService;
        private readonly AppCopy _copy;
        private readonly IUserConnectionService _connectionService;
        public OrdersHub(ICurrentUser user, IOrderService orderService, IUserService userService, AppCopy copy,IUserConnectionService connectionService)
        {
            _user = user;
            _orderService = orderService;
            _userService = userService;
            _copy = copy;
            _connectionService = connectionService;
        }
        public async Task WatchOrder(long orderId)
        {

            if (!_user.IsAuthenticated) throw new HubException("You may not watch this order.");

            if (_user.Role == User.UserRole.Customer)
            {
                var customerId = await _orderService.GetOrderOwnerId((int)orderId);

                if (customerId == null) throw new HubException("You may not watch this order.");

                var user = await _userService.GetUser((Guid)_user.UserId!);

                if (user == null) throw new HubException("You may not watch this order.");

                if (user.CustomerId != customerId) throw new HubException("You may not watch this order.");

                await Groups.AddToGroupAsync(Context.ConnectionId, $"order-{orderId}");

            }
            else if (_user.Role == User.UserRole.Admin)
            {
                await Groups.AddToGroupAsync(Context.ConnectionId, $"order-{orderId}");

            }
            else
            {
                throw new HubException("You may not watch this order.");
            }
            }

        

        public async Task WatchStore(long storeId)
        {
            if (!_user.IsAuthenticated) throw new HubException("You may not watch this store.");

            if (_user.Role == User.UserRole.Partner )
            {
                var user = await _userService.GetUser((Guid)_user.UserId!);

                if (user == null || user.StoreId != storeId)
                {
                    throw new HubException("You may not watch this store.");
                }

                await Groups.AddToGroupAsync(Context.ConnectionId, $"store-{storeId}");

            }
            else if (_user.Role == User.UserRole.Admin)
            {
                await Groups.AddToGroupAsync(Context.ConnectionId, $"store-{storeId}");

            }
            else
            {
                throw new HubException("You may not watch this store.");
            }
        }
        public override async Task OnConnectedAsync()
        {
            if (_user.UserId is not Guid userId)
            {
                throw new HubException("You must log in.");
            }

            var connection = new UserConnectionDto()
            {
                UserId = userId.ToString(),
                ConnectionId = Context.ConnectionId,
                CopyName = _copy.Name
            };


            await _connectionService.AddUserConnection(connection);

            await Groups.AddToGroupAsync(Context.ConnectionId, $"user-{connection.UserId}");

            await base.OnConnectedAsync();
        }

        public override async Task OnDisconnectedAsync(Exception? exception)
        {
            await _connectionService.DeleteUserConnection(Context.ConnectionId);

            await base.OnDisconnectedAsync(exception);
        }
    }
}
