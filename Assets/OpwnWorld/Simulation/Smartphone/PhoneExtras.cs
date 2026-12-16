using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    // Everything the phone apps beyond the first ones remember (chats, Pixy, orders, notices, music, photos).
    // Only public fields with safe defaults: an older save simply has none of it. See Docs/CELULAR.md.

    // ------------------------------------------------------------------ messages

    public class ChatLine
    {
        public long day;
        public bool mine;
        public string who = "";
        public string text = "";
    }

    /// <summary>Something a group member posted that waits for the player's answer.</summary>
    public class ChatPrompt
    {
        public string kind = "";               // birthday | news | support | party | gossip
        public string fromId = "", aboutId = "";
        public string text = "";
        public long day;
    }

    /// <summary>A conversation: one contact ("dm") or a group created by the player's situation ("group").</summary>
    public class ChatThread
    {
        public string id = "", kind = "dm", title = "";
        public List<string> memberIds = new List<string>();
        public List<ChatLine> lines = new List<ChatLine>();
        public int unread;
        public long lastDay;
        public long talkDay = -1;              // day of the player's last messages and how many they sent that day
        public int talkCount;
        public ChatPrompt prompt;
    }

    // ------------------------------------------------------------------ Pixy

    public class PixyComment
    {
        public string authorId = "", name = "", text = "", tone = "";   // tone: kind | funny | mean
    }

    public class PixyPost
    {
        public string id = "", authorId = "", authorName = "", kind = "", text = "", tasteId = "";   // authorId "" = the player
        public long day;
        public int likes;
        public bool likedByMe, commentedByMe, seen;
        public float quality;
        public List<PixyComment> comments = new List<PixyComment>();
    }

    // ------------------------------------------------------------------ orders and rides

    public class DeliveryOrder
    {
        public string id = "", kind = "food";  // food | shop
        public string businessId = "", placeId = "", itemId = "", itemName = "";
        public string status = "";             // preparing | shipped | onway | delivered | cancelled
        public double price, fee;
        public long placedAt, shipAt, arriveAt;
        public bool delayed;
    }

    public class RideRecord
    {
        public long day;
        public string fromName = "", toName = "";
        public int minutes;
        public double price;
    }

    // ------------------------------------------------------------------ notices, reminders

    public class PhoneNotice
    {
        public long day;
        public int minute;
        public string kind = "", title = "", text = "";
        public bool read;
    }

    public class Reminder
    {
        public long day;
        public string text = "";
    }

    // ------------------------------------------------------------------ music and photos

    public class MusicState
    {
        public string style = "";
        public long startedAt, playingUntil;
        public bool subscribed;
        public long chargedSeason = -1;
        public int sessions;
    }

    public class Photo
    {
        public string id = "", kind = "", placeId = "", placeName = "", caption = "";
        public long day;
        public List<string> withIds = new List<string>();
        public List<string> sentTo = new List<string>();
        public long lastViewed = -100000;
        public bool posted;
    }

    public class PhoneExtras
    {
        // messages
        public List<ChatThread> threads = new List<ChatThread>();
        public List<string> chatDone = new List<string>();        // group events already brought up ("bday:id:year")

        // Pixy
        public List<PixyPost> feed = new List<PixyPost>();
        public List<PixyPost> mine = new List<PixyPost>();
        public int postSeq;
        public long feedScanDay = -1;
        public List<string> feedDone = new List<string>();        // facts already turned into posts ("npc:day:size")
        public long postsDay = -1;
        public int postsToday;
        public List<string> postKindsToday = new List<string>();
        public List<long> postedLog = new List<long>();           // log entries already told as achievements (their minute)

        // orders and rides
        public List<DeliveryOrder> orders = new List<DeliveryOrder>();
        public int orderSeq;
        public List<RideRecord> rides = new List<RideRecord>();
        public int ridesTaken;

        // notices and calendar
        public List<PhoneNotice> notices = new List<PhoneNotice>();
        public List<Reminder> reminders = new List<Reminder>();
        public int lastEcoPhase = -1;
        public List<string> knownBusinesses = new List<string>();

        // music and photos
        public MusicState music = new MusicState();
        public List<Photo> photos = new List<Photo>();
        public List<string> photoDone = new List<string>();       // moments already photographed ("job", "wedding", "inv:id"...)
        public string lastDistrict = "";
        public int lastEduLevel = -1, lastCourses = -1;
        public int photoSeq;
        public long photosDay = -1;
        public int photosToday;

        public long lastTick = -1;
    }
}
