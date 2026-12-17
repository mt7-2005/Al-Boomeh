using Al_BoomehServices.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Al_BoomehServices.Interfaces
{
    public interface IUserConnectionService
    {
        Task AddUserConnection(UserConnectionDto connectionDto);
        Task DeleteUserConnection(string connectionId);
    }
}
