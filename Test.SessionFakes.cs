using System;
using Steamworks;
using NuclearOption.Networking;
using Mirage.SteamworksSocket;
namespace BepInEx
{
    [AttributeUsage(AttributeTargets.Class,AllowMultiple=true)]
    public class BepInIncompatibility:Attribute {public BepInIncompatibility(string id){}}
}
namespace Steamworks
{
    public class CSteamID {public bool IsValid(){return true;}}
    public static class SteamUser
    {
        public static CSteamID Owner=new CSteamID();
        public static CSteamID GetSteamID(){return Owner;}
    }
    public enum EFriendFlags {k_EFriendFlagImmediate}
    public static class SteamUtils {public static uint Clock=1000;public static uint GetServerRealTime(){return Clock;}}
    public static class SteamFriends
    {
        public static string Data;
        public static bool HasFriend(CSteamID id,EFriendFlags flags){return id==SteamUser.Owner;}
        public static string GetFriendRichPresence(CSteamID id,string k){return Data;}
        public static bool SetRichPresence(string k,string value){Data=value;return true;}
    }
}
namespace Mirage.SteamworksSocket
{
    public class SteamConnection {public CSteamID SteamID=SteamUser.Owner; public bool Disconnected;}
}
namespace NuclearOption.Networking
{
    public class NetworkManagerNuclearOption:UnityEngine.Object
    {
        public static NetworkManagerNuclearOption i;
        public Endpoint Server=new Endpoint(),Client=new Endpoint();
    }
    public class Endpoint:UnityEngine.Object
    {
        public bool Active=true, IsConnected=true, IsHost=true;
        public Peer Player=new Peer();
    }
    public class Peer {public bool IsAuthenticated=true;public object ConnectionHandle=new SteamConnection();}
}
public static class FakeSession
{
    public static void Host(){NetworkManagerNuclearOption.i=new NetworkManagerNuclearOption();}
}
