using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.IO;
using BepInEx;
using HarmonyLib;
using UnityEngine;

[assembly: AssemblyTitle("Universally Less Restrictive Modded Loadouts")]
[assembly: AssemblyVersion(ULRML.Plugin.Release+".0")]
[assembly: AssemblyFileVersion(ULRML.Plugin.Release+".0")]

namespace ULRML
{
    [BepInPlugin(Id,"Universally Less Restrictive Modded Loadouts",Release)]
    [BepInIncompatibility("MoreLoadouts")]
    [BepInIncompatibility("local.universalea.loadouts")]
    [BepInIncompatibility("local.mwcma.compatibility")]
    [BepInDependency("com.nikkorap.blueprinter","2.2.2")]
    public sealed partial class Plugin : BaseUnityPlugin
    {
        internal const string Release="0.6.0";
        const string Id="ulrml.loadouts";
        const string Cap="P220_capPack", Internal="Aryx_SmallJammingPod_Internal",
            External="Aryx_SmallJammingPod", Full="JammingPod1";
        static Plugin active;
        bool quitting;
        readonly HashSet<string> rejected=new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> originals = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> originalWeapons = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> registered = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> registeredWeapons = new HashSet<string>(StringComparer.Ordinal);
        bool captured,dirty,hostOptIn,stock,legacy,liveEdits;
        int capOptions;
        HashSet<string> omitStores,extraPlanes,extraStores;
        Harmony patches;
        bool audit, bays, pylons, caps, full, respectMass, ready;
        HashSet<string> exclude;
        float next, settle, start;
        Encyclopedia book;
        int aircraft=-1, weapons=-1, indices=-1;
        bool pending;
        readonly Dictionary<string,Plan> plans=new Dictionary<string,Plan>(StringComparer.Ordinal);
        readonly List<Edit> edits=new List<Edit>();
        readonly HashSet<string> warnings=new HashSet<string>();
        readonly List<string> rows=new List<string>();
        [ThreadStatic] static Stack<Plan> ai;

        sealed class Edit
        {
            internal HardpointSet Station;
            internal List<WeaponMount> Before,After,Added;
        }
        internal sealed class Plan
        {
            internal FitMode Mode;
            internal Dictionary<int,string> Notes=new Dictionary<int,string>();
            internal Dictionary<int,Dictionary<WeaponMount,string>> Reasons=new Dictionary<int,Dictionary<WeaponMount,string>>();
            internal AircraftDefinition Definition;
            internal HardpointSet[] Groups;
            internal Dictionary<int,List<WeaponMount>> Added=new Dictionary<int,List<WeaponMount>>();
            internal HashSet<int> LimitGroups=new HashSet<int>();
        }

