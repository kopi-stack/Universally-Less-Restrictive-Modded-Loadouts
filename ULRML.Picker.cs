using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace ULRML
{
    internal static class Picker
    {
        static readonly Regex CountMark = new Regex(@"^(?:\d+\s*[xX×]\s*|[xX×]\d+\s+)|(?:\s+\(?[xX×]\s*\d+\)?|\s+\(?\d+\s*[xX×]\)?)$",RegexOptions.CultureInvariant);
        internal static bool Blank(string s)
        {
            if (String.IsNullOrWhiteSpace(s)) return true;
            switch(s.Trim().ToLowerInvariant())
            {
                case "-": case "n/a": case "tbd": case "null": case "none": case "no description": case "no description available": case "no description.": case "no description available.": case "placeholder": case "todo": case "unknown": return true;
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
        internal static string WithCapacity(WeaponMount mount,int max,string description)
        {
            if(!mount)return description;
            string body=Blank(description)?Describe(mount):description;
            if(max<=0)return body;
            string header="Qty "+Count(mount)+"  /  Max "+Math.Max(Count(mount),max)+" per mount\n";
            return body.StartsWith(header,StringComparison.Ordinal)?body:header+body;
        }
        // Only fold equivalent rows. Keep different rounds, racks and delivery variants accessible.
        static bool Equivalent(WeaponMount a,WeaponMount b)
        {
            if(a==b)return true;
            if(!a.info || !b.info || a.ammo!=b.ammo || a.mass!=b.mass ||
                (a.info!=b.info && (!a.info.weaponPrefab || a.info.weaponPrefab!=b.info.weaponPrefab ||
                    a.info.costPerRound!=b.info.costPerRound || Family(a)!=Family(b))) ||
                a.missileBay!=b.missileBay || a.emptyCost!=b.emptyCost || a.drag!=b.drag || a.RCS!=b.RCS ||
                a.emptyMass!=b.emptyMass || a.emptyRCS!=b.emptyRCS || a.emptyDrag!=b.emptyDrag ||
                a.GearSafety!=b.GearSafety || a.GroundSafety!=b.GroundSafety ||
                a.Cargo || b.Cargo || a.Troops || b.Troops || a.turret || b.turret ||
                a.GunAmmo || b.GunAmmo || a.countermeasure || b.countermeasure ||
                !(a.info.missile || a.info.bomb || a.info.glideBomb))return false;
            return String.Equals(a.description,b.description,StringComparison.Ordinal) &&
                String.Equals(a.mountName,b.mountName,StringComparison.OrdinalIgnoreCase);
        }
        internal static bool[] Duplicates(WeaponMount[] rows,int selected,bool[] enabled,bool[] added)
        {
            var hide=new bool[rows.Length];
            var seen=new Dictionary<string,List<int>>(StringComparer.OrdinalIgnoreCase);
            for(int i=0;i<rows.Length;i++)
            {
                var w=rows[i];
                if(!w || String.IsNullOrWhiteSpace(w.mountName))continue;
                List<int> group;
                if(!seen.TryGetValue(w.mountName,out group))seen.Add(w.mountName,group=new List<int>());
                int at=group.FindIndex(j=>Equivalent(rows[j],w));
                if(at<0){group.Add(i);continue;}
                int previous=group[at];
                bool replace=i==selected || (previous!=selected &&
                    (enabled[previous]!=enabled[i]?enabled[i]:added[previous] && !added[i]));
                hide[replace?previous:i]=true;
                if(replace)group[at]=i;
            }
            return hide;
        }
        internal static int Maximum(WeaponMount mount,IEnumerable<WeaponMount> choices)
        {
            if(!mount)return 0;
            int max;
            return Capacities(choices).TryGetValue(Family(mount),out max) ? max : 0;
        }
        internal static string Family(WeaponMount w)
        {
            return Kind(w)+"\t"+(w.info && w.info.nuclear?"N":"-")+(w.info && w.info.strategic?"S":"-")+"\t"+Name(w);
        }
        internal static int Count(WeaponMount w){return w ? Math.Max(1,(int)w.ammo) : 0;}
        internal static Dictionary<string,int> Capacities(IEnumerable<WeaponMount> choices)
        {
            var result=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
            foreach(var w in choices)
            {
                if(!w)continue;
                string key=Family(w);
                int prev;
                if(!result.TryGetValue(key,out prev) || prev<Count(w))result[key]=Count(w);
            }
            return result;
        }
    }
}