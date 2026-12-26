using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace ULRML
{
    // One choice is one existing option in the live selector. Never synthesize ammunition.
    internal sealed class Rack
    {
        internal int Index;
        internal WeaponMount Mount;
        internal int Count { get { return Mount ? Math.Max(0,Mount.ammo) : 0; } }
        internal string Label { get { return Mount ? Picker.First(Mount.mountName,Mount.jsonKey,"Equipment") : "Empty"; } }
    }
    internal sealed class Family
    {
        internal string Name;
        internal readonly List<Rack> Racks = new List<Rack>();
        internal int Max { get { return Racks.Max(x=>x.Count); } }
        internal string Capacity { get { return Max>0 ? "Max "+Max+" per mount" : "Equipment"; } }
    }
    internal static class Picker
    {
        static readonly Regex CountMark = new Regex(@"^(?:\d+\s*[xX×]\s*|[xX×]\d+\s+)|(?:\s+\(?[xX×]\s*\d+\)?|\s+\(?\d+\s*[xX×]\)?)$",RegexOptions.CultureInvariant);
        internal static bool Blank(string s)
        {
            if (String.IsNullOrWhiteSpace(s)) return true;
            switch(s.Trim().ToLowerInvariant())
            {
                case "-": case "n/a": case "tbd": case "null": case "none": case "no description": case "no description available": return true;
                default:return false;
            }
        }
        internal static string First(params string[] fields)
        {
            foreach(var f in fields) if(!Blank(f)) return f.Trim();
            return "";
        }
        internal static string Name(WeaponMount w)
        {
            var i=w.info;
            string raw=First(i ? i.weaponName : null,i ? i.shortName : null,w.mountName,w.jsonKey,"Equipment");
            return First(CountMark.Replace(raw,"").Trim(),raw);
        }
        internal static string Kind(WeaponMount w)
        {
            var i=w.info;
            if(w.Troops || (i && i.troops))return "Troop transport";
            if(w.Cargo || (i && i.cargo))return "Cargo";
            if(w.countermeasure)return "Countermeasure";
            if(w.radar)return "Radar";
            if(i)
            {
                if(i.jammer)return "Jamming pod";
                if(i.energy)return "Energy weapon";
                if(i.gun || w.GunAmmo)return "Gun";
                if(i.glideBomb)return "Glide bomb";
                if(i.bomb)return "Bomb";
                if(i.missile)return "Missile";
                if(i.jato)return "Take-off assist";
            }
            return "Equipment";
        }
        internal static string Describe(WeaponMount w)
        {
            if(!w)return "Leave this station empty.";
            string text=First(w.info ? w.info.description : null,w.description);
            if(text.Length>0)return text;
            return Kind(w)+"  /  "+First(w.mountName,Name(w))+(w.mass>0 ? "  /  "+w.mass.ToString("0.#")+" kg" : "")+
                (w.ammo>0 ? "  /  "+w.ammo+" per mount" : "");
        }
        internal static List<Family> Group(IEnumerable<Rack> choices)
        {
            var groups=new Dictionary<string,Family>(StringComparer.OrdinalIgnoreCase);
            foreach(var r in choices)
            {
                var w=r.Mount;
                if(!w) continue;
                string name=Name(w);
                string key=Kind(w)+"|"+(w.info && (w.info.nuclear || w.info.strategic) ? "strategic|" : "standard|")+name;
                Family f;
                if(!groups.TryGetValue(key,out f))groups.Add(key,f=new Family{Name=name});
                f.Racks.Add(r);
            }
            foreach(var f in groups.Values) f.Racks.Sort((a,b)=>a.Count==b.Count ? a.Index.CompareTo(b.Index) : a.Count.CompareTo(b.Count));
            var result=groups.Values.OrderBy(x=>x.Name,StringComparer.OrdinalIgnoreCase).ToList();
            foreach(var duplicate in result.GroupBy(x=>x.Name,StringComparer.OrdinalIgnoreCase).Where(g=>g.Count()>1).ToList())
                foreach(var family in duplicate)
                {
                    var w=family.Racks[0].Mount;
                    family.Name+=" / "+(w.info && (w.info.nuclear || w.info.strategic) ? "Strategic" : Kind(w));
                }
            return result;
        }
    }
}