        FitMode mode;
        bool allowStock,strictNetwork,allowAI;
        System.Collections.IEnumerator fitting;
        int candidateCount,definitionCount;
        float settleAgain;
        partial void RegisterSources();
        partial void ConfigureRuntime();
        partial void StartRuntime();
        partial void StopRuntime();
        readonly System.Diagnostics.Stopwatch stepTimer=new System.Diagnostics.Stopwatch();
        readonly System.Diagnostics.Stopwatch scanTimer=new System.Diagnostics.Stopwatch();
        long longestSlice;
        int slowSlices;
        partial void TrackLists(bool enabled);
        bool LoadSettings()
        {
            if (!Config.Bind("General","Enabled",true,"Enable at startup.").Value) return false;
            UpgradeRackDefaults();
            audit=Config.Bind("General","AuditOnly",false,"Report proposed changes only. Restart after editing settings.").Value;
            bays=Config.Bind("Stations","InternalBays",true,"Add internal equipment to compatible weapons bays.").Value;
            pylons=Config.Bind("Stations","ExternalPylons",true,"Add external equipment to compatible pylons.").Value;
            caps=Config.Bind("Equipment","Capacitor",true,"Use the Primrose capacitor if both of its hooks are detected.").Value;
            full=Config.Bind("Equipment","FullSizeExternalJammer",true,"Also offer the stock JammingPod1 externally if present.").Value;
            respectMass=Config.Bind("Stations","RespectReferenceMass",true,"Bound mass by existing ordinary stores where known. The group mass limit is always checked.").Value;
            string disabled=Config.Bind("General","ExcludeAircraft","","Comma-separated, case-sensitive aircraft IDs.").Value;
            exclude=Keys(disabled);
            hostOptIn=Config.Bind("Session","EnableWhenHosting",false,"Opt into changes as local host, including solo. Shares a time and plan hash via Steam Rich Presence. Friends need identical plans.").Value;
            stock=Config.Bind("Matching","StockWeapons",false,"Allow mod weapons on stock aircraft too. EA has its own switch per aircraft.").Value;
            legacy=Config.Bind("Matching","IncludeLegacySAMs",false,"Experimental air_tyen_ mounts from SAMs for Aircraft.").Value;
            capOptions=Math.Max(1,Math.Min(128,Config.Bind("Matching","MaxNewOptionsPerGroup",24,"Weapon choices, not rounds. 1 to 128.").Value));
            omitStores=Keys(Config.Bind("Filters","ExcludeMounts","","Comma-separated exact IDs. Blocks additions only.").Value);
            extraPlanes=Keys(Config.Bind("Filters","AdditionalModAircraft","","Exact IDs for early-loading variants.").Value);
            extraStores=Keys(Config.Bind("Filters","AdditionalModMounts","","Exact IDs for early-loading weapons.").Value);
            mode=Policy.Mode(Config.Bind("Matching","Profile","Balanced","Realistic, Balanced or Unrestricted. The last reports clipping without excluding the candidate.").Value,FitMode.Balanced);
            allowStock=Switch("Matching","IncludeStockRacks",false,"Also consider stock weapon racks as donors. StockWeapons separately controls stock recipients.");
            strictNetwork=Switch("Session","RequireMatchingPeers",false,"Experimental. Opt in on server and clients. Requires matching ULRML plans. Incompatible clients cannot join enabled hosts.");
            allowAI=Switch("Matching","AllowAI",false,"Let AI use compatible additions. Disabled in Unrestricted mode.");
            ConfigureRuntime();
            return true;
        }
        void Awake()
        {
            // BepInEx otherwise rewrites the entire per-aircraft config at each new binding.
            bool save=Config.SaveOnConfigSet;
            try
            {
                Config.SaveOnConfigSet=false;
                if(!LoadSettings())return;
                if(save)Config.Save();
            }
            finally {Config.SaveOnConfigSet=save;}
            patches=new Harmony(Id);
            try
            {
                RegisterSources();
                Patch(typeof(Encyclopedia),"AfterLoad",Type.EmptyTypes,"Capture",null,null);
                Patch(typeof(Blueprinter.Ops.EncyclopediaLoader),"AddUnit",new Type[]{typeof(Encyclopedia),typeof(UnitDefinition)},null,"AddedUnit",null);
                Patch(typeof(Blueprinter.Ops.EncyclopediaLoader),"AddWeaponMount",new Type[]{typeof(Encyclopedia),typeof(WeaponMount)},null,"AddedWeapon",null);
                if(!audit)
                {
                    // Diagnostic only. Leave the game's exception and other patches intact.
                    try { Hook(typeof(AircraftSelectionMenu),"DisplayInfo",null,null,"TraceHover"); }
                    catch(Exception e) { Warn("Hover diagnostics unavailable: "+e.Message); }
                    Hook(typeof(LoadoutSelector),"ShowHardpoints","BeforeHangar",null,null);
                    Hook(typeof(WeaponManager),"SelectAIAircraftWeapons","StartAI",null,"EndAI");
                    Hook(typeof(WeaponChecker),"GetAvailableWeaponsNonAlloc",null,"FilterAI",null);
                }
                start=Time.unscaledTime;
                active=this;
                if(!audit) StartRuntime();
                Logger.LogInfo("ULRML "+Release+" waiting for Blueprinter. AuditOnly="+audit);
            }
            catch(Exception e)
            {
                active=null; patches.UnpatchSelf();
                Logger.LogError("ULRML disabled. Hook unavailable: "+e);
            }
        }
        private static HashSet<string> Keys(string text)
        {
            return new HashSet<string>(text.Split(',').Select(s => s.Trim()).Where(s => s.Length > 0),StringComparer.Ordinal);
        }
        private void Patch(Type type,string name,Type[] args,string pre,string post,string fin)
        {
            MethodInfo method = AccessTools.DeclaredMethod(type,name,args);
            if (method == null) throw new MissingMethodException(type.FullName,name);
            HarmonyMethod prefix = pre == null ? null : new HarmonyMethod(typeof(Plugin),pre);
            if (prefix != null) prefix.priority = pre == "Capture" ? Priority.First : Priority.Last;
            patches.Patch(method,prefix,post == null ? null : new HarmonyMethod(typeof(Plugin),post),
                null,fin == null ? null : new HarmonyMethod(typeof(Plugin),fin),null);
        }
        private static void Capture(Encyclopedia __instance)
        {
            var p = active;
            if (p == null || !__instance) return;
            try
            {
                p.book = __instance;
                if (!p.captured && __instance.aircraft != null && __instance.aircraft.Count > 0 &&
                    __instance.weaponMounts != null && __instance.weaponMounts.Count > 0)
                {
                    foreach (var def in __instance.aircraft) if (def) p.originals.Add(def.jsonKey);
                    foreach (var w in __instance.weaponMounts) if (w) p.originalWeapons.Add(w.jsonKey);
                    p.captured = true;
                }
                p.dirty = true;
            }
            catch (Exception e) { p.Warn("Initial catalogue: "+e.Message); }
        }
        private static void AddedUnit(Encyclopedia __0, UnitDefinition __1)
        {
            if (active == null || !__0 || !__1) return;
            active.book = __0;
            if (__1 is AircraftDefinition) { active.registered.Add(__1.jsonKey); active.dirty = true; }
        }
        private static void AddedWeapon(Encyclopedia __0, WeaponMount __1)
        {
            if (active == null || !__0 || !__1) return;
            active.book = __0;
            active.registeredWeapons.Add(__1.jsonKey);
            active.dirty = true;
        }
        static MethodInfo Unique(Type t,string name)
        {
            return t.GetMethods(BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static|
                BindingFlags.Instance|BindingFlags.DeclaredOnly).Single(m=>m.Name==name);
        }
        static HarmonyMethod Callback(string name)
        {
            return name==null?null:new HarmonyMethod(typeof(Plugin),name);
        }
        void Hook(Type t,string name,string prefix,string postfix,string finalizer)
        {
            patches.Patch(Unique(t,name),Callback(prefix),Callback(postfix),null,Callback(finalizer),null);
        }
        static bool PrimroseHook(Type type,string method,bool prefix,string patch)
        {
            var info=Harmony.GetPatchInfo(Unique(type,method));
            if(info==null) return false;
            return (prefix?info.Prefixes:info.Postfixes).Any(p=>p.PatchMethod!=null &&
                p.PatchMethod.DeclaringType!=null && p.PatchMethod.DeclaringType.FullName=="P220Primrose.Thorn" &&
                p.PatchMethod.Name==patch);
        }
        static bool PrimroseAvailable()
        {
            try {return PrimroseHook(typeof(Hardpoint),"SpawnMount",false,"PostSpawnMount") &&
                        PrimroseHook(typeof(Hardpoint),"RemoveMount",true,"PreRemoveMount");}
            catch {return false;}
        }
        internal static void WarnOnce(string message){if(active!=null)active.Warn(message);}
        void Warn(string message)
        {
            if(warnings.Add(message)) Logger.LogWarning(message);
        }
        // In 0.35.4 DisplayInfo reads these components on the prefab root
        // when the icon and projectile are both present. Other UI paths are valid.
        internal static string HoverIssue(WeaponMount w)
        {
            if(!w || !w.info || !w.info.weaponIcon || w.info.cargo || w.info.troops ||
                !w.info.weaponPrefab) return null;
            var prefab=w.info.weaponPrefab;
            if(!prefab.GetComponent<MissileSeeker>()) return "no MissileSeeker on projectile";
            var missile=prefab.GetComponent<Missile>();
            if(!missile) return "no Missile on projectile";
            return !missile.definition ? "missing missile definition" : null;
        }

