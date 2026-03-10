using Deneme.Models;
using Microsoft.AspNet.SignalR;
using Microsoft.AspNet.SignalR.Hubs;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Deneme
{
    public class UserInfo
    {
        public string Name { get; set; }
        public string Group { get; set; }
        public string Avatar { get; set; } // Kullanıcının o anki avatarını burada tutalım
    }

    [HubName("chatHub")]
    public class ChatHub : Hub
    {
        private static readonly Dictionary<string, UserInfo> Users = new Dictionary<string, UserInfo>();
        private static readonly Dictionary<string, string> GroupPasswords = new Dictionary<string, string> { { "Genel", "" } };

        // 1. ODA DEĞİŞTİRME VE GİRİŞ (Avatar Parametresi Eklendi)
        public async Task JoinGroup(string groupName, string userName, string providedPassword, string avatarBase64)
        {
            try
            {
                string cid = Context.ConnectionId;
                using (var db = new GAMACHATEntities1())
                {
                    var room = db.ChatRooms.FirstOrDefault(r => r.RoomName == groupName);

                    if (room == null && groupName != "Genel")
                    {
                        Clients.Caller.onJoinError("Oda veritabanında bulunamadı!");
                        return;
                    }

                    if (room != null && !string.IsNullOrEmpty(room.Password) && room.Password != providedPassword)
                    {
                        Clients.Caller.onJoinError("Hatalı oda şifresi!");
                        return;
                    }

                    // --- Aynı İsim Kontrolü ---
                    bool isNameTaken = Users.Any(x => x.Value.Name.Equals(userName, StringComparison.OrdinalIgnoreCase)
                                               && x.Key != cid && x.Value.Group == groupName);

                    if (isNameTaken)
                    {
                        Clients.Caller.onJoinError("Bu kullanıcı adı bu odada zaten aktif!");
                        return;
                    }

                    // --- Temizlik ve Kayıt ---
                    string oldGroup = Users.ContainsKey(cid) ? Users[cid].Group : null;
                    if (!string.IsNullOrEmpty(oldGroup) && oldGroup != groupName)
                    {
                        await Groups.Remove(cid, oldGroup);
                    }

                    await Groups.Add(cid, groupName);
                    // Kullanıcı bilgilerine avatarı da ekliyoruz
                    Users[cid] = new UserInfo { Name = userName, Group = groupName, Avatar = avatarBase64 };

                    Clients.Caller.onJoinSuccess(groupName);

                    // Geçmiş Mesajları Gönder (UsersAvatar sütununu kullanarak)
                    var history = db.ChatMessages
                                    .Where(m => m.GroupName == groupName)
                                    .OrderByDescending(m => m.SentDate)
                                    .Take(50).ToList();
                    history.Reverse();

                    foreach (var m in history)
                    {
                        string saatBilgisi = m.SentDate.HasValue ? m.SentDate.Value.ToString("HH:mm") : "";
                        // DB'den gelen UsersAvatar verisini gönderiyoruz
                        Clients.Caller.receiveMessage(m.UserName, m.MessageContent, m.GroupName, saatBilgisi, m.UserAvatar);
                    }

                    if (!string.IsNullOrEmpty(oldGroup) && oldGroup != groupName) UpdateGroupUserList(oldGroup);
                    UpdateGroupUserList(groupName);

                    Clients.Group(groupName).receiveMessage("Sistem", $"{userName} odaya giriş yaptı.", groupName, DateTime.Now.ToString("HH:mm"), null);
                }
            }
            catch (Exception ex)
            {
                Clients.Caller.onJoinError("Sunucu Hatası: " + ex.Message);
            }
        }

        // 2. MESAJ GÖNDERME
        public void SendMessageToGroup(string groupName, string user, string message, string avatarBase64)
        {
            try
            {
                var now = DateTime.Now;
                using (var db = new GAMACHATEntities1())
                {
                    db.ChatMessages.Add(new ChatMessages
                    {
                        UserName = user,
                        MessageContent = message,
                        GroupName = groupName,
                        SentDate = now,
                        UserAvatar = avatarBase64 // Veritabanındaki kolon adınla (UsersAvatar) eşitledim
                    });
                    db.SaveChanges();
                }

                // Saati formatlıyoruz
                string timeStr = now.ToString("HH:mm");

                // Tüm gruba (kendin dahil) geri gönderiyoruz
                Clients.Group(groupName).receiveMessage(user, message, groupName, timeStr, avatarBase64);
            }
            catch (Exception ex)
            {
                // Bir hata olursa en azından sistem mesajı olarak görelim
                Clients.Caller.receiveMessage("Sistem", "Hata oluştu: " + ex.Message, groupName, "00:00", null);
            }
        }

        public void SendTyping(string groupName, string user)
        {
            Clients.OthersInGroup(groupName).isTyping(user);
        }

        public void MessageSeen(string groupName, string userName)
        {
            // Odadaki diğer kişilere bu kullanıcının mesajları gördüğünü bildir
            Clients.OthersInGroup(groupName).onMessageSeen(userName);
        }
        public async Task CreatePrivateGroup(string groupName, string password)
        {
            using (var db = new GAMACHATEntities1())
            {
                if (!db.ChatRooms.Any(r => r.RoomName == groupName))
                {
                    db.ChatRooms.Add(new ChatRooms
                    {
                        RoomName = groupName,
                        Password = password,
                        CreatedDate = DateTime.Now
                    });
                    db.SaveChanges();
                    Clients.All.onGroupCreated(groupName);
                }
            }
        }

        public void LoadRooms()
        {
            using (var db = new GAMACHATEntities1())
            {
                var rooms = db.ChatRooms.Select(r => r.RoomName).ToList();

                // Odaları ve içindeki kişi sayılarını birleştiriyoruz
                var roomData = rooms.Select(r => new {
                    Name = r,
                    Count = Users.Values.Count(u => u.Group == r)
                }).ToList();

                Clients.Caller.getRooms(roomData);
            }
        }

        public override Task OnDisconnected(bool stopCalled)
        {
            if (Users.ContainsKey(Context.ConnectionId))
            {
                var info = Users[Context.ConnectionId];
                Users.Remove(Context.ConnectionId);
                UpdateGroupUserList(info.Group);
            }
            return base.OnDisconnected(stopCalled);
        }

        private void UpdateGroupUserList(string groupName)
        {
            var users = Users.Values.Where(u => u.Group == groupName).Select(u => u.Name).Distinct().OrderBy(n => n).ToList();
            Clients.Group(groupName).updateUserList(users);
        }
    }
}