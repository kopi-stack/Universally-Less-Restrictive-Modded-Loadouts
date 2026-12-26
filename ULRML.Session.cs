using System;
using System.Linq;
using UnityEngine;
using System.IO;
using System.Globalization;
using System.Security.Cryptography;
using System.Collections.Generic;
using NuclearOption.Networking;
using Mirage.SteamworksSocket;
using Steamworks;

namespace ULRML
{
    public sealed partial class Plugin
    {
        const string PresenceKey="ulrml_010";
        string signature;
        bool advertised;
        float renewAt;
        object session;
        // Share a digest of the effective additions, never the user's config or files.
        string Fingerprint()
        {
            using(var stream=new MemoryStream())
            using(var writer=new BinaryWriter(stream))
            using(var hash=SHA256.Create())
            {
                writer.Write("ULRML-0.1.0");
                writer.Write(plans.Count);
                foreach(var pair in plans.OrderBy(x=>x.Key,StringComparer.Ordinal))
                {
                    writer.Write(pair.Key);
                    writer.Write(pair.Value.Added.Count);
                    foreach(var slot in pair.Value.Added.OrderBy(x=>x.Key))
                    {
                        writer.Write(slot.Key);
                        writer.Write(pair.Value.Groups[slot.Key].name);
                        writer.Write(slot.Value.Count);
                        foreach(var w in slot.Value)
                        {
                            writer.Write(w.jsonKey);writer.Write(w.ammo);writer.Write(w.mass);
                            writer.Write(((INetworkDefinition)w).LookupIndex.Value);
                        }
                    }
                }
                writer.Flush();
                return BitConverter.ToString(hash.ComputeHash(stream.ToArray())).Replace("-","");
            }
        }

        // Host opt-in includes a short-lived Steam Rich Presence marker.
        // The peer ID comes from the actual Mirage connection, never a lobby name.
        void Advertise()
        {
            if(advertised && Time.unscaledTime<renewAt) return;
            renewAt=Time.unscaledTime+20f;
            try
            {
                uint now=SteamUtils.GetServerRealTime();
                if(now==0 || !SteamFriends.SetRichPresence(PresenceKey,signature+"."+now.ToString(CultureInfo.InvariantCulture)))
                {Warn("Steam marker unavailable. Friends will keep standard options.");return;}
                advertised=true;
            }
            catch(Exception e){Warn("Steam marker unavailable: "+e.Message);}
        }
        void Withdraw()
        {
            if(!advertised)return;
            try { SteamFriends.SetRichPresence(PresenceKey,null); }
            catch(Exception e){Warn("Could not clear host marker: "+e.Message);}
            advertised=false;
        }

        bool SamePeer()
        {
            var net=NetworkManagerNuclearOption.i;
            return net && net.Client && net.Client.IsConnected && net.Client.Player!=null &&
                net.Client.Player.IsAuthenticated && object.ReferenceEquals(session,net.Client.Player);
        }
        bool Permitted()
        {
            try
            {
                var net=NetworkManagerNuclearOption.i;
                if(audit || signature==null || !net || !net.Client || !net.Client.IsConnected ||
                    net.Client.Player==null || !net.Client.Player.IsAuthenticated) return false;
                var peer=net.Client.Player;
                if(liveEdits && !object.ReferenceEquals(session,peer)) return false;
                if(net.Server && net.Server.Active && net.Client.IsHost)
                {
                    if(!hostOptIn)return false;
                    Advertise();
                    return true;
                }
                if(net.Client.IsHost || advertised) return false;
                var socket=peer.ConnectionHandle as SteamConnection;
                if(socket==null || socket.Disconnected || !socket.SteamID.IsValid() ||
                    !SteamFriends.HasFriend(socket.SteamID,EFriendFlags.k_EFriendFlagImmediate))return false;
                string marker=SteamFriends.GetFriendRichPresence(socket.SteamID,PresenceKey);
                if(String.IsNullOrEmpty(marker) || !marker.StartsWith(signature+".",StringComparison.Ordinal))return false;
                uint stamp;
                if(!UInt32.TryParse(marker.Substring(signature.Length+1),NumberStyles.None,CultureInfo.InvariantCulture,out stamp) || stamp==0)return false;
                long now=SteamUtils.GetServerRealTime();
                return now>0 && stamp<=now+5 && now-stamp<=60;
            }
            catch(Exception e){Warn("Host approval unavailable: "+e.Message);return false;}
        }

        void Apply(HardpointSet s,List<WeaponMount> options)
        {
            var edit=new Edit{Station=s,Before=s.weaponOptions,After=new List<WeaponMount>(s.weaponOptions),Added=options};
            edit.After.AddRange(options);
            edits.Add(edit);
            s.weaponOptions=edit.After;
        }
        void DisablePlan()
        {
            if(liveEdits) Logger.LogInfo("Restoring original loadout choices.");
            liveEdits=false;session=null;
            Restore(); Withdraw();
        }
        void SyncPlan()
        {
            if(!Permitted())
            {
                DisablePlan();
                if(!audit)Warn("No matching enabled host yet. Catalogue proposals only.");
                return;
            }
            if(liveEdits) return;
            try
            {
                session=NetworkManagerNuclearOption.i.Client.Player;
                foreach(var plan in plans.Values)
                foreach(var item in plan.Added)
                {
                    var s=plan.Groups[item.Key];
                    var missing=item.Value.Where(w=>w && !HasMount(s,w) && w.IsAllowed(false)).ToList();
                    if(missing.Count!=item.Value.Count)throw new InvalidOperationException("Changed option list. Rescan required.");
                    Apply(s,missing);
                }
                liveEdits=true;
                Logger.LogInfo("ULRML active for this host session. Plan "+signature);
            }
            catch {DisablePlan();dirty=true;throw;}
        }
    }
}
