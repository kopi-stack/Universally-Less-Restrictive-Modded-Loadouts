using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
namespace ULRML
{
    public sealed partial class Plugin
    {
        // In SAMs for Aircraft these are missile IDs, not radar equipment. Never strip
        // "radar" from arbitrary pack names or let an unknown suffix bypass Special().
        internal static bool ConventionalSam(string key,int count)
        {
            const string first="air_tyen_sam_radar1_", second="air_tyen_sam_radar2_";
            if(!key.StartsWith(first,StringComparison.Ordinal) && !key.StartsWith(second,StringComparison.Ordinal))return false;
            switch(key.Substring(first.Length))
            {
                case "single":case "single_internal":return count==1;
                case "double":case "double_internal":case "double_compact":return count==2;
                case "triple":return count==3 && key.StartsWith(first,StringComparison.Ordinal);
                default:return false;
            }
        }
        internal static Store Describe(WeaponMount w, bool bay, bool referenceOnly=false)
        {
            if (!w || !w.info || !w.prefab || String.IsNullOrEmpty(w.jsonKey) || !w.IsAllowed(false) ||
                w.turret || w.radar || w.countermeasure || w.tailHook || w.slingloadHook ||
                w.Cargo || w.Troops || w.GunAmmo || w.ammo < 1 || !Rules.Positive(w.mass)) return null;
            WeaponInfo i = w.info;
            if (i.nuclear || i.strategic || i.cargo || i.troops || i.sling || i.gun || i.energy ||
                i.jammer || i.jato || i.mountedUnit || i.hideInDisplay) return null;
            string key = w.jsonKey.ToLowerInvariant();
            bool knownSam=i.missile && !i.bomb && !i.glideBomb && ConventionalSam(key,w.ammo);
            if ((!knownSam && Rules.Special(key,referenceOnly)) || Rules.Any((w.mountName ?? "").ToLowerInvariant(),"nuclear","strategic","nuke")) return null;
            if(referenceOnly && (bay ? key.Contains("external") : Rules.Any(key,"internal","_bay","_int_","_sidebay","_mainbay"))) return null;
            string kind = Rules.Kind(key,i.bomb || i.glideBomb,i.missile);
            if (kind.Length == 0 && i.missile) kind="missile";
            if (kind.Length == 0) return null;
            return new Store { Key=w.jsonKey, Handle=w, Kg=w.mass, Count=w.ammo, Kind=kind, Inside=bay };
        }
        private bool Candidate(Store s)
        {
            if (omitStores.Contains(s.Key)) return false;
            string key=s.Key.ToLowerInvariant();
            if (key.StartsWith("air_tyen_",StringComparison.Ordinal) && !legacy) return false;
            if (!allowStock && !registeredWeapons.Contains(s.Key) && !(captured && !originalWeapons.Contains(s.Key)) &&
                !extraStores.Contains(s.Key)) return false;
            WeaponMount mount = (WeaponMount)s.Handle, indexed;
            int? id = ((INetworkDefinition)mount).LookupIndex;
            if (!id.HasValue || id.Value < 0 || id.Value >= book.IndexLookup.Count ||
                !object.ReferenceEquals(book.IndexLookup[id.Value],mount) ||
                !Encyclopedia.WeaponLookup.TryGetValue(s.Key,out indexed) || indexed != mount) return false;
            bool internalName = Rules.Any(key,"internal","_bay","_int_","_inboardbay");
            return s.Inside ? !key.Contains("external") : !internalName;
        }
        private static List<Store> Baseline(HardpointSet set,bool bay,bool extended=false)
        {
            var found = new List<Store>();
            foreach (var w in set.weaponOptions)
            {
                Store s = Describe(w,bay,extended);
                if (s != null) found.Add(s);
            }
            return found;
        }