        static void TraceHover(WeaponMount __0,Exception __exception)
        {
            if(active==null || __exception==null) return;
            try
            {
                string id=__0 ? __0.jsonKey : "(empty)";
                active.Warn("Hangar DisplayInfo failed for "+Cell(id)+" ("+__exception.GetType().Name+
                    "). "+(HoverIssue(__0) ?? "Check the weapon pack and UI patches.")+
                    " ULRML active="+active.liveEdits+".");
            }
            catch { /* Never mask the original exception. */ }
        }

        bool Screen(WeaponMount w)
        {
            if(rejected.Contains(w.jsonKey)) return false;
            var why=HoverIssue(w);
            if(why==null) return true;
            rejected.Add(w.jsonKey);
            Row("#screen",w.jsonKey,"tooltip risk",why);
            return false;
        }

        // Check counts while a job is running. Never cancel in the middle of a worker accessing shapes.
        float nextOptionCheck;
        internal static bool CatalogueChanged
        {
            get
            {
                var p=active;
                if(p==null || p.quitting || p.CatalogueStale())return true;
                if(Time.unscaledTime<p.nextOptionCheck)return false;
                p.nextOptionCheck=Time.unscaledTime+2f;
                if(!p.OptionsChanged())return false;
                p.dirty=true;
                return true;
            }
        }
        INetworkDefinition[] knownIndices;
        // Some mission plugins append non-loadout entries. An unchanged prefix leaves all existing IDs valid.
        bool IndexChanged(Encyclopedia enc,bool verify=false)
        {
            var current=enc.IndexLookup;
            if(!verify && current.Count==indices)return false;
            if(knownIndices==null || current.Count<knownIndices.Length)return true;
            for(int i=0;i<knownIndices.Length;i++)
                if(!ReferenceEquals(knownIndices[i],current[i]))return true;
            if(current.Count==indices)return false;
            for(int i=knownIndices.Length;i<current.Count;i++)
                if(current[i] is AircraftDefinition || current[i] is WeaponMount)return true;
            knownIndices=current.ToArray();
            indices=current.Count;
            return false;
        }
        bool CatalogueStale()
        {
            return dirty || !book || book!=Encyclopedia.i || book.weaponMounts==null ||
                book.aircraft==null || book.IndexLookup==null || book.weaponMounts.Count!=weapons ||
                book.aircraft.Count!=aircraft || IndexChanged(book) ||
                Blueprinter.Api.CurrentState!=Blueprinter.Api.State.Ready;
        }
        readonly Dictionary<HardpointSet,WeaponMount[]> scannedOptions=new Dictionary<HardpointSet,WeaponMount[]>();
        bool OptionsChanged()
        {
            foreach(var pair in scannedOptions)
            {
                var now=pair.Key.weaponOptions;
                if(now==null || now.Count!=pair.Value.Length)return true;
                for(int i=0;i<now.Count;i++)if(!ReferenceEquals(now[i],pair.Value[i]))return true;
            }
            return false;
        }
        void Update()
        {
            if(active!=this || quitting) return;
#if !OFFLINE
            UpdateService();
#endif
            var error=System.Threading.Interlocked.Exchange(ref reportError,null);
            if(error!=null)Warn("Unable to write report: "+error);
            if(liveEdits && !SamePeer()) { DisablePlan(); Status("Waiting for a connected player."); }
            if(fitting!=null)
            {
                try
                {
                    stepTimer.Restart();
                    bool more=fitting.MoveNext();
                    long elapsed=stepTimer.ElapsedMilliseconds;
                    longestSlice=Math.Max(longestSlice,elapsed);
                    if(elapsed>=16)slowSlices++;
                    if(!more)
                    {
                        fitting=null;
                        if(Time.unscaledTime>=settleAgain)settleAgain=0;
                        if(CatalogueStale() || IndexChanged(book,true) || OptionsChanged())
                        {
                            Logger.LogInfo("Catalogue changed during fit. Keeping completed profiles and waiting for a stable catalogue.");
                            dirty=true;next=0;return;
                        }
                        FinishPlan(); SyncPlan();
                        Logger.LogInfo("Scan finished after "+scanTimer.ElapsedMilliseconds+" ms. Longest main-thread scan step "+
                            longestSlice+" ms, "+slowSlices+" steps >=16 ms. Report and activation "+(stepTimer.ElapsedMilliseconds-elapsed)+" ms.");
                    }
                }
                catch(Exception e)
                {
                    fitting=null; DisablePlan();plans.Clear();signature=null;
                    Status("Fit checks failed. Restart after reviewing LogOutput.log.");Logger.LogError(e);
                }
                return;
            }
            if(Time.unscaledTime<next) return;
            next=Time.unscaledTime+2f;
            try { Refresh(false); } catch(Exception e) { Warn("Catalogue check failed: "+e.Message); }
        }
        void Refresh(bool immediate)
        {
            if(fitting!=null)return;
            if(Blueprinter.Api.CurrentState!=Blueprinter.Api.State.Ready)
            {
                DisablePlan();ready=false;
                if(Time.unscaledTime-start>60f) Status("Waiting for Blueprinter ("+Blueprinter.Api.CurrentState+").");
                return;
            }
            var enc=Encyclopedia.i;
            if(!enc || enc.aircraft==null || enc.weaponMounts==null || enc.IndexLookup==null ||
                Encyclopedia.WeaponLookup==null || enc.aircraft.Count==0) {DisablePlan();ready=false;Status("Waiting for the game catalogue.");return;}
            // Catch other plugins that add mounts to existing lists without registering new definitions.
            if(!ready)settleAgain=Time.unscaledTime+15f;
            if(settleAgain>0 && Time.unscaledTime>=settleAgain)
            {
                settleAgain=0;
                if(!liveEdits && !everActive && OptionsChanged())dirty=true;
            }
            if(dirty || !ready || enc!=book || enc.aircraft.Count!=aircraft || enc.weaponMounts.Count!=weapons ||
                IndexChanged(enc,true))
            {
                book=enc; aircraft=enc.aircraft.Count; weapons=enc.weaponMounts.Count; indices=enc.IndexLookup.Count;
                knownIndices=enc.IndexLookup.ToArray();
                DisablePlan();dirty=false;ready=true;pending=true;settle=Time.unscaledTime+2f;
            }
            if(!pending){SyncPlan();return;}
            if(!immediate && Time.unscaledTime<settle) return;
            pending=false;
            try
            {
                DisablePlan();signature=null;proposed=0;
                scanTimer.Restart();longestSlice=0;slowSlices=0;
                fitting=Scan();
#if OFFLINE
                while(fitting.MoveNext()){}
                fitting=null;FinishPlan();SyncPlan();
#else
                Status("Checking physical fit. Original choices remain available.");
#endif
            }
            catch { fitting=null;DisablePlan();plans.Clear();signature=null;ready=false;Status("Scan failed. See LogOutput.log.");throw; }
        }
        WeaponMount Find(string key,bool enabled)
        {
            if(!enabled || omitStores.Contains(key)) {Row("#equipment",key,"disabled","");return null;}
            WeaponMount w;
            string why=null;
            if(!Encyclopedia.WeaponLookup.TryGetValue(key,out w) || !w || w.jsonKey!=key) why="missing definition";
            else if(!Screen(w)) why="unsafe tooltip metadata";
            else if(!w.IsAllowed(false) || !w.prefab || w.Cargo || w.Troops || w.turret || w.countermeasure ||
                    w.radar || w.slingloadHook || w.tailHook || !Finite(w.mass) || w.mass<0) why="invalid or disabled equipment";
            else
            {
                int? id=((INetworkDefinition)w).LookupIndex;
                if(!id.HasValue || id.Value<0 || id.Value>=book.IndexLookup.Count ||
                    !object.ReferenceEquals(book.IndexLookup[id.Value],w)) why="network index mismatch";
                else if(key==Cap)
                {
                    if(!PrimroseAvailable()) why="Primrose attach/remove hooks missing";
                }
                else if(!w.info || !w.info.jammer || !w.prefab.GetComponentInChildren<JammingPod>(true))
                    why="no verified directed jamming component";
            }
            Row("#equipment",key,why??"available",why==null?w.mass.ToString(System.Globalization.CultureInfo.InvariantCulture)+" kg":"");
            if(why!=null) {Warn(key+" skipped: "+why);return null;}
            return w;
        }
        static bool Finite(float f){return !float.IsNaN(f) && !float.IsInfinity(f);}
        internal static bool Equipment(WeaponMount w)
        {
            return w && (w.jsonKey==Cap || w.jsonKey==Internal || w.jsonKey==External || w.jsonKey==Full);
        }
        static bool Reference(WeaponMount w)
        {
            if(!w || Equipment(w) || w.turret || w.GunAmmo || w.Cargo || w.Troops || w.countermeasure ||
                w.slingloadHook || w.tailHook || w.radar || !w.info || !w.prefab || !w.IsAllowed(false)) return false;
            var i=w.info;
            return !i.energy && !i.gun && !i.troops && !i.sling && !i.cargo && !i.mountedUnit && !i.jato &&
                (i.missile || i.bomb || i.glideBomb || i.jammer);
        }
        internal static string Classify(HardpointSet s,out bool bay,out float reference)
        {
            bay=false;reference=0;
            if(s==null || s.weaponOptions==null || s.hardpoints==null ||
                s.hardpoints.Count==0) return "no usable station";
            string n=(s.name??"").ToLowerInvariant();
            if(Rules.Any(n,"gun","cannon","turret","cargo","rescue","crew","seat","passenger","sling","hook",
                "buoy","sonar","chute","tank","fuel","radome","radar","laser","countermeasure","flare",
                "chaff","equipment","troop","spine","engine","booster","defensive","defence","jammer",
                "jamming","dorsal","avionics","ecm","camera","sensor","nuclear","strategic","nuke",
                "conformal","dipping","autocannon","cabin","decoy","ammunition","door gun","tgp"))
                return "special station";
            foreach(var hp in s.hardpoints)
            {
                if(hp==null || !hp.transform || (hp.BuiltInWeapons!=null && hp.BuiltInWeapons.Length>0) ||
                  (hp.BuiltInTurrets!=null && hp.BuiltInTurrets.Length>0)) return "fixed equipment or no transform";
                if(hp.bayDoors!=null && hp.bayDoors.Length>0) bay=true;
            }
            bay |= Rules.Any(n,"bay","internal","recess");
            if(s.weaponOptions.Any(w=>w && (w.Cargo || w.Troops || w.slingloadHook || w.tailHook))) return "cargo or hook";
            if(!Finite(s.massLimit) || s.massLimit<0) return "invalid mass limit";
            bool ordinary=false,needsExample=Rules.Extended(n,bay);
            foreach(var w in s.weaponOptions)
            {
                if(!Reference(w))continue;
                ordinary=true;
                if(needsExample && Describe(w,bay,true)!=null)needsExample=false;
                if(Finite(w.mass) && w.mass>reference)reference=w.mass;
            }
            if(!ordinary)return "no ordinary weapon option";
            return needsExample ? "no conventional reference" : null;
        }
        internal static bool Fits(WeaponMount w,HardpointSet s,float reference,bool strict)
        {
            if(!w || !Finite(w.mass) || w.mass<0 || !Finite(s.massLimit) || s.massLimit<0) return false;
            if(s.massLimit>0 && w.mass>s.massLimit+0.01f) return false;
            return !strict || reference<=0 || w.mass<=reference+0.01f;
        }
        static bool HasMount(HardpointSet s,WeaponMount w)
        {
            return s.weaponOptions.Any(v=>v && v.jsonKey==w.jsonKey);
        }
        static Aircraft Plane(AircraftDefinition d)
        {
            if(!d || !d.unitPrefab) return null;
            var root=d.unitPrefab.GetComponent<Aircraft>();
            return root ? root : d.unitPrefab.GetComponentInChildren<Aircraft>(true);
        }
        System.Collections.IEnumerator Scan()
        {
            plans.Clear();rows.Clear();rejected.Clear();
            var frame=System.Diagnostics.Stopwatch.StartNew();
            rows.Add("Aircraft\tGroup\tStatus\tDetails");
            WeaponMount cap=Find(Cap,caps),inside=Find(Internal,bays),outside=Find(External,pylons),
                large=Find(Full,pylons && full);
            int count=0;
            var list=book.aircraft.Where(d=>d && !String.IsNullOrEmpty(d.jsonKey)).Distinct()
                .OrderBy(d=>d.jsonKey,StringComparer.Ordinal).ToList();
            compatibility.Resolve(list.Select(d=>d.jsonKey),Row);
            var duplicate=new HashSet<string>(list.GroupBy(d=>d.jsonKey).Where(g=>g.Count()>1).Select(g=>g.Key));
            var seen=new HashSet<HardpointSet>();var shared=new HashSet<HardpointSet>();
            foreach(var d in list)
            {
                if(frame.ElapsedMilliseconds>=2){yield return null;frame.Restart();}
                try
                {
                    var ac=Plane(d);
                    if(!ac || !ac.weaponManager || ac.weaponManager.hardpointSets==null) continue;
                    foreach(var s in ac.weaponManager.hardpointSets) if(s!=null && !seen.Add(s)) shared.Add(s);
                }
                catch(Exception e){Warn(d.jsonKey+" inspection failed: "+e.Message);}
            }
            scannedOptions.Clear();
            foreach(var set in seen)if(set.weaponOptions!=null)scannedOptions[set]=set.weaponOptions.ToArray();
            yield return null;
            if(CatalogueStale())yield break;
            var pool=new Dictionary<string,Store>(StringComparer.Ordinal);
            var donors=CollectDonors(list,duplicate,shared,pool);
            while(donors.MoveNext())yield return null;
            if(CatalogueStale())yield break;
            var catalogue=pool.Values.OrderBy(x=>x.Key,StringComparer.Ordinal).ToLookup(x=>x.Inside);
            yield return null;
            frame.Restart();
            bool auto=Config.SaveOnConfigSet;
            try
            {
                foreach(var d in list)
                {
                    if(frame.ElapsedMilliseconds>=2)
                    {
                        Config.SaveOnConfigSet=auto;
                        yield return null;
                        frame.Restart();
                    }
                    if(CatalogueStale())yield break;
                    Config.SaveOnConfigSet=false;
                    try
                    {
                        if(duplicate.Contains(d.jsonKey) || exclude.Contains(d.jsonKey))
                        {Row(d.jsonKey,"-","duplicate ID or excluded","");continue;}
                        var plan=Build(d,shared,catalogue,inside,outside,large,cap);
                        if(plan==null) continue;
                        count++;
                        if(plan.Notes.Count==0)continue;
                        plans.Add(d.jsonKey,plan);
                    }
                    catch(Exception e){Row(d.jsonKey,"-","error",e.Message);Warn(d.jsonKey+" skipped: "+e.Message);}
                }
                Config.Save();
            }
            finally {Config.SaveOnConfigSet=auto;}
            definitionCount=list.Count;candidateCount=count;
            yield return null;
#if !OFFLINE
            if(CatalogueStale() || OptionsChanged()){dirty=true;yield break;}
            nextOptionCheck=Time.unscaledTime+2f;
            var geometry=Fit.Library.Work(plans);
            while(geometry.MoveNext())yield return null;
            if(CatalogueStale() || OptionsChanged()){dirty=true;yield break;}
#endif
            var groups=FinaliseGroups();
            while(groups.MoveNext())yield return null;
        }
        void FinishPlan()
        {
            int total=plans.Values.Sum(p=>p.Added.Values.Sum(v=>v.Count));
            proposed=total;
            signature=Fingerprint();
            string summary=String.Format("ULRML: {0} definitions, {1} candidates, {2} aircraft with {3} {4} options.",
                definitionCount,candidateCount,plans.Count,total,"proposed");
            if(signature!=lastScan) Logger.LogInfo(summary);
            lastScan=signature;
            Row("#summary","-",audit?"audit":"plan",summary+" "+signature);
            string dir=Path.Combine(Paths.ConfigPath,"ULRML");
            var snapshot=rows.ToArray();
            rows.Clear();
#if OFFLINE
            WriteReport(dir,snapshot);
#else
            // Serialise immutable snapshots in scan order without blocking Unity on disk I/O.
            reportTask=reportTask.ContinueWith(_=>WriteReport(dir,snapshot),System.Threading.Tasks.TaskScheduler.Default);
            Fit.Saved.PlanCompleted();
#endif
        }
        string reportError;
#if !OFFLINE
        System.Threading.Tasks.Task reportTask=System.Threading.Tasks.Task.CompletedTask;
#endif
        void WriteReport(string dir,string[] snapshot)
        {
            try
            {
                Directory.CreateDirectory(dir);
                string file=Path.Combine(dir,"Compatibility.tsv");
                string tmp=file+"."+Guid.NewGuid().ToString("N");
                try
                {
                    File.WriteAllLines(tmp,snapshot,new System.Text.UTF8Encoding(true));
                    if(File.Exists(file))File.Replace(tmp,file,null);
                    else File.Move(tmp,file);
                }
                finally {if(File.Exists(tmp))File.Delete(tmp);}
            }
            catch(Exception e){System.Threading.Interlocked.Exchange(ref reportError,e.Message);}
        }
        static string Cell(string s)
        {
            s=(s??"").Replace('\t',' ').Replace('\r',' ').Replace('\n',' ');
            return s.Length>0 && s!="-" && "=+-@".IndexOf(s[0])>=0?"'"+s:s;
        }
        void Row(string key,string group,string status,string notes)
        {rows.Add(Cell(key)+"\t"+Cell(group)+"\t"+Cell(status)+"\t"+Cell(notes));}
        static void BeforeHangar(Aircraft ___aircraft)
        {
            var p=active;
            if(p==null || p.quitting || !___aircraft) return;
            try { p.Refresh(true);if(p.liveEdits && p.Permitted())p.Preview(___aircraft); }
            catch(Exception e) {p.Warn("Preview skipped: "+e.Message);}
        }
        Plan Resolve(Aircraft ac)
        {
            Plan plan;
            if(!ac || !ac.definition || String.IsNullOrEmpty(ac.definition.jsonKey) ||
                !plans.TryGetValue(ac.definition.jsonKey,out plan) || plan.Definition!=ac.definition) return null;
            return plan;
        }
        void Preview(Aircraft ac)
        {
            var plan=Resolve(ac);
            if(plan==null || !ac.weaponManager) return;
            var sets=ac.weaponManager.hardpointSets;
            if(sets==null || sets.Length!=plan.Groups.Length) return;
            foreach(var pair in plan.Added)
            {
                var s=sets[pair.Key];var orig=plan.Groups[pair.Key];
                if(s==null || s==orig || s.name!=orig.name) continue;
                bool b1,b2;float mass,unused;
                if(Classify(s,out b1,out mass)!=null || Classify(orig,out b2,out unused)!=null || b1!=b2) continue;
                var missing=pair.Value.Where(w=>w && HasMount(orig,w) && !HasMount(s,w) &&
                    (!Equipment(w) || ac.GetPowerSupply()) && Fits(w,s,mass,Equipment(w) ? respectMass :
                        !(plan.LimitGroups.Contains(pair.Key) && Rules.Positive(s.massLimit)))).ToList();
                if(missing.Count==0)continue;
                Apply(s,missing);
            }
        }
        // Filter only the temporary list returned to the stock AI selector. This
        // leaves normal player selection unchanged.
        static void StartAI(WeaponManager __instance,Aircraft ___aircraft,out bool __state)
        {
            __state=false;
            if(active==null || !active.liveEdits || !__instance) return;
            try
            {
                var ac=___aircraft ? ___aircraft : __instance.GetComponentInParent<Aircraft>();
                var source=active.Resolve(ac);
                if(ai==null)ai=new Stack<Plan>();
                ai.Push(source==null?null:new Plan{Definition=source.Definition,Groups=__instance.hardpointSets,Added=source.Added,Mode=source.Mode});
                __state=true;
            }
            catch(Exception e){active.Warn("AI scope skipped: "+e.Message);}
        }
        static void FilterAI(HardpointSet __1,List<WeaponMount> __5)
        {
            if(active==null || !active.liveEdits || ai==null || ai.Count==0 || __1==null || __5==null) return;
            var plan=ai.Peek();
            if(plan==null || plan.Groups==null) return;
            int i=Array.IndexOf(plan.Groups,__1);
            List<WeaponMount> added;
            if(i>=0 && plan.Added.TryGetValue(i,out added) && !Policy.AI(active.allowAI,plan.Mode)) __5.RemoveAll(w=>w && added.Contains(w));
        }
        static void EndAI(bool __state)
        { if(__state && ai!=null && ai.Count>0)ai.Pop(); }
        void Restore()
        {
            foreach(var edit in edits)
            {
                var list=edit.Station.weaponOptions;
                if(list==null)continue;
                // Another mod may have copied our list and appended more options.
                foreach(var w in edit.Added) list.Remove(w);
                if(list==edit.After && list.SequenceEqual(edit.Before)) edit.Station.weaponOptions=edit.Before;
            }
            edits.Clear();
        }
        void OnApplicationQuit()
        {
            quitting=true;
#if !OFFLINE
            if(fitting==null && !pending && !dirty)Fit.Saved.EndMigration();
#endif
            DisablePlan();
            Status("Stopped. Original options restored.");
        }
        void OnDestroy()
        {
            fitting=null;if(active==this)StopRuntime();
            if(active==this)active=null;
            if(patches!=null)patches.UnpatchSelf();
            DisablePlan();plans.Clear();
        }
    }
}
