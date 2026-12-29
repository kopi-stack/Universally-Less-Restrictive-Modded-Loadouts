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
        internal string Apply(Preset target)
        {
            if(target.Aircraft!=(target.Legacy?Unit:Id))throw new InvalidOperationException("Different aircraft.");
            var wanted=new WeaponMount[Slots.Count];
            string reason=target.Check(layout,Slots.Count,(i,key)=>{
                int matches=0;
                var set=Menu.Station(Slots[i]);
                var entry=Fit.Library.Find(set);
                foreach(object opt in Menu.Choices(Slots[i]))
                {
                    var m=Menu.MountOf(opt);
                    if(!m){if(key=="")return 1;continue;}
                    if(key=="" || m.jsonKey!=key || set?.weaponOptions==null || !set.weaponOptions.Contains(m))continue;
                    if(entry!=null && entry.addedSet.Contains(m) && Fit.Hidden.Has(entry,m))continue;
                    if(matches==0 || wanted[i]!=m)matches++;
                    wanted[i]=m;
                }
                return matches;
            });
            if(reason!=null)throw new InvalidOperationException(reason);
            var before=Slots.Select(s=>s.GetValue()).ToArray();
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