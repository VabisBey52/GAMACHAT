using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace Deneme.Models
{
    public class ChatRoom
    {
        public int RoomId { get; set; }
        public string RoomName { get; set; }
        public string Password { get; set; }
    }
}