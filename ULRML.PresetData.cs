using System;
using System.IO;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ULRML
{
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

    internal sealed class PresetBook
    {
        const string Header="ULRML presets v1";
        readonly string path;
        List<Preset> local=new List<Preset>();
        readonly Dictionary<string,List<Preset>> imported=new Dictionary<string,List<Preset>>(StringComparer.Ordinal);
        string[] snapshot;
        internal PresetBook(string file)
        {
            path=file;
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
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var lines=new[]{Header}.Concat(changed.Select(p=>p.Encode())).ToArray();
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
                local=changed;
                snapshot=lines;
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
                    if(item!=null && saved && valid && hasFuel && keys.Count>0 && keys.Count==keys.Keys.Max()+1)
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