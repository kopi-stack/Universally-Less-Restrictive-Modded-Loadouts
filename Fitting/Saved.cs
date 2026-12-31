// Adapted from Echocean20/MoreLoadouts v1.6.0 (MIT). See Fitting/LICENSE.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using BepInEx;
using UnityEngine;

namespace ULRML.Fit
{
    internal static class Saved
    {
        static string Folder => Path.Combine(Paths.CachePath,"ULRML-profiles-049");
        static string Legacy => Path.Combine(Paths.CachePath,"ULRML-fit-040.txt");
        static ProfileFile weapons, aircraft;
        static readonly HashSet<string> used=new HashSet<string>();
        static Dictionary<string,bool> legacy;
        static readonly Dictionary<INetworkDefinition,string> sources=new Dictionary<INetworkDefinition,string>();
        static readonly CultureInfo Invariant=CultureInfo.InvariantCulture;
        static string revision;
        static long legacyTime;
        static bool checkpointFailed, migrationReady;
        static readonly HashSet<INetworkDefinition> updated=new HashSet<INetworkDefinition>();
        internal static bool CanImport(INetworkDefinition item)=>Migrating && !updated.Contains(item);
        internal static int Reused, Measured, Imported;
        internal static bool Migrating => legacy!=null;
        internal static void Record(Blueprinter.LoadedBundle bundle,List<INetworkDefinition> list,int first)
        {
            if(bundle==null || list==null || first<0)return;
            string version=bundle.bundleName+"|"+bundle.Manifest?.modVersion;
            bool newer=false;
            if(File.Exists(bundle.source))
            {
                var file=new FileInfo(bundle.source);
                version+="|"+file.Length+"|"+file.LastWriteTimeUtc.Ticks;
                if(legacyTime==0)legacyTime=File.GetLastWriteTimeUtc(Legacy).Ticks;
                newer=file.LastWriteTimeUtc.Ticks>legacyTime;
            }
            for(int i=first;i<list.Count;i++)
                if(list[i] is AircraftDefinition || list[i] is WeaponMount)
                {
                    sources[list[i]]=version;
                    if(newer)updated.Add(list[i]);
                }
        }
        static string Source(INetworkDefinition item)=>sources.TryGetValue(item,out var version)?version:"runtime";
        internal static void ClearSources(){sources.Clear();updated.Clear();migrationReady=checkpointFailed=false;legacyTime=0;legacy=null;weapons=null;aircraft=null;used.Clear();}
        static ProfileFile Read(string file)
        {
            var data=new ProfileFile(Path.Combine(Folder,file),revision);
            try{data.Read();}
            catch(Exception e){Plugin.Log.LogWarning("Rebuilding "+file+" / "+e.Message);}
            return data;
        }
        static void Write(ProfileFile data)
        {
            try{data.Write();}
            catch(Exception e){checkpointFailed=true;Plugin.Log.LogWarning("Could not checkpoint fit profiles: "+e.Message);}
        }
        internal static void Load()
        {
            revision=Fitting.Rules+"-"+typeof(AircraftDefinition).Assembly.ManifestModule.ModuleVersionId.ToString("N");
            Reused=Measured=Imported=0;
            checkpointFailed=false;
            weapons=Read("weapons.dat");
            if(legacy!=null)return;
            try
            {
                if(Fitting.Rules!=7 || File.Exists(Path.Combine(Folder,"imported")) || !File.Exists(Legacy) ||
                   File.GetLastWriteTimeUtc(typeof(AircraftDefinition).Assembly.Location)>File.GetLastWriteTimeUtc(Legacy))return;
                using(var reader=File.OpenText(Legacy))
                {
                    if(reader.ReadLine()!="rules 7")return;
                    var old=new Dictionary<string,bool>();
                    string line;
                    while((line=reader.ReadLine())!=null)
                    {
                        if(line.Length>=37 && (line[0]=='+' || line[0]=='-') && line[1]==' ')
                            old[line.Substring(2)]=line[0]=='+';
                        if(old.Count>400000)throw new InvalidDataException("Old fit file too large");
                    }
                    legacy=old;
                }
            }
            catch(Exception e){Plugin.Log.LogWarning("Old cache unavailable: "+e.Message);}
        }
        // Late packs can cause another catalogue pass after the initial plan.
        // Keep old decisions available for the upgrade session and retire them only on clean exit.
        internal static void PlanCompleted()
        {
            if(Migrating && (Imported>0 || Measured>0 || Reused>0))migrationReady=true;
        }
        internal static void EndMigration()
        {
            if(!Migrating || !migrationReady || checkpointFailed)return;
            legacy=null;
            try{Directory.CreateDirectory(Folder);File.WriteAllText(Path.Combine(Folder,"imported"),revision);}
            catch(Exception e){Plugin.Log.LogWarning(e.Message);}
        }
        internal static void SaveWeapons(){Write(weapons);}
        internal static void OpenCraft(string id)
        {
            aircraft=Read("air-"+Print(id)+".dat");
            used.Clear();
        }
        internal static void SaveCraft()
        {
            if(aircraft.Count>12000)aircraft.Retain(used);
            Write(aircraft);
        }
        internal static bool? Get(Slot slot,Store store)
        {
            string key=ProfileFile.Pair(slot.print,store.print);
            used.Add(key);
            string value=aircraft.Get(key);
            if(value=="+" || value=="-")return value=="+";
            if(slot.previous!=null && CanImport(store.mount) && store.previous!=null &&
               legacy.TryGetValue(slot.previous+" "+slot.index+" "+store.previous,out bool ok))
            {
                Set(slot,store,ok);Imported++;return ok;
            }
            return null;
        }
        internal static void Set(Slot slot,Store store,bool ok) =>
            aircraft.Put(ProfileFile.Pair(slot.print,store.print),ok?"+":"-");

