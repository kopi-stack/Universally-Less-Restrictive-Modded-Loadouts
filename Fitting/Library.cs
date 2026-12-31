// Adapted from Echocean20/MoreLoadouts v1.6.0 (MIT). See Fitting/LICENSE.
// ULRML owns all edits. This layer only measures proposed pairs and indexes active lists.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

namespace ULRML.Fit
{
    internal class Entry
    {
        internal string craftKey,slotName;
        internal int index;
        internal bool warnOnly;
        internal List<WeaponMount> list,original;
        internal HashSet<WeaponMount> addedSet;
    }
    internal static class Library
    {
        static readonly List<Entry> Entries=new List<Entry>();
        // A list instance identifies the live station. Preview clones use the aircraft fallback.
        static readonly Dictionary<List<WeaponMount>,Entry> ByList=new Dictionary<List<WeaponMount>,Entry>();
        static ILookup<string,Entry> ByAircraft;
        static ILookup<string,Slot> AircraftSlots;

        static void ClearIndex()
        {
            Offered=false;
            Entries.Clear();
            ByList.Clear();
            ByAircraft=null;
            AircraftSlots=null;
            Neighbours.Reset();
        }
        internal static bool Offered {get;private set;}
        static List<Slot> Slots=new List<Slot>();
        internal static List<Store> Stores=new List<Store>();
        static readonly Dictionary<(HardpointSet,WeaponMount),string> results=new Dictionary<(HardpointSet,WeaponMount),string>();
        internal static string Result(HardpointSet set,WeaponMount mount) =>
            results.TryGetValue((set,mount),out var r) ? r : "unverified geometry";
        internal static void Track(bool enabled,IEnumerable<Plugin.Plan> plans)
        {
            ClearIndex();
            if(!enabled)return;
            foreach(var p in plans)
            foreach(var pair in p.Added)
            {
                var s=p.Groups[pair.Key];
                Entries.Add(new Entry{craftKey=p.Definition.jsonKey,index=pair.Key,slotName=s.name,warnOnly=p.Mode==FitMode.Unrestricted,
                    list=s.weaponOptions,original=s.weaponOptions.Except(pair.Value).ToList(),addedSet=new HashSet<WeaponMount>(pair.Value)});
            }
            foreach(var entry in Entries)
                if(!ByList.ContainsKey(entry.list))ByList.Add(entry.list,entry);
            ByAircraft=Entries.ToLookup(e=>e.craftKey);
            AircraftSlots=Slots.ToLookup(s=>s.craftKey);
            Offered=true;
        }
        internal static void Reset()
        {
            ClearIndex();results.Clear();Stores.Clear();Slots.Clear();
            MeshReader.Forget();
        }

