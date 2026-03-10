using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace Deneme.Models
{
    public class ChatMessage
    {
        public int Id { get; set; }
        public string UserName { get; set; }
        public string MessageContent { get; set; }
        public string GroupName { get; set; }
        public DateTime SentDate { get; set; }
    }
}