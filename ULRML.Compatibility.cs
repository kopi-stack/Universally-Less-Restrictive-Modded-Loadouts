using System;
using System.Collections.Generic;
using System.Linq;

namespace ULRML
{
    // Read-only observations of pack requests. Never edit a bundle, lookup table or native station.
    internal sealed class Compatibility
    {
        readonly Dictionary<string,Dictionary<int,HashSet<string>>> requests =
            new Dictionary<string,Dictionary<int,HashSet<string>>>(StringComparer.Ordinal);
        readonly Dictionary<string,Dictionary<int,HashSet<string>>> resolved =
            new Dictionary<string,Dictionary<int,HashSet<string>>>(StringComparer.Ordinal);

        static string Normal(string id)
        {
            return id.Replace("_","").Replace("-","").Replace(" ","").ToUpperInvariant();
        }
        internal void Record(string aircraft,int[] groups,string key)
        {
            if(String.IsNullOrWhiteSpace(aircraft) || String.IsNullOrWhiteSpace(key) || groups==null)return;
            Dictionary<int,HashSet<string>> targets;
            if(!requests.TryGetValue(aircraft,out targets))
                requests.Add(aircraft,targets=new Dictionary<int,HashSet<string>>());
            foreach(int group in groups)
            {
                if(group<0)continue;
                HashSet<string> choices;
                if(!targets.TryGetValue(group,out choices))
                    targets.Add(group,choices=new HashSet<string>(StringComparer.Ordinal));
                choices.Add(key);
            }
        }
        internal void Resolve(IEnumerable<string> live,Action<string,string,string,string> report)
        {
            resolved.Clear();
            if(requests.Count==0)return;
            var names=live.Where(x=>!String.IsNullOrWhiteSpace(x)).ToArray();
            var exact=new HashSet<string>(names,StringComparer.Ordinal);
            var ids=names.ToLookup(Normal,StringComparer.Ordinal);
            foreach(var pair in requests)
            {
                if(exact.Contains(pair.Key))continue;
                string token=Normal(pair.Key);
                var matches=ids[token].ToArray();
                if(token.Length==0 || matches.Length!=1)
                {
                    report("#compat",pair.Key,matches.Length==0?"absent aircraft":"ambiguous aircraft","Skipped");
                    continue;
                }
                string current=matches[0];
                Dictionary<int,HashSet<string>> targets;
                if(!resolved.TryGetValue(current,out targets))
                    resolved.Add(current,targets=new Dictionary<int,HashSet<string>>());
                foreach(var group in pair.Value)
                {
                    HashSet<string> set;
                    if(!targets.TryGetValue(group.Key,out set))
                        targets.Add(group.Key,set=new HashSet<string>(StringComparer.Ordinal));
                    set.UnionWith(group.Value);
                }
                report("#compat",pair.Key,"aircraft alias",current+" / subject to donor, station and fit checks");
            }
        }
        internal HashSet<string> At(string aircraft,int group)
        {
            Dictionary<int,HashSet<string>> groups;
            HashSet<string> keys;
            return resolved.TryGetValue(aircraft,out groups) && groups.TryGetValue(group,out keys)?keys:null;
        }
    }

    public sealed partial class Plugin
    {
        readonly Compatibility compatibility=new Compatibility();
#if !OFFLINE
        static void ObserveRequests(Blueprinter.Ops.OpAddWeaponToHardpointPayload __1)
        {
            if(!active || active.quitting || __1==null || __1.aircraft==null)return;
            try
            {
                foreach(var target in __1.aircraft)
                    if(target!=null)active.compatibility.Record(target.aircraftJsonKey,target.hardpointIndices,__1.weaponJsonKey);
            }
            catch(Exception ex){WarnOnce("Skipped legacy hardpoint request: "+ex.Message);}
        }
#endif
    }
}
