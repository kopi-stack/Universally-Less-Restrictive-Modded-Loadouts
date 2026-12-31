#if !OFFLINE
using System;
using System.Linq;
using System.Collections.Generic;
using HarmonyLib;
using TMPro;
using UnityEngine.UI;
using Menu=ULRML.Fit.ShowListPatch;

namespace ULRML
{
    internal sealed class MissingStores : InvalidOperationException
    {
        internal readonly int[] Indices;
        internal readonly bool CanEmpty;
        internal MissingStores(Preset p,List<int> gaps,bool canEmpty)
            :base("Unavailable at "+(gaps[0]+1)+" - "+p.Keys[gaps[0]]+
                (gaps.Count>1?" (+"+(gaps.Count-1)+" more)":""))
        {Indices=gaps.ToArray();CanEmpty=canEmpty;}
    }

    // All reads and writes stay on the native selectors. No global weapon search or injection.
    internal sealed class Preview
    {
        internal readonly LoadoutSelector MenuRoot;
        internal readonly string Id,Unit;
        internal readonly List<WeaponSelector> Slots;
        readonly Slider fuel;
        readonly TMP_Dropdown paint;
        readonly System.Collections.IList liveries;
        readonly string layout;
        static T Get<T>(object target,string name) where T:class =>
            AccessTools.Field(target.GetType(),name)?.GetValue(target) as T;

        internal Preview(LoadoutSelector menu,AircraftDefinition definition)
        {
            MenuRoot=menu;
            Unit=definition.unitName;
            Id=String.IsNullOrWhiteSpace(definition.jsonKey) ? "unit:"+Unit : definition.jsonKey;
            Slots=Get<List<WeaponSelector>>(menu,"weaponSelectors").ToList();
            fuel=Get<Slider>(menu,"fuelLevel");
            paint=Get<TMP_Dropdown>(menu,"liveryDropdown");
            liveries=Get<System.Collections.IList>(menu,"liveryOptions");
            layout=String.Join("|",Slots.Select(s=>{
                var set=Menu.Station(s);
                return Uri.EscapeDataString(set.name??"")+"#"+(set.hardpoints?.Count??0);
            }).ToArray());
        }
        string Colour(int i)
        {
            if(liveries==null || i<0 || i>=liveries.Count)return "";
            object pair=liveries[i];
            return pair.GetType().GetField("Item1")?.GetValue(pair)?.ToString()??"";
        }
        internal Preset Snapshot(string name)
        {
            if(!fuel || Slots.Count==0 || Slots.Any(s=>!s))throw new InvalidOperationException("Reopen this aircraft first.");
            var p=new Preset{Aircraft=Id,Layout=layout,Name=name,Fuel=fuel.value,Livery=paint?Colour(paint.value):"",
                Keys=Slots.Select(s=>{var m=s.GetValue();return m ? m.jsonKey : "";}).ToArray()};
            if(Slots.Where((s,i)=>s.GetValue() && String.IsNullOrWhiteSpace(p.Keys[i])).Any())
                throw new InvalidOperationException("A mount has no save ID.");
            return p;
        }
        // Hover and apply must agree about hidden racks, missing mods and duplicate IDs.
        internal int Resolve(int i,string key,out WeaponMount match,out bool empty)
        {
            int matches=0;
            empty=false;match=null;
            var set=Menu.Station(Slots[i]);
            var entry=Fit.Library.Find(set);
            foreach(object opt in Menu.Choices(Slots[i]))
            {
                var m=Menu.MountOf(opt);
                if(!m){if(Menu.IsEmpty(opt))empty=true;continue;}
                if(key=="" || m.jsonKey!=key || set?.weaponOptions==null || !set.weaponOptions.Contains(m))continue;
                if(entry!=null && entry.addedSet.Contains(m) && Fit.Hidden.Has(entry,m))continue;
                if(matches==0 || match!=m)matches++;
                match=m;
            }
            return key==""?(empty?1:0):matches;
        }

