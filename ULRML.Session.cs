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
        const string PresenceKey="ulrml_011";
        string signature,lastScan,lastStatus;
        int proposed;
        bool everActive;
        void Status(string reason)
        {
            string status=(liveEdits?"ACTIVE":"INACTIVE")+" | "+reason+" | "+
                (liveEdits?proposed:0)+" applied, "+proposed+" proposed. Active during this run="+everActive+
                ". Plan "+(signature??"pending");
            if(lastStatus==status)return;
            lastStatus=status;
            Logger.LogInfo("ULRML "+status);
            try
            {
                string dir=Path.Combine(BepInEx.Paths.ConfigPath,"ULRML");
                Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir,"Session.txt"),status+Environment.NewLine);
            }
            catch(Exception e) { Warn("Session status unavailable: "+e.Message); }
        }
        string inactiveReason;
        bool Deny(string reason) { inactiveReason=reason;return false; }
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
                writer.Write("ULRML-"+Release+"-service2");
                writer.Write(strictNetwork);writer.Write(plans.Count);
                foreach(var pair in plans.OrderBy(x=>x.Key,StringComparer.Ordinal))
                {
                    writer.Write(pair.Key);writer.Write((int)pair.Value.Mode);
                    writer.Write(pair.Value.Added.Count);
                    foreach(var slot in pair.Value.Added.OrderBy(x=>x.Key))
                    {
                        writer.Write(slot.Key);
                        writer.Write(pair.Value.Groups[slot.Key].name??"");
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
            if(quitting || !SteamManager.ClientInitialized || Time.unscaledTime<renewAt) return;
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
            try { if(SteamManager.ClientInitialized) SteamFriends.SetRichPresence(PresenceKey,null); }
            catch(Exception e){Warn("Could not clear host marker: "+e.Message);}
            advertised=false;renewAt=0;
        }

        static bool Dedicated(NuclearOption.Networking.NetworkManagerNuclearOption net)
        {
#if OFFLINE
            return net && net.Server && net.Server.Active && !net.Client;
#else
            return UnityEngine.Application.isBatchMode && net && net.Server && net.Server.Active && (!net.Client || !net.Client.IsConnected);
#endif
        }
        bool SamePeer()
        {
            var net=NetworkManagerNuclearOption.i;
            if(Dedicated(net))return strictNetwork && hostOptIn && object.ReferenceEquals(session,net.Server);
            return net && net.Client && net.Client.IsConnected && net.Client.Player!=null &&
                net.Client.Player.IsAuthenticated && object.ReferenceEquals(session,net.Client.Player);
        }
        bool Permitted()
        {
            try
            {
                var net=NetworkManagerNuclearOption.i;
                if(quitting || audit) return Deny(quitting?"Stopping.":"AuditOnly is enabled.");
                if(signature==null) return Deny("Waiting for a successful scan.");
                if(Dedicated(net))return (hostOptIn && strictNetwork) || Deny("Dedicated hosting requires EnableWhenHosting and RequireMatchingPeers.");
                if(!net || !net.Client || !net.Client.IsConnected ||
                   net.Client.Player==null || !net.Client.Player.IsAuthenticated)
                    return Deny("Waiting for a connected player.");
                var peer=net.Client.Player;
                if(liveEdits && !object.ReferenceEquals(session,peer)) return Deny("Player changed.");
                if(net.Server && net.Server.Active && net.Client.IsHost)
                {
                    if(!hostOptIn)return Deny("Local host disabled. Set [Session] EnableWhenHosting = true in ulrml.loadouts.cfg and restart for solo or hosting.");
                    if(!strictNetwork)Advertise();
                    return true;
                }
#if !OFFLINE
                if(strictNetwork)return Fit.Multiplayer.Matched(signature) || Deny("Waiting for matching ULRML server.");
#endif
                if(net.Client.IsHost || advertised || !SteamManager.ClientInitialized) return Deny("Waiting for Steam or a local host.");
                var socket=peer.ConnectionHandle as SteamConnection;
                if(socket==null || socket.Disconnected || !socket.SteamID.IsValid() ||
                    !SteamFriends.HasFriend(socket.SteamID,EFriendFlags.k_EFriendFlagImmediate))return Deny("No supported Steam friend host.");
                string marker=SteamFriends.GetFriendRichPresence(socket.SteamID,PresenceKey);
                if(String.IsNullOrEmpty(marker))return Deny("No host approval visible.");
                if(!marker.StartsWith(signature+".",StringComparison.Ordinal))return Deny("Host plan differs. Compare versions, packs and config.");
                uint stamp;
                if(!UInt32.TryParse(marker.Substring(signature.Length+1),NumberStyles.None,CultureInfo.InvariantCulture,out stamp) || stamp==0)return Deny("Invalid host approval.");
                long now=SteamUtils.GetServerRealTime();
                return (now>0 && stamp<=now+5 && now-stamp<=60) || Deny("Stale host approval.");
            }
            catch(Exception e){Warn("Host approval unavailable: "+e.Message);return Deny("Host approval check failed.");}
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
            if(liveEdits)TrackLists(false);
            liveEdits=false;session=null;
            Restore(); Withdraw();
        }
        void SyncPlan()
        {
            if(!Permitted())
            {
                DisablePlan();
                Status(inactiveReason);
                return;
            }
            if(liveEdits) return;
            try
            {
                var net=NetworkManagerNuclearOption.i;
                session=Dedicated(net)?(object)net.Server:net.Client.Player;
                foreach(var plan in plans.Values)
                foreach(var item in plan.Added)
                {
                    var s=plan.Groups[item.Key];
                    var missing=item.Value.Where(w=>w && !HasMount(s,w) && w.IsAllowed(false)).ToList();
                    if(missing.Count!=item.Value.Count)
                    {
                        DisablePlan();dirty=true;Status("Options changed. Rescanning.");return;
                    }
                    Apply(s,missing);
                }
                liveEdits=true;TrackLists(true);everActive=true;
                Status("ULRML active for this host session.");
            }
            catch {DisablePlan();dirty=true;Status("Options changed. Rescanning.");throw;}
        }
    }
}
