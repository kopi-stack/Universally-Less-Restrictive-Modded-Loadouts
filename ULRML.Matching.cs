using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
namespace ULRML
{
    public sealed partial class Plugin
    {
        private static Store Describe(WeaponMount w, bool bay, bool referenceOnly=false)
        {
            if (!w || !w.info || !w.prefab || String.IsNullOrEmpty(w.jsonKey) || !w.IsAllowed(false) ||
                w.turret || w.radar || w.countermeasure || w.tailHook || w.slingloadHook ||
                w.Cargo || w.Troops || w.GunAmmo || w.ammo < 1 || !Rules.Positive(w.mass)) return null;
            WeaponInfo i = w.info;
            if (i.nuclear || i.strategic || i.cargo || i.troops || i.sling || i.gun || i.energy ||
                i.jammer || i.jato || i.mountedUnit || i.hideInDisplay) return null;
            string key = w.jsonKey.ToLowerInvariant();
            if (Rules.Special(key,referenceOnly) || Rules.Any((w.mountName ?? "").ToLowerInvariant(),"nuclear","strategic","nuke")) return null;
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

        List<Store> Catalogue(List<AircraftDefinition> list,HashSet<string> duplicates,HashSet<HardpointSet> shared)
        {
            var pool=new Dictionary<string,Store>(StringComparer.Ordinal);
            var ambiguous=new HashSet<string>(book.weaponMounts.Where(w=>w).Distinct()
                .GroupBy(w=>w.jsonKey).Where(g=>g.Count()>1).Select(g=>g.Key));
            foreach(var d in list)
            {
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
            return pool.Values.OrderBy(x=>x.Key,StringComparer.Ordinal).ToList();
        }

        // Encode delimiters in IDs so different aircraft never share a config section.
        internal static string Section(string key)
        {
            return "Aircraft."+String.Concat(key.Select(c=>Char.IsLetterOrDigit(c)||c=='_'||c=='-' ? c.ToString() :
                "%"+((int)c).ToString("X4",CultureInfo.InvariantCulture)).ToArray());
        }
        bool Switch(string section,string key,bool value,string help)
        { return Config.Bind(section,key,value,help).Value; }

        Plan Build(AircraftDefinition d,HashSet<HardpointSet> shared,List<Store> catalogue,
                   WeaponMount inside,WeaponMount outside,WeaponMount large,WeaponMount cap)
        {
            string id=d.jsonKey, cfg=Section(id);
            bool mod=registered.Contains(id) || Rules.KnownVariant(id) || extraPlanes.Contains(id) ||
                (captured && !originals.Contains(id));
            bool enabled=Switch(cfg,"Enabled",true,"Disable all ULRML additions for this aircraft.");
            bool extend=Switch(cfg,"ExtendedStations",true,"Try same-role racks on heater bays, rails, auxiliary and unrecognised weapon groups.");
            var wider=Keys(Config.Bind(cfg,"SameRoleGroups","","Additional group numbers, comma-separated, or * for all eligible groups. Check clearance.").Value);
            var limits=Keys(Config.Bind(cfg,"UseStationLimitGroups","","Experimental. Exact group numbers allowed heavier weapons up to a positive declared station limit. Check clearance.").Value);
            var skip=Keys(Config.Bind(cfg,"SkipGroups","","Group numbers, comma-separated. Skip all additions on these stations.").Value);
            var profile=Policy.Mode(Config.Bind(cfg,"Profile","Inherit","Inherit, Realistic, Balanced or Unrestricted.").Value,mode);
            if(id=="F4E_Phantom" && !Switch(cfg,"TryPhantom",false,"Experimental. The Phantom validates its loadout at spawn and may remove unapproved mounts."))
            {Row(id,"-","aircraft filter","Phantom spawn validation. TryPhantom is disabled.");return null;}
            bool arms=Switch(cfg,"Weapons",true,"Offer compatible mod weapons.") && (mod || stock);
            bool ea=Switch(cfg,"Electronics",true,"Allow jammers and capacitors on powered aircraft.");
            bool relax=Switch(cfg,"OverrideRestrictions",false,"Risk of clipping or rejected saves. Relax role and common-rack rules on mod aircraft only. Other plugins retain final say.") && mod;
            bool automatic=Switch(cfg,"AutoFitRacks",false,"Evaluate larger real racks up to the configured ceilings in Balanced mode. Requires a passing fit check.") && profile==FitMode.Balanced;
            bool trial=Switch(cfg,"TrialLargerRacks",false,"Experimental. Allow one step up in round count within mass limits. Test releases offline.");
            if(profile==FitMode.Realistic){relax=false;trial=false;}
            if(profile==FitMode.Unrestricted){relax=mod;trial=true;}
            int outer=Math.Max(0,Math.Min(8,Config.Bind(cfg,"PylonMax",8,"Maximum rounds per new external weapon mount, 0-8.").Value));
            int inner=Math.Max(0,Math.Min(50,Config.Bind(cfg,"BayMax",50,"Maximum rounds per new internal weapon mount, 0-50.").Value));
            var blocked=Keys(Config.Bind(cfg,"Block","","Exact mount IDs or groupIndex:mount pairs to exclude. Comma-separated.").Value);
            var approved=Keys(Config.Bind(cfg,"ApproveLarger","","Experimental groupIndex:mount pairs. Bypasses count evidence only. Respect ceilings.").Value);
            if(profile==FitMode.Realistic){wider.Clear();limits.Clear();approved.Clear();}
            if(!enabled){Row(id,"-","disabled","");return null;}
            if(relax || trial || automatic || approved.Count!=0 || limits.Count!=0 || wider.Count!=0) Warn(id+" experimental loadouts: check bay doors, separation, saved choices and rearming before multiplayer. Third-party filters may refuse them.");
            var ac=Plane(d);
            if(!ac || !ac.weaponManager || ac.weaponManager.hardpointSets==null)
            {Row(id,"-","no standard weapon manager","");return null;}
            ea=ea && ac.GetPowerSupply();
            var plan=new Plan{Mode=profile,Definition=d,Groups=ac.weaponManager.hardpointSets};
            for(int j=0;j<plan.Groups.Length;j++)
            {
                var s=plan.Groups[j];string label=j+" "+(s==null?"":s.name);
                bool bay;float kg;
                string why=Classify(s,out bay,out kg);
                string index=j.ToString(CultureInfo.InvariantCulture);
                bool special=why==null && Rules.Extended(s.name,bay);
                if(why==null && (skip.Contains(index) || (special && !extend))) why="disabled by config";
                if(shared.Contains(s)) why="shared station object";
                if(why==null && !(bay?bays:pylons)) why="disabled by config";
                if(why!=null){Row(id,label,why,"");continue;}
                var options=new List<WeaponMount>();
                string prefix=index+":";
                bool sameRole=special || profile==FitMode.Unrestricted || wider.Contains(index) || wider.Contains("*");
                bool useLimit=limits.Contains(index) && Rules.Positive(s.massLimit);
                if(useLimit)plan.LimitGroups.Add(j);
                Func<string,bool> deny=k=>blocked.Contains(k) || blocked.Contains(prefix+k);
                var baseline=Baseline(s,bay,sameRole);
                var reasons=plan.Reasons[j]=new Dictionary<WeaponMount,string>();
                var choices=new List<KeyValuePair<Store,string>>();
                if(arms) foreach(var x in catalogue)
                {
                    var w=(WeaponMount)x.Handle;
                    if(deny(x.Key) || HasMount(s,w)) continue;
                    var match=Rules.Evaluate(x,baseline,bay,s.massLimit,bay?inner:outer,relax && !special,trial,
                        approved.Contains(prefix+x.Key),sameRole,useLimit);
                    if(match=="no anchor" || match=="limit") continue;
                    if(match=="review" && automatic)match="auto fit";
                    if(match=="review") {Row(id,label,"review only",prefix+x.Key+" x"+x.Count);continue;}
                    choices.Add(new KeyValuePair<Store,string>(x,match));
                }
                // Preserve role variety and prioritise specifically approved larger racks.
                var groups=choices.GroupBy(x=>x.Key.Kind).OrderBy(g=>g.Key,StringComparer.Ordinal)
                    .Select(g=>new Queue<KeyValuePair<Store,string>>(g.OrderByDescending(x=>approved.Contains(prefix+x.Key.Key))
                    .ThenByDescending(x=>x.Value=="match").ThenByDescending(x=>x.Key.Count))).ToList();
                while(groups.Any(q=>q.Count>0))
                foreach(var queue in groups)
                {
                    if(queue.Count==0) continue;
                    var item=queue.Dequeue();var x=item.Key;
                    options.Add((WeaponMount)x.Handle);
                    reasons[(WeaponMount)x.Handle]=item.Value;
                }
                if(ea && !special) foreach(var w in bay?new[]{inside,cap}:new[]{outside,large,cap})
                {
                    if(!w || deny(w.jsonKey) || HasMount(s,w))continue;
                    if(id=="UT_Skua" && w.jsonKey!=Cap && !relax)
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
