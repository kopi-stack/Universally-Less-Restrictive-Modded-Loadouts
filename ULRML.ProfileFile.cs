using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
using System.Security.Cryptography;

namespace ULRML.Fit
{
    // Only data, never Unity objects or executable serialisation. One atomic file per aircraft.
    internal sealed class ProfileFile
    {
        readonly string path, header;
        Dictionary<string,string> values = new Dictionary<string,string>(StringComparer.Ordinal);
        internal bool Changed {get;private set;}
        internal int Count {get{return values.Count;}}
        internal ProfileFile(string path,string revision)
        {
            this.path=path;
            header="ULRML profiles 1 "+revision;
        }
        internal static string StationKey(string craft, int slot, string position, bool inside, IEnumerable<string> guide)
        {
            var ids=new List<string>(guide);
            ids.Sort(StringComparer.Ordinal);
            return craft+"|"+slot+"|"+position+"|"+(inside?"I":"E")+"|"+String.Join(",",ids);
        }
        internal static string Pair(string station,string weapon) {return station+":"+weapon;}
        internal string Get(string key)
        {
            string value;
            return values.TryGetValue(key,out value)?value:null;
        }
        internal void Put(string key,string value)
        {
            if(Get(key)==value)return;
            values[key]=value;
            Changed=true;
        }
        internal void Retain(HashSet<string> keys)
        {
            foreach(string key in new List<string>(values.Keys))
                if(!keys.Contains(key)){values.Remove(key);Changed=true;}
        }
        static string Digest(byte[] data)
        {
            using(var hash=SHA256.Create())return Convert.ToBase64String(hash.ComputeHash(data));
        }
        internal void Read()
        {
            values.Clear();Changed=false;
            if(!File.Exists(path))return;
            if(new FileInfo(path).Length>32*1024*1024)throw new InvalidDataException("Profile too large");
            var text=File.ReadAllText(path,Encoding.UTF8);
            int split=text.IndexOf('\n');
            if(split!=44)throw new InvalidDataException("Missing checksum");
            var payload=text.Substring(split+1);
            if(text.Substring(0,split)!=Digest(Encoding.UTF8.GetBytes(payload)))throw new InvalidDataException("Profile checksum mismatch");
            using(var reader=new StringReader(payload))
            {
                if(reader.ReadLine()!=header)return;
                var rows=new Dictionary<string,string>(StringComparer.Ordinal);
                string line;
                while((line=reader.ReadLine())!=null)
                {
                    int p=line.IndexOf('\t');
                    if(p<1 || p==line.Length-1)throw new InvalidDataException("Invalid profile record");
                    rows.Add(line.Substring(0,p),line.Substring(p+1));
                }
                values=rows;
            }
        }
        internal void Write()
        {
            if(!Changed)return;
            var content=new StringBuilder(header).Append('\n');
            foreach(var pair in values)content.Append(pair.Key).Append('\t').Append(pair.Value).Append('\n');
            var payload=content.ToString();
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string tmp=path+"."+Guid.NewGuid().ToString("N");
            try
            {
                File.WriteAllText(tmp,Digest(Encoding.UTF8.GetBytes(payload))+"\n"+payload,new UTF8Encoding(false));
                if(File.Exists(path))File.Replace(tmp,path,null);
                else File.Move(tmp,path);
                Changed=false;
            }
            finally {if(File.Exists(tmp))File.Delete(tmp);}
        }
    }
}
