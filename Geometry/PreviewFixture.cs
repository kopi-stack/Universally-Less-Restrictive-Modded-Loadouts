// Headless controls for exercising the real preset transaction, independent of game assemblies.
using System;
using System.Collections.Generic;
using ULRML;
using ULRML.Fit;
using UnityEngine.UI;
using TMPro;
namespace HarmonyLib
{
    class AccessTools { public static System.Reflection.FieldInfo Field(Type t,string n)=>t.GetField(n); }
}
class Live
{
    public static implicit operator bool(Live v)=>v!=null;
}
namespace UnityEngine.UI
{
    class Slider:Live { public float value=.25f; public void SetValueWithoutNotify(float n){value=n;} }
}
namespace TMPro
{
    class TMP_Dropdown:Live { public int value;public void SetValueWithoutNotify(int n){value=n;} }
}
class AircraftDefinition { public string unitName="Jet",jsonKey="jet-id"; }
class WeaponMount:Live { public string jsonKey;public bool hidden=false; }
class HardpointSet
{
    public string name="Wing";
    public List<int> hardpoints=new List<int>{1};
    public List<WeaponMount> weaponOptions=new List<WeaponMount>{null};
    public bool blocked=false;
    public bool BlockedByOtherHardpoint(object load)=>blocked;
}
class WeaponSelector:Live
{
    public HardpointSet set=new HardpointSet();
    public WeaponMount current;
    public WeaponMount GetValue()=>current;
    public void SetValue(WeaponMount w){current=w;}
    public void UpdateSymmetry(){}
}
class LoadoutSelector
{
    public List<WeaponSelector> weaponSelectors=new List<WeaponSelector>{new WeaponSelector(),new WeaponSelector()};
    public Slider fuelLevel=new Slider();
    public TMP_Dropdown liveryDropdown=new TMP_Dropdown();
    public List<(string,string)> liveryOptions=new List<(string,string)>{("A","A"),("B","B")};
    public bool fail=false;
    public int updates=0;
    public object GenerateLoadoutFromDropdowns()=>new object();
    public void SelectLivery(){}
    public void ChangeFuelLevel(){if(fail){fail=false;throw new InvalidOperationException("Refuel failed");}}
    public void UpdateWeapons(bool spawn){updates++;}
}
namespace ULRML
{
    class Plugin
    {
        public static Plugin Log=new Plugin();
        public static Plugin BlockTouching=new Plugin();
        public bool Value=true;
        public void LogError(string s){throw new Exception(s);}
    }
}
namespace ULRML.Fit
{
    class ShowListPatch
    {
        public static HardpointSet Station(WeaponSelector s)=>s.set;
        public static List<WeaponMount> Choices(WeaponSelector s)=>s.set.weaponOptions;
        public static WeaponMount MountOf(object m)=>(WeaponMount)m;
        public static bool IsEmpty(object option)=>option==null;
    }
    class Library
    {
        public static bool Offered=true;
        public HashSet<WeaponMount> addedSet=new HashSet<WeaponMount>();
        public bool warnOnly=false;
        public static Library Find(HardpointSet s)=>new Library{addedSet=new HashSet<WeaponMount>(s.weaponOptions)};
    }
    class Hidden { public static bool Has(Library l,WeaponMount m)=>m.hidden; }
    class Neighbours
    {
        public static bool conflict=false;
        public static Neighbours Of(WeaponSelector s)=>new Neighbours();
        public string InTheWay(WeaponMount w)=>conflict?"wing":null;
    }
}
public class PreviewChecks
{
    public static int Run()
    {
        int n=0;
        var menu=new LoadoutSelector();
        var left=menu.weaponSelectors[0];var right=menu.weaponSelectors[1];
        var a=new WeaponMount{jsonKey="aa"};var b=new WeaponMount{jsonKey="bb"};
        left.set.weaponOptions.Add(a);right.set.weaponOptions.Add(b);
        left.SetValue(a);
        var preview=new Preview(menu,new AircraftDefinition());
        var before=preview.Snapshot("Before");
        var p=new Preset{Aircraft="Jet",Source="Legacy",Name="Trial",Keys=new[]{"","bb",""},Fuel=.8f,Livery="B"};
        void Check(bool ok,string label){if(!ok)throw new Exception("Preview check failed "+label);n++;}
        void Refused(string label)
        {
            bool failed=false;
            try{preview.Apply(p);}catch(InvalidOperationException e){failed=e.Message.Contains(label);}
            Check(failed && before.SameLoad(preview.Snapshot("After")),label);
        }
        p.Aircraft="Other";Refused("Different aircraft");p.Aircraft="Jet";
        p.Keys[1]="lost";Refused("Unavailable");p.Keys[1]="bb";
        b.hidden=true;Refused("Unavailable");b.hidden=false;
        right.set.weaponOptions.Add(new WeaponMount{jsonKey="bb"});Refused("Ambiguous");right.set.weaponOptions.RemoveAt(2);
        right.set.blocked=true;Refused("blocked");right.set.blocked=false;
        Neighbours.conflict=true;Refused("clashes");Neighbours.conflict=false;
        Check(menu.updates==0,"no model respawn on validation errors");
        menu.fail=true;Refused("Refuel failed");
        Check(menu.updates==2,"single rollback");
        preview.Apply(p);
        Check(left.current==null && right.current==b && menu.fuelLevel.value==.8f && menu.liveryDropdown.value==1,"apply");
        preview.Apply(before);
        Check(before.SameLoad(preview.Snapshot("Undone")),"undo");
        p.Livery="missing";
        Check(preview.Apply(p).Contains("retained") && menu.liveryDropdown.value==0 && right.current==b,"optional livery");
        var matched=preview.Snapshot("Current");
        p.Keys[1]="retired";p.Keys[0]="aa";
        int[] missing=null;
        try {preview.Apply(p);} catch(MissingStores gap){missing=gap.Indices;}
        Check(missing!=null && missing.Length==1 && missing[0]==1 && matched.SameLoad(preview.Snapshot("Check")),"report only the missing station without applying");
        bool rejected=false;
        try{preview.Apply(p,new[]{0});}catch(MissingStores){rejected=true;}
        Check(rejected && matched.SameLoad(preview.Snapshot("Check")),"stale approval never skips another station");
        preview.Apply(p,missing);
        Check(left.current==a && right.current==b,"keep current on missing station and load the rest");
        preview.Apply(matched);
        Check(left.current==null && right.current==b,"undo recovery");
        right.set.blocked=true;
        rejected=false;
        try{preview.Apply(p,missing);}catch(InvalidOperationException ex){rejected=ex.Message.Contains("blocked");}
        Check(rejected && matched.SameLoad(preview.Snapshot("Check")),"recovery still checks station restrictions");
        right.set.blocked=false;
        p.Keys[0]="other_missing";
        rejected=false;
        try{preview.Apply(p,missing);}catch(MissingStores gap){rejected=gap.Indices.Length==2;}
        Check(rejected && matched.SameLoad(preview.Snapshot("Check")),"different missing list needs new consent");
        p.Keys[1]="bb";p.Keys[0]="aa";
        rejected=false;
        try{preview.Apply(p,missing);}catch(InvalidOperationException ex){rejected=ex.Message.Contains("changed");}
        Check(rejected && matched.SameLoad(preview.Snapshot("Check")),"newly available rack needs a fresh load");
        var local=preview.Snapshot("Local");
        local.Keys[0]="aa";local.Keys[1]="absent";local.Fuel=.45f;local.Livery="B";
        int updates=menu.updates;
        rejected=false;
        try{preview.Apply(local);}catch(MissingStores gap){rejected=gap.CanEmpty && gap.Indices.Length==1 && gap.Indices[0]==1;}
        Check(rejected && updates==menu.updates && matched.SameLoad(preview.Snapshot("Check")),"missing local prompts without mutating");
        preview.Apply(local,new[]{1},true);
        Check(left.current==a && right.current==null && menu.fuelLevel.value==.45f && menu.liveryDropdown.value==1,
            "empty only the missing local station and apply the rest");
        Check(local.Keys[1]=="absent","recovery keeps original preset ID");
        preview.Apply(matched);
        Check(matched.SameLoad(preview.Snapshot("Restored")),"undo restores previous rack fuel and paint");
        preview.Apply(local,new[]{1});
        Check(left.current==a && right.current==b,"local keep current");
        preview.Apply(matched);
        right.set.weaponOptions.Remove(null);
        rejected=false;
        try{preview.Apply(local,new[]{1},true);}catch(MissingStores gap){rejected=!gap.CanEmpty;}
        Check(rejected && matched.SameLoad(preview.Snapshot("Check")),"missing empty option cannot force blank");
        right.set.weaponOptions.Insert(0,null);
        left.set.blocked=true;
        rejected=false;
        try{preview.Apply(local,new[]{1},true);}catch(InvalidOperationException e){rejected=e.Message.Contains("blocked");}
        Check(rejected && matched.SameLoad(preview.Snapshot("Check")),"blocked compatible station rolls back");
        left.set.blocked=false;
        menu.fail=true;
        rejected=false;
        try{preview.Apply(local,new[]{1},true);}catch(InvalidOperationException e){rejected=e.Message.Contains("Refuel failed");}
        Check(rejected && matched.SameLoad(preview.Snapshot("Check")),"failure after emptying restores previous preview");
        local.Layout="changed";
        rejected=false;
        try{preview.Apply(local,new[]{1},true);}catch(InvalidOperationException e){rejected=e.Message.Contains("layout");}
        Check(rejected && matched.SameLoad(preview.Snapshot("Check")),"layout change still rejected");
        local.Layout=matched.Layout;
        right.set.weaponOptions.Add(new WeaponMount{jsonKey="absent"});
        rejected=false;
        try{preview.Apply(local,new[]{1},true);}catch(InvalidOperationException e){rejected=e.Message.Contains("changed");}
        Check(rejected && matched.SameLoad(preview.Snapshot("Check")),"returned weapon cancels leave empty");
        right.set.weaponOptions.RemoveAt(2);
        foreach(string source in new[]{"Legacy","Spiny"})
        {
            p.Source=source;p.Keys[0]="aa";p.Keys[1]="retired";
            preview.Apply(p,new[]{1},true);
            Check(left.current==a && right.current==null,source+" skip retired store");
            preview.Apply(matched);
            p.Keys[0]="missing too";
            rejected=false;
            try{preview.Apply(p,new[]{1},true);}catch(MissingStores gap){rejected=gap.Indices.Length==2;}
            Check(rejected && matched.SameLoad(preview.Snapshot("Check")),source+" new gap needs approval");
            preview.Apply(p,new[]{0,1},true);
            Check(left.current==null && right.current==null,source+" clear multiple stations");
            preview.Apply(matched);
        }
        p.Keys[0]="aa";p.Keys[1]="bb";
        b.hidden=true;
        preview.Apply(p,new[]{1},true);
        Check(left.current==a && right.current==null,"hidden optional rack can be skipped");
        b.hidden=false;
        preview.Apply(matched);
        bool typing=false;
        var mark=PresetFocus.Enter(true,ref typing);
        Check(typing && mark,"focus before chat checks");
        var nested=PresetFocus.Enter(true,ref typing);
        PresetFocus.Exit(nested,ref typing);
        Check(typing && !nested,"existing input focus preserved");
        PresetFocus.Exit(mark,ref typing);
        Check(!typing,"chat shortcut restored");
        mark=PresetFocus.Enter(false,ref typing);
        Check(!typing && !mark,"normal chat check unaffected");
        return n;
    }
}