        System.Collections.IEnumerator CollectDonors(List<AircraftDefinition> list,HashSet<string> duplicates,
            HashSet<HardpointSet> shared,Dictionary<string,Store> pool)
        {
            var frame=System.Diagnostics.Stopwatch.StartNew();
            var ambiguous=new HashSet<string>(book.weaponMounts.Where(w=>w).Distinct()
                .GroupBy(w=>w.jsonKey).Where(g=>g.Count()>1).Select(g=>g.Key));
            foreach(var d in list)
            {
                if(frame.ElapsedMilliseconds>=2){yield return null;frame.Restart();}
                if(CatalogueStale())yield break;
                if(duplicates.Contains(d.jsonKey)) continue;
                try
                {
                    var ac=Plane(d);
                    if(!ac || !ac.weaponManager || ac.weaponManager.hardpointSets==null) continue;
                    foreach(var s in ac.weaponManager.hardpointSets)
                    {
                        bool bay;float kg;
                        if(shared.Contains(s) || Classify(s,out bay,out kg)!=null) continue;
                        var baseline=Baseline(s,bay);
                        foreach(var item in baseline)
                        {
                            if(!Candidate(item) || ambiguous.Contains(item.Key) || !Screen((WeaponMount)item.Handle) ||
                               (s.massLimit>0 && item.Kg>s.massLimit+0.01f)) continue;
                            string id=(bay?"B":"P")+item.Key;
                            Store rack;
                            if(!pool.TryGetValue(id,out rack)) pool.Add(id,rack=item);
                            foreach(var other in baseline)
                                if(other.Key!=item.Key && other.Kind==item.Kind) rack.Shared.Add(other.Key);
                        }
                    }
                }
                catch(Exception e){Warn("Donor "+d.jsonKey+": "+e.Message);}
            }
        }

        // Encode delimiters in IDs so different aircraft never share a config section.
        internal static string Section(string key)
        {
            return "Aircraft."+String.Concat(key.Select(c=>Char.IsLetterOrDigit(c)||c=='_'||c=='-' ? c.ToString() :
                "%"+((int)c).ToString("X4",CultureInfo.InvariantCulture)).ToArray());
        }
        bool Switch(string section,string key,bool value,string help)
        { return Config.Bind(section,key,value,help).Value; }

        static bool Blocked(HashSet<string> blocks,string prefix,string key)
        {
            return blocks.Count>0 && (blocks.Contains(key) || blocks.Contains(prefix+key));
        }

        internal struct RackChoice
        {
            internal Store Rack;
            internal bool Approved,Requested;
            internal string Reason;
        }

        // Take one candidate from each role in turn. Stable ordering preserves the
        // catalogue's ID order for ties, including when peers load packs differently.
        internal static IEnumerable<RackChoice> Ranked(List<RackChoice> choices)
        {
            if(choices.Count==0)yield break;
            var groups=choices.GroupBy(x=>x.Rack.Kind).OrderBy(g=>g.Key,StringComparer.Ordinal)
                .Select(g=>g.OrderByDescending(x=>x.Approved)
                    .ThenByDescending(x=>x.Requested)
                    .ThenByDescending(x=>x.Reason=="match")
                    .ThenByDescending(x=>x.Rack.Count).ToArray()).ToList();
            int rounds=groups.Max(g=>g.Length);
            for(int i=0;i<rounds;i++)
                foreach(var group in groups)
                    if(i<group.Length)yield return group[i];
        }