        internal static IEnumerator Work(Dictionary<string,Plugin.Plan> plans)
        {
            Reset();
            var total=Stopwatch.StartNew();
            var frame=Stopwatch.StartNew();
            var load=Task.Run((Action)Saved.Load);
            while(!load.IsCompleted)yield return null;
            if(load.IsFaulted)throw load.Exception.GetBaseException();
            frame.Restart();
            foreach(var mount in Encyclopedia.i.weaponMounts.Where(w=>w && w.prefab && !String.IsNullOrEmpty(w.jsonKey)).Distinct().ToArray())
            {
                if(Plugin.CatalogueChanged)yield break;
                try {Stores.Add(Fitting.Measure(mount));}
                catch(Exception ex){Plugin.Log.LogWarning("Skipping mesh "+mount.jsonKey+" / "+ex.Message);}
                if(frame.ElapsedMilliseconds>=2){yield return null;frame.Restart();}
            }
            if(Plugin.CatalogueChanged)yield break;
            var byMount=Stores.ToDictionary(s=>s.mount);
            Slots=Fitting.Slots(Encyclopedia.i.aircraft,Stores);
            yield return null;
            Saved.SaveWeapons();
            Plugin.Log.LogInfo($"Weapon profiles: {Saved.Reused} reused, {Saved.Measured} measured. Catalogue ready in {total.ElapsedMilliseconds} ms.");
            yield return null;
            int cached=0,checkedPairs=0,warm=0,cold=0;
            var shapes=new Dictionary<Store,Shape>();
            var boundsWarnings=new Dictionary<(HardpointSet,WeaponMount),string>();
            frame.Restart();
            foreach(var craft in Slots.GroupBy(s=>s.craftKey))
            {
                if(frame.ElapsedMilliseconds>=2){yield return null;frame.Restart();}
                if(!plans.TryGetValue(craft.Key,out var p))continue;
                if(Plugin.CatalogueChanged)break;
                var own=craft.ToList();
                try {Saved.Identify(own);Saved.OpenCraft(craft.Key);Fitting.LegacyKeys(own);}
                catch(Exception e){Plugin.Log.LogWarning("Cannot identify "+craft.Key+" / "+e.Message);continue;}
                if(frame.ElapsedMilliseconds>=2){yield return null;frame.Restart();}
                var pending=new Dictionary<Slot,List<Store>>();
                foreach(var slot in own)
                {
                    if(!p.Added.TryGetValue(slot.index,out var additions) || p.Groups[slot.index]!=slot.set)continue;
                    var guide=slot.usual;
                    if(guide.Count==0)continue;
                    var min=Fitting.Low(guide);var max=Fitting.High(guide);
                    if(frame.ElapsedMilliseconds>=2){yield return null;frame.Restart();}
                    foreach(var w in additions)
                    {
                        if(!byMount.TryGetValue(w,out Store s) || s.parts.Count==0)continue;
                        string why=Fitting.Size(s,min,max);
                        if(s.launch.Any(d=>!guide.Any(g=>g.launch.Contains(d))))why="launch direction";
                        if(p.Mode==FitMode.Realistic && !Plugin.Equipment(w))
                            why=why ?? (!Fitting.CanJudge(slot) ? "insufficient examples" : Fitting.Reject(s,slot,guide,own));
                        if(why!=null)
                        {
                            if(p.Mode!=FitMode.Unrestricted){results[(slot.set,w)]=why;continue;}
                            boundsWarnings[(slot.set,w)]="warning "+why;
                        }
                        bool? known=Saved.Get(slot,s);
                        if(known.HasValue)
                        {
                            cached++;
                            results[(slot.set,w)]=known.Value ? (why==null ? null : "warning "+why) : "warning cached interference";
                        }
                        else if(MeshReader.Possible)
                        {
                            if(!pending.ContainsKey(slot))pending[slot]=new List<Store>();
                            pending[slot].Add(s);
                        }
                        else results[(slot.set,w)]="cache miss without graphics device";
                    }
                }
                if(pending.Count==0){warm++;Saved.SaveCraft();continue;}
                cold++;
                Plugin.Progress(craft.Key);
                foreach(var store in pending.SelectMany(q=>q.Value.Concat(q.Key.usual)).Distinct())
                {
                    if(!shapes.ContainsKey(store))
                    {
                        try {shapes[store]=ClipCheck.ReadShape(store);}
                        catch(Exception ex){Plugin.Log.LogWarning("Unreadable shape "+store.key+" / "+ex.Message);}
                    }
                    if(frame.ElapsedMilliseconds>=2){yield return null;frame.Restart();}
                }
                var jobs=new List<(Slot slot,ClipCheck check,List<Store> guide,List<Store> candidates)>();
                bool Valid(Store s)=>shapes.TryGetValue(s,out var sh) && sh.triangles.Length>=3;
                try
                {
                    var model=ClipCheck.ReadCraft(own[0].craft);
                    if(!model.parts.Any(part=>part.triangles.Length>=3))throw new InvalidOperationException("No aircraft triangles");
                    foreach(var q in pending)
                    {
                        foreach(var s in q.Value.Where(s=>!Valid(s)))results[(q.Key.set,s.mount)]="unreadable mesh";
                        var guide=q.Key.usual.Where(Valid).ToList();
                        var candidates=q.Value.Where(Valid).ToList();
                        if(guide.Count>0 && candidates.Count>0)
                            jobs.Add((q.Key,new ClipCheck(q.Key,model,shapes),guide,candidates));
                    }
                }
                catch(Exception ex){Plugin.Log.LogWarning(craft.Key+" skipped / "+ex.Message);jobs.Clear();}
                if(jobs.Count==0){Saved.SaveCraft();MeshReader.Forget();continue;}
                if(Plugin.CatalogueChanged){Saved.SaveCraft();break;}
                yield return null;
                var answer=new string[jobs.Count][];
                var parallel=new ParallelOptions{MaxDegreeOfParallelism=Math.Max(1,Math.Min(3,Environment.ProcessorCount/3))};
                // Mesh reads, transforms, cache I/O and Unity object comparisons stay on the main thread.
                var task=Task.Run(()=>Parallel.For(0,jobs.Count,parallel,i=>{
                    var job=jobs[i];
                    job.check.Prepare(job.candidates.Concat(job.guide));
                    answer[i]=job.candidates.Select(s=>job.check.Reject(s,job.guide)).ToArray();
                }));
                while(!task.IsCompleted)yield return null;
                if(task.IsFaulted)
                {
                    Plugin.Log.LogWarning(craft.Key+" / "+task.Exception.GetBaseException().Message);
                    Saved.SaveCraft();MeshReader.Forget();continue;
                }
                for(int i=0;i<jobs.Count;i++)
                for(int j=0;j<answer[i].Length;j++)
                {
                    var slot=jobs[i].slot;var store=jobs[i].candidates[j];string why=answer[i][j];
                    Saved.Set(slot,store,why==null);checkedPairs++;
                    var key=(slot.set,store.mount);
                    boundsWarnings.TryGetValue(key,out var warning);
                    results[key]=why==null ? warning : "warning "+why;
                }
                Saved.SaveCraft();
                MeshReader.Forget();
                yield return null;
                frame.Restart();
            }
            var interrupted=Plugin.CatalogueChanged;
            MeshReader.Forget();
            Plugin.Log.LogInfo($"Fitting {(interrupted?"interrupted":"complete")} in {total.ElapsedMilliseconds} ms. {checkedPairs} pairs measured, {cached} reused ({Saved.Imported} migrated). Aircraft: {warm} fully cached, {cold} with misses.");
        }
        internal static Entry Find(HardpointSet set)
        {
            List<WeaponMount> list = set?.weaponOptions;
            if (!Offered || list == null)
                return null;
            if(ByList.TryGetValue(list,out var exact))return exact;
            // Another aircraft can have the same list from the start that this mod made for one.
            if(set.hardpoints==null)return null;
            Transform place = set.hardpoints.Where(h=>h!=null).Select(h => h.transform).FirstOrDefault(t => t != null);
            Aircraft aircraft = place == null ? null : place.GetComponentInParent<Aircraft>(true);
            string craft = aircraft == null || aircraft.definition == null ? null : aircraft.definition.jsonKey;
            Entry best = null;
            int length = 0;
            IEnumerable<Entry> candidates=craft==null ? Entries : ByAircraft[craft];
            foreach (Entry entry in candidates)
                // Left and right, or front and rear, often have the same.
                if ((entry.list.Count > length || entry.list.Count == length && entry.slotName == set.name) && StartsWith(list, entry.list))
                {
                    best = entry;
                    length = entry.list.Count;
                }
            // It may also be one of this aircraft's that nothing was added to.
            if(best==null)return null;
            foreach(var slot in AircraftSlots[craft])
            {
                var original=slot.set.weaponOptions;
                if(original!=null && original.Count>=length && !ByList.ContainsKey(original) && StartsWith(list,original))
                    return null;
            }
            return best;
        }

        private static bool StartsWith(List<WeaponMount> list, List<WeaponMount> start)
        {
            if (list.Count < start.Count)
                return false;
            for (int i = 0; i < start.Count; i++)
                if (!ReferenceEquals(list[i], start[i]))
                    return false;
            return true;
        }
    }
}
