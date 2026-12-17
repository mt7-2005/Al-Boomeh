using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Al_BoomehDAL.Models
{
    public class UserConnection
    {
        public int Id { get; set; }
        public string UserId { get; set; } = string.Empty;
        public string ConnectionId { get; set; } = string.Empty;
        public string CopyName { get; set; } = string.Empty;
        public DateTime LastSeenAtUtc { get; set; }
    }
}