        // Quantised geometry avoids locale, minus-zero, and floating point display differences.
        internal sealed class Stamp
        {
            ulong hash=14695981039346656037UL;
            internal void Add(int n){unchecked{hash=(hash^(uint)n)*1099511628211UL;}}
            internal void Add(string text){if(text!=null)foreach(char c in text)Add(c);Add(-1);}
            void Float(float f){Add(Mathf.RoundToInt(f*10000f));}
            internal void Matrix(Matrix4x4 m){for(int i=0;i<16;i++)Float(m[i]);}
            internal void Mesh(Mesh mesh,Matrix4x4 place)
            {
                Matrix(place);
                if(!mesh){Add(-1);return;}
                Add(mesh.name);Add(mesh.vertexCount);Add(mesh.subMeshCount);
                for(int j=0;j<mesh.subMeshCount;j++)Add((int)mesh.GetIndexCount(j));
                var bounds=mesh.bounds;
                for(int i=0;i<3;i++){Float(bounds.center[i]);Float(bounds.extents[i]);}
            }
            internal string Finish()=>hash.ToString("x16",Invariant);
        }
        internal static string WeaponKey(Store store)
        {
            var stamp=new Stamp();
            stamp.Add(Source(store.mount));stamp.Add(store.key);stamp.Add(store.mount.ammo);
            stamp.Add(store.type);stamp.Add(store.mass.ToString("R",Invariant));
            foreach(var part in store.parts)stamp.Mesh(part.mesh,part.place);
            return stamp.Finish();
        }
        internal static bool Bounds(Store store)
        {
            var fields=weapons.Get(store.print)?.Split(',');
            if(fields==null || fields.Length!=6)return false;
            var v=new float[6];
            for(int i=0;i<6;i++)
                if(!float.TryParse(fields[i],NumberStyles.Float,Invariant,out v[i]) ||
                   float.IsNaN(v[i]) || float.IsInfinity(v[i]) || (i>=3 && v[i]<v[i-3]))return false;
            store.low=new Vector3(v[0],v[1],v[2]);store.high=new Vector3(v[3],v[4],v[5]);
            Reused++;return true;
        }
        internal static void SaveBounds(Store store)
        {
            var a=store.low;var b=store.high;
            weapons.Put(store.print,string.Join(",",new[]{a.x,a.y,a.z,b.x,b.y,b.z}.Select(f=>f.ToString("R",Invariant))));
            Measured++;
        }
        internal static void Identify(List<Slot> slots)
        {
            var first=slots[0];var root=first.craft.unitPrefab.transform;
            var model=new Stamp();model.Add(first.craftKey);model.Add(Source(first.craft));
            foreach(var part in Fitting.Parts(root,root.worldToLocalMatrix,null))model.Mesh(part.Item1,part.Item2);
            foreach(var pose in Moving.Poses(root))
            foreach(var pair in pose.moved)
            {
                model.Add(pair.Key.name);
                model.Matrix(Matrix4x4.TRS(pair.Value.position,pair.Value.rotation,Vector3.one));
            }
            var craft=model.Finish();
            foreach(var slot in slots)
            {
                var station=new Stamp();station.Add(slot.set.name);
                foreach(var hp in slot.set.hardpoints)
                {
                    if(!hp.transform){station.Add(-1);continue;}
                    station.Matrix(hp.transform.worldToLocalMatrix*root.localToWorldMatrix);
                    foreach(var p in ClipCheck.PylonsOf(hp))
                    {
                        station.Add(p.cargo?1:0);station.Add(p.mount?p.mount.jsonKey:"");
                        station.Mesh(p.renderer.TryGetComponent(out MeshFilter filter)?filter.sharedMesh:null,
                            hp.transform.worldToLocalMatrix*p.renderer.transform.localToWorldMatrix);
                    }
                }
                slot.print=Print(ProfileFile.StationKey(craft,slot.index,station.Finish(),slot.inside,slot.usual.Select(a=>a.print)));
            }
        }
        internal static string Print(string text)
        {
            ulong hash=14695981039346656037;
            foreach(char c in text)hash=unchecked((hash^c)*1099511628211);
            return hash.ToString("x16",Invariant);
        }
    }
}