        internal string Apply(Preset target,int[] approved=null,bool leaveEmpty=false)
        {
            if(target.Aircraft!=(target.Legacy?Unit:Id))throw new InvalidOperationException("Different aircraft.");
            var wanted=new WeaponMount[Slots.Count];
            var gaps=new List<int>();
            bool canEmpty=true;
            string reason=target.Check(layout,Slots.Count,(i,key)=>{
                int matches=Resolve(i,key,out wanted[i],out bool empty);
                if(key=="")return matches;
                // Layout and ambiguity errors remain fatal. Collect every unavailable non-empty ID.
                if(matches==0){gaps.Add(i);canEmpty&=empty;return 1;}
                return matches;
            });
            if(reason!=null)throw new InvalidOperationException(reason);
            if(gaps.Count!=0 && (approved==null || !gaps.SequenceEqual(approved) || (leaveEmpty && !canEmpty)))
                throw new MissingStores(target,gaps,canEmpty);
            if(approved!=null && gaps.Count==0)throw new InvalidOperationException("Options changed. Select the preset again.");
            var before=Slots.Select(s=>s.GetValue()).ToArray();
            foreach(int i in gaps)
            {
                if(leaveEmpty){wanted[i]=null;continue;}
                var current=before[i];
                var station=Menu.Station(Slots[i]);
                if(current && (station?.weaponOptions==null || !station.weaponOptions.Contains(current)))
                    throw new InvalidOperationException("Recheck station "+(i+1)+".");
                wanted[i]=current;
            }
            float level=fuel.value;
            int colour=paint?paint.value:-1, next=-1;
            if(paint && liveries!=null && target.Livery!="")
                for(int i=0;i<liveries.Count;i++)if(Colour(i)==target.Livery){next=i;break;}
            bool applied=false;
            try
            {
                Stage(wanted);
                var load=MenuRoot.GenerateLoadoutFromDropdowns();
                for(int i=0;i<Slots.Count;i++)
                {
                    if(!wanted[i])continue;
                    var set=Menu.Station(Slots[i]);
                    if(set.BlockedByOtherHardpoint(load))throw new InvalidOperationException("Station "+(i+1)+" blocked.");
                    if(!Plugin.BlockTouching.Value || !Fit.Library.Offered || Fit.Library.Find(set)?.warnOnly==true)continue;
                    string at=Fit.Neighbours.Of(Slots[i])?.InTheWay(wanted[i]);
                    if(at!=null)throw new InvalidOperationException("Station "+(i+1)+" clashes with "+at+".");
                }
                applied=true;
                Finish(wanted,target.Fuel,next);
            }
            catch(Exception failure)
            {
                try {Stage(before);if(applied)Finish(before,level,colour);}
                catch(Exception rollback)
                {
                    Plugin.Log.LogError("Preset apply: "+failure+" Restore: "+rollback);
                    throw new InvalidOperationException("Restore failed. Reopen the aircraft.");
                }
                throw;
            }
            if(gaps.Count!=0)return "Loaded. "+(leaveEmpty?"Left empty":"Kept current")+" at "+
                (gaps.Count<=4?String.Join(", ",gaps.Select(i=>(i+1).ToString()).ToArray()):gaps.Count+" stations")+"."+
                (next<0 && target.Livery!=""?" Paint kept.":"");
            return next<0 && target.Livery!="" ? "Loaded. Current livery retained." : "Loaded "+target.Name;
        }
        void Stage(WeaponMount[] mounts)
        {
            for(int i=0;i<Slots.Count;i++)Slots[i].SetValue(mounts[i]);
            foreach(var s in Slots)s.UpdateSymmetry();
            Verify(mounts);
        }
        void Verify(WeaponMount[] mounts)
        {
            for(int i=0;i<Slots.Count;i++)
                if(Slots[i].GetValue()!=mounts[i])throw new InvalidOperationException("Station "+(i+1)+" rejected this load.");
        }
        void Finish(WeaponMount[] mounts,float amount,int index)
        {
            MenuRoot.UpdateWeapons(true);
            Verify(mounts);
            if(index>=0 && paint && index!=paint.value){paint.SetValueWithoutNotify(index);MenuRoot.SelectLivery();}
            fuel.SetValueWithoutNotify(amount);
            MenuRoot.ChangeFuelLevel();
        }
    }
}
#endif