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
        internal static int Maximum(WeaponMount mount,IEnumerable<WeaponMount> choices)
        {
            if(!mount)return 0;
            string name=Name(mount),kind=Kind(mount);
            return choices.Where(w=>w && String.Equals(Name(w),name,StringComparison.OrdinalIgnoreCase) &&
                Kind(w)==kind && (!w.info || (!w.info.strategic && !w.info.nuclear)))
                .Select(w=>w.ammo).DefaultIfEmpty(0).Max();
        }
    }
}