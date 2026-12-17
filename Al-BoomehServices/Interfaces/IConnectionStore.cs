using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Al_BoomehServices.Interfaces
{
    public enum ConnectionState
    {
        Connected,
        Unsure,
        NotConnected
    }

    public interface IConnectionStore
    {
        Task<ConnectionState> GetStateAsync(string userId);
    }
}
