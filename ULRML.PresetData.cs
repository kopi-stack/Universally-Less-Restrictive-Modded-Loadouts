using System;
using System.IO;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ULRML
{
    internal static class PresetFocus
    {
        internal static bool Enter(bool editing,ref bool typing)
        {
            if(!editing || typing)return false;
            typing=true;
            return true;
        }
        internal static void Exit(bool acquired,ref bool typing)
        {
            if(acquired)typing=false;
        }
    }

    internal sealed class Preset
    {
        internal string Aircraft, Name, Layout="", Livery="", Source="";
        internal string[] Keys;
        internal float Fuel;
        internal bool Legacy {get{return Source.Length!=0;}}
        internal bool SameLoad(Preset p)
        {
            return Fuel==p.Fuel && Livery==p.Livery && Keys.SequenceEqual(p.Keys);
        }
        internal static bool ValidName(string name)
        {
            return !String.IsNullOrWhiteSpace(name) && name.Length<=40 &&
                !name.Any(c=>Char.IsControl(c) || c=='<' || c=='>');
        }
        // Legacy versions sometimes padded a short aircraft with unused hardpoints.
        internal string Check(string layout,int count,Func<int,string,int> matches)
        {
            if(!Legacy && Layout!=layout)return "Station layout changed.";
            if(Keys.Length<count || (Keys.Length>count && (!Legacy || Keys.Skip(count).Any(k=>k!=""))))
                return "Station count changed.";
            for(int i=0;i<count;i++)
            {
                int n=matches(i,Keys[i]);
                if(n!=1)return (n==0?"Unavailable":"Ambiguous")+" at "+(i+1)+" · "+(Keys[i]==""?"empty":Keys[i]);
            }
            return null;
        }

        internal static bool ParseFuel(string s,out float value)
        {
            return Single.TryParse(s,NumberStyles.Float,CultureInfo.InvariantCulture,out value) && value>=0 && value<=1;
        }
        internal string Encode()
        {
            return String.Join("\t",new[]{Aircraft,Name,Layout,Livery,Fuel.ToString("R",CultureInfo.InvariantCulture)}
                .Concat(Keys).Select(Uri.EscapeDataString).ToArray());
        }
        internal static Preset Decode(string row)
        {
            string[] f=row.Split('\t').Select(Uri.UnescapeDataString).ToArray();
            float fuel;
            if(f.Length<6 || f[0]=="" || !ValidName(f[1]) || !ParseFuel(f[4],out fuel))
                throw new InvalidDataException("Invalid preset row. Check the backup.");
            return new Preset{Aircraft=f[0],Name=f[1],Layout=f[2],Livery=f[3],Fuel=fuel,Keys=f.Skip(5).ToArray()};
        }
    }

    internal sealed class PresetConfirmation
    {
        internal Preset Target {get;private set;}
        internal string Operation {get;private set;}
        float deadline;

        internal bool Expired(float now){return Target!=null && now>deadline;}
        internal void Clear(){Target=null;Operation=null;}
        internal bool Request(Preset item,string action,float now)
        {
            if(item==null)throw new ArgumentNullException("item");
            if(Target==item && Operation==action && !Expired(now)){Clear();return true;}
            Target=item;Operation=action;deadline=now+5f;
            return false;
        }
    }

    internal sealed class PresetBook
    {
        const string Header="ULRML presets v1";
        readonly string path;
        string[] aliasSnapshot;
        Dictionary<string,string> aliases=new Dictionary<string,string>(StringComparer.Ordinal);
        internal string Label(Preset p)
        {
            string label;
            return p.Legacy && aliases.Count>0 && aliases.TryGetValue(HiddenKey(p),out label)?label:p.Name;
        }
        internal void Rename(Preset p,string name)
        {
            name=(name??"").Trim();
            if(!Preset.ValidName(name) || p==null)throw new InvalidOperationException("Enter a valid name of 1-40 characters.");
            if(!p.Legacy)
            {
                var copy=Preset.Decode(p.Encode());
                copy.Name=name;
                Commit(p,copy);
                return;
            }
            List<Preset> rows;
            if(!imported.TryGetValue(p.Aircraft,out rows) || !rows.Contains(p))
                throw new InvalidOperationException("Preset no longer available.");
            if(rows.Any(other=>other!=p && other.Source==p.Source && String.Equals(Label(other),name,StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("Name already used in "+p.Source+".");
            // The original source identity is still used for hide, delete and reload.
            var changed=new Dictionary<string,string>(aliases,StringComparer.Ordinal);
            string key=HiddenKey(p);
            if(name==p.Name)changed.Remove(key);else changed[key]=name;
            var lines=changed.OrderBy(x=>x.Key,StringComparer.Ordinal)
                .Select(x=>Uri.EscapeDataString(x.Key)+"\t"+Uri.EscapeDataString(x.Value)).ToArray();
            WriteSnapshot(path+".names",lines,aliasSnapshot);
            aliases=changed;aliasSnapshot=lines;
        }
        List<Preset> local=new List<Preset>();
        readonly Dictionary<string,List<Preset>> imported=new Dictionary<string,List<Preset>>(StringComparer.Ordinal);
        string[] snapshot,hiddenSnapshot;
        readonly string hiddenPath,deletedPath;
        string[] deletedSnapshot;
        readonly HashSet<string> deleted=new HashSet<string>(StringComparer.Ordinal);

        // A named section in one source file. Two aircraft or two sources can both have DEFAULT.
        static string ImportId(Preset p)
        {
            return p.Source+"\t"+Uri.EscapeDataString(p.Aircraft)+"\t"+Uri.EscapeDataString(p.Name);
        }
        internal void Delete(Preset p)
        {
            if(p==null)throw new ArgumentNullException("p");
            if(!p.Legacy){Commit(p,null);return;}
            List<Preset> rows;
            if(!imported.TryGetValue(p.Aircraft,out rows) || !rows.Contains(p))
                throw new InvalidOperationException("Preset no longer available.");
            string key=ImportId(p);
            // Commit the import exclusion before removing the row. Never write to another mod.
            var lines=deleted.Concat(new[]{key}).OrderBy(k=>k,StringComparer.Ordinal).ToArray();
            WriteSnapshot(deletedPath,lines,deletedSnapshot);
            deletedSnapshot=lines;
            deleted.Add(key);
            rows.Remove(p);
        }
        HashSet<string> hidden=new HashSet<string>(StringComparer.Ordinal);
        static string HiddenKey(Preset p){return p.Source+"\t"+p.Encode();}
        internal bool IsHidden(Preset p){return p.Legacy && hidden.Count!=0 && hidden.Contains(HiddenKey(p));}

        internal void SetHidden(Preset p,bool hide)
        {
            List<Preset> rows;
            if(p==null || !p.Legacy || !imported.TryGetValue(p.Aircraft,out rows) || !rows.Contains(p))
                throw new InvalidOperationException("Only imported rows can be hidden.");
            string key=HiddenKey(p);
            var next=new HashSet<string>(hidden,StringComparer.Ordinal);
            if(hide ? !next.Add(key) : !next.Remove(key))return;
            string[] lines=next.OrderBy(k=>k,StringComparer.Ordinal).ToArray();
            WriteSnapshot(hiddenPath,lines,hiddenSnapshot);
            hidden=next;
            hiddenSnapshot=lines;
        }
        internal PresetBook(string file)
        {
            path=file;
            if(File.Exists(file+".names"))
            {
                aliasSnapshot=File.ReadAllLines(file+".names");
                foreach(string line in aliasSnapshot)
                {
                    string[] parts=line.Split('\t');
                    if(parts.Length!=2)continue;
                    string label=Uri.UnescapeDataString(parts[1]);
                    if(Preset.ValidName(label))aliases[Uri.UnescapeDataString(parts[0])]=label;
                }
            }
            deletedPath=file+".deleted";
            if(File.Exists(deletedPath))
            {
                deletedSnapshot=File.ReadAllLines(deletedPath);
                deleted.UnionWith(deletedSnapshot);
            }
            hiddenPath=file+".hidden";
            if(File.Exists(hiddenPath))
            {
                hiddenSnapshot=File.ReadAllLines(hiddenPath);
                hidden.UnionWith(hiddenSnapshot);
            }
            if(!File.Exists(path))return;
            snapshot=File.ReadAllLines(path);
            if(snapshot.Length==0 || snapshot[0]!=Header)throw new InvalidDataException("Unknown preset file version.");
            local=snapshot.Skip(1).Select(Preset.Decode).ToList();
        }
        internal IEnumerable<Preset> For(string id,string unit)
        {
            foreach(var p in local)if(p.Aircraft==id)yield return p;
            List<Preset> list;
            if(unit!=null && imported.TryGetValue(unit,out list))foreach(var p in list)yield return p;
        }
        internal Preset Find(string id,string name)
        {
            return local.Find(p=>p.Aircraft==id && String.Equals(p.Name,name,StringComparison.OrdinalIgnoreCase));
        }
        internal void Commit(Preset previous,Preset next)
        {
            var changed=new List<Preset>(local);
            if(previous!=null && (previous.Legacy || !changed.Remove(previous)))
                throw new InvalidOperationException("Read-only or stale preset.");
            if(next!=null)
            {
                if(next.Legacy || !Preset.ValidName(next.Name) || changed.Any(p=>p.Aircraft==next.Aircraft &&
                    String.Equals(p.Name,next.Name,StringComparison.OrdinalIgnoreCase)))
                    throw new InvalidOperationException("Invalid or duplicate name.");
                Preset.Decode(next.Encode());
                changed.Insert(0,next);
            }
            var lines=new[]{Header}.Concat(changed.Select(p=>p.Encode())).ToArray();
            WriteSnapshot(path,lines,snapshot);
            local=changed;
            snapshot=lines;
        }
        static void WriteSnapshot(string path,string[] lines,string[] snapshot)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try
            {
                File.WriteAllLines(temp,lines);
                if(snapshot==null)File.Move(temp,path);
                else
                {
                    if(!File.ReadAllLines(path).SequenceEqual(snapshot))
                        throw new IOException("Presets changed on disk. Restart first.");
                    File.Replace(temp,path,path+".bak");
                }
            }
            finally {if(File.Exists(temp))File.Delete(temp);}
        }

        // Read only explicitly saved, contiguous hardpoint lists. Never bind or rewrite another plugin's config.
        internal int Import(IEnumerable<string> lines,string source)
        {
            var keys=new Dictionary<int,string>();
            Preset item=null;
            bool saved=false,valid=false,hasFuel=false;
            int count=0;
            foreach(string raw in lines.Concat(new[]{"[]"}))
            {
                string line=raw.Trim();
                if(line.StartsWith("[",StringComparison.Ordinal) && line.EndsWith("]",StringComparison.Ordinal))
                {
                    if(item!=null && saved && valid && hasFuel && keys.Count>0 && keys.Count==keys.Keys.Max()+1 &&
                        (deleted.Count==0 || !deleted.Contains(ImportId(item))))
                    {
                        item.Keys=Enumerable.Range(0,keys.Count).Select(i=>keys[i]).ToArray();
                        List<Preset> list;
                        if(!imported.TryGetValue(item.Aircraft,out list))imported[item.Aircraft]=list=new List<Preset>();
                        if(!list.Any(p=>p.Name==item.Name && p.SameLoad(item))){list.Add(item);count++;}
                    }
                    keys.Clear();item=null;saved=false;valid=true;hasFuel=false;
                    int k=line.LastIndexOf(':');
                    if(line.StartsWith("[Aircraft:",StringComparison.Ordinal) && k>10 && k<line.Length-2)
                        item=new Preset{Aircraft=line.Substring(10,k-10),Name=line.Substring(k+1,line.Length-k-2),Source=source};
                    continue;
                }
                int eq=line.IndexOf('=');
                if(item==null || eq<1)continue;
                string field=line.Substring(0,eq).Trim(),value=line.Substring(eq+1).Trim();
                if(field=="Saved")saved=String.Equals(value,"true",StringComparison.OrdinalIgnoreCase);
                else if(field=="Fuel")hasFuel=Preset.ParseFuel(value,out item.Fuel);
                else if(field=="Livery")item.Livery=value;
                else if(field.StartsWith("Hardpoint_",StringComparison.Ordinal))
                {
                    int index;
                    if(!Int32.TryParse(field.Substring(10),out index) || index<0 || index>=1024 || keys.ContainsKey(index))valid=false;
                    else keys.Add(index,value);
                }
            }
            return count;
        }
    }
}