        Plan Build(AircraftDefinition d,HashSet<HardpointSet> shared,ILookup<bool,Store> catalogue,
                   WeaponMount inside,WeaponMount outside,WeaponMount large,WeaponMount cap)
        {
            string id=d.jsonKey;
            var settings=ReadAircraftSettings(id);
            if(settings==null)return null;
            var ac=Plane(d);
            if(!ac || !ac.weaponManager || ac.weaponManager.hardpointSets==null)
            {Row(id,"-","no standard weapon manager","");return null;}
            bool ea=settings.Electronics && ac.GetPowerSupply();
            if(settings.Automatic && settings.Arms)Warn("AutoFitRacks enabled for Balanced aircraft. Test larger racks for door clearance, release and rearming.");
            var electronics=ea ? new[]{outside,large,cap} : null;
            var internalElectronics=ea ? new[]{inside,cap} : null;
            var plan=new Plan{Mode=settings.Profile,Definition=d,Groups=ac.weaponManager.hardpointSets};
            for(int j=0;j<plan.Groups.Length;j++)
            {
                var s=plan.Groups[j];string label=j+" "+(s==null?"":s.name);
                bool bay;float kg;
                string why=Classify(s,out bay,out kg);
                string index=j.ToString(CultureInfo.InvariantCulture);
                bool special=why==null && Rules.Extended(s.name,bay);
                if(why==null && (settings.Skip.Contains(index) || (special && !settings.Extended))) why="disabled by config";
                if(shared.Contains(s)) why="shared station object";
                if(why==null && !(bay?bays:pylons)) why="disabled by config";
                if(why!=null){Row(id,label,why,"");continue;}
                var options=new List<WeaponMount>();
                string prefix=index+":";
                bool sameRole=special || settings.Profile==FitMode.Unrestricted || settings.Wider.Contains(index) || settings.Wider.Contains("*");
                bool useLimit=settings.Limits.Contains(index) && Rules.Positive(s.massLimit);
                if(useLimit)plan.LimitGroups.Add(j);
                var existing=new HashSet<string>(s.weaponOptions.Where(w=>w).Select(w=>w.jsonKey),StringComparer.Ordinal);
                var baseline=Baseline(s,bay,sameRole);
                var reasons=plan.Reasons[j]=new Dictionary<WeaponMount,string>();
                if(settings.Arms && baseline.Count!=0)
                {
                    var requested=compatibility.At(id,j);
                    var choices=new List<RackChoice>();
                    foreach(var rack in catalogue[bay])
                    {
                        if(existing.Contains(rack.Key) || Blocked(settings.Blocked,prefix,rack.Key))continue;
                        bool permit=settings.Approved.Count>0 && settings.Approved.Contains(prefix+rack.Key);
                        bool alias=requested!=null && requested.Contains(rack.Key);
                        var match=Rules.Evaluate(rack,baseline,bay,s.massLimit,bay?settings.BayMax:settings.PylonMax,
                            settings.Relax && !special,settings.Trial,permit,sameRole,useLimit);
                        // A named, evidenced donor may use the same-role route in Balanced.
                        // Do not widen trial sizes, reference mass or the strict profile.
                        if(alias && match=="no anchor" && settings.Profile==FitMode.Balanced && !special)
                        {
                            if(Rules.Evaluate(rack,baseline,bay,s.massLimit,bay?settings.BayMax:settings.PylonMax,
                                false,false,false,true,false)=="same role")match="same role";
                        }
                        if(match=="no anchor" || match=="limit")continue;
                        if(match=="review" && !settings.Automatic)
                        {
                            Row(id,label,"review only",prefix+rack.Key+" x"+rack.Count);
                            continue;
                        }
                        choices.Add(new RackChoice{Rack=rack,Approved=permit,Requested=alias,
                            Reason=(alias?"compatibility / ":"")+(match=="review"?"auto fit":match)});
                    }
                    foreach(var item in Ranked(choices))
                    {
                        var mount=(WeaponMount)item.Rack.Handle;
                        options.Add(mount);
                        reasons[mount]=item.Reason;
                    }
                }
                if(ea && !special) foreach(var w in bay?internalElectronics:electronics)
                {
                    if(!w || existing.Contains(w.jsonKey) || Blocked(settings.Blocked,prefix,w.jsonKey))continue;
                    if(id=="UT_Skua" && w.jsonKey!=Cap && !settings.Relax)
                    {Row(id,label,"Undertow filter",w.jsonKey);continue;}
                    if(!Fits(w,s,kg,respectMass))continue;
                    options.Add(w);
                    reasons[w]="equipment";
                }
                if(options.Count>0)plan.Added.Add(j,options);
                plan.Notes[j]=(bay?"bay":"pylon")+", original max rounds "+
                    (baseline.Count==0?0:baseline.Max(x=>x.Count))+", reference kg "+kg.ToString(CultureInfo.InvariantCulture)+
                    ", station kg "+(s.massLimit>0?s.massLimit.ToString(CultureInfo.InvariantCulture):"unspecified")+
                    (special?", extended":sameRole?", same role":"")+(useLimit?", station limit enabled":"");
            }
            return plan;
        }
    }
}
