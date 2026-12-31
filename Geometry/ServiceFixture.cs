// Offline contract tests for the production service transaction. No Unity runtime.
using System;
using System.Collections.Generic;
using System.Linq;
using NuclearOption.Networking;
using NuclearOption.SavedMission;

namespace UnityEngine { public static class Time { public static float time,unscaledTime; } }
namespace NuclearOption.MissionEditorScripts { internal class Empty {} }
namespace NuclearOption.Networking { internal class Player : Obj { public float Allocation=100; } }
namespace NuclearOption.SavedMission
{
    internal class Loadout
    {
        internal class Mount
        {
            public WeaponMount WeaponMount;
            internal static Mount FromWeaponMountSafe(WeaponMount w)=>new Mount{WeaponMount=w};
        }
        internal List<Mount> mounts;
        internal Loadout(List<Mount> m){mounts=m;}
    }
}
class Obj
{
    public static implicit operator bool(Obj o)=>o!=null;
    internal bool isActiveAndEnabled=true;
    internal Obj transform=>this;
    internal float position;
    internal GlobalPosition GlobalPosition()=>new GlobalPosition{pos=position};
    public WeaponManager manager;
    internal T GetComponentInChildren<T>(bool all) where T:class=>manager as T;
}
struct GlobalPosition { public float pos; }
class FastMath { public static bool InRange(GlobalPosition a,GlobalPosition b,float r)=>Math.Abs(a.pos-b.pos)<r; }
class LandingGear:Obj { public bool compressed=true; public bool WeightOnWheel(float t)=>compressed; }
class WeaponInfo:Obj { public bool cargo=false,troops=false,nuclear=false; public float massPerRound=20,costPerRound=3; }
class WeaponMount:Obj
{
    public string jsonKey;
    public int ammo=2;
    public float emptyCost=5;
    public bool Cargo=false,Troops=false;
    public WeaponInfo info=new WeaponInfo();
}
class HardpointSet
{
    public string name="Bay";
    public List<Obj> hardpoints=new List<Obj>{new Obj()};
    public List<WeaponMount> weaponOptions=new List<WeaponMount>();
    public Loadout.Mount mount;
}
class WeaponStation
{
    public WeaponInfo WeaponInfo;
    public int FullAmmo=2,remaining=1;
    public int GetAmmoTotal()=>remaining;
}
class WeaponManager:Obj
{
    public HardpointSet[] hardpointSets={new HardpointSet(),new HardpointSet()};
    public Loadout current;
    public Loadout GetCurrentLoadout()=>current;
    public float GetCurrentValue(bool all)=>8;
}
class WeaponChecker
{
    public static bool MountAllowedHardpoint(WeaponMount w,HardpointSet s)=>s.weaponOptions.Contains(w);
    public static bool MountAllowedHQ(WeaponMount w,FactionHQ h)=>true;
    public static bool MountAllowedAirbase(WeaponMount w,Airbase b)=>true;
    public static bool MountAllowedConflict(HardpointSet s,Loadout l)=>true;
    public static float GetMountCost(WeaponMount w,HardpointSet s)=>w.emptyCost+w.info.costPerRound*w.ammo;
}
class Airbase:Obj
{
    public Obj center=new Obj();
    public bool disabled=false;
    public FactionHQ CurrentHQ=null;
    public float radius=100;
    public float GetRadius()=>radius;
}
struct RunwayQuery {}
class FactionHQ:Obj
{
    internal Controller RearmMissionController=new Controller();
    internal List<Airbase> fields=new List<Airbase>();
    internal Airbase GetNearestAirbase(float p,float n,RunwayQuery q)=>fields.FirstOrDefault();
    internal IEnumerable<Airbase> GetAirbases()=>fields;
    internal bool ContainsAirbase(Airbase field)=>fields.Contains(field);
}
class Controller:Obj
{
    public List<Rearmer> Rearmers=new List<Rearmer>();
    public bool TryGetRearmer(Aircraft a,out Rearmer r){r=Rearmers.FirstOrDefault();return r!=null;}
}
class Unit:Obj
{
    public bool disabled=false;
    public FactionHQ NetworkHQ=new FactionHQ();
    public Rearmer rearmer;
    public T GetComponent<T>() where T:class=>rearmer as T;
    public void RpcUpdateRearmerCapacity(float value){rearmer.Capacity=value;}
}
class Rearmer:Obj
{
    public Unit attachedUnit=new Unit();
    public float Capacity=80,Range=30;
    public int requests;
    public GlobalPosition GetPosition()=>GlobalPosition();
    public bool ProcessRearmRequest(Aircraft a,out int code){code=0;requests++;return true;}
}
class Definition {public string jsonKey="test",unitName="Test";public Obj unitPrefab=new Obj();}
class Aircraft:Unit
{
    public WeaponManager weaponManager=new WeaponManager();
    public Player Player=new Player();
    public Definition definition=new Definition();
    public LandingGear gear=new LandingGear();
    public List<WeaponStation> weaponStations=new List<WeaponStation>();
    public bool IsHost=true,IsServer=true;
    public float radarAlt=0,speed=0;
    public int writes;
    public bool IsLanded()=>true;
    public T[] GetComponentsInChildren<T>(bool all) where T:class=>new T[]{gear as T};
    public Loadout loadout=>weaponManager.current;
    public Loadout Networkloadout
    {
        set
        {
            writes++;
            weaponManager.current=value;
            for(int i=0;i<value.mounts.Count;i++)weaponManager.hardpointSets[i].mount=value.mounts[i];
        }
    }
}
namespace ULRML.Fit
{
    class Entry { public HashSet<WeaponMount> addedSet=new HashSet<WeaponMount>(); }
    class Library { public static Entry Find(HardpointSet s)=>null; }
    class Hidden { public static bool Has(Entry e,WeaponMount m)=>false; }
    class Neighbours { public static string ServiceClash(HardpointSet[] s,WeaponMount[] w)=>null; }
}
namespace ULRML
{
    public sealed partial class Plugin
    {
        static void Assert(bool ok,string why){if(!ok)throw new Exception(why);}
        public static int Run()
        {
            const int total=36;
            for(int test=0;test<total;test++)
            {
                UnityEngine.Time.time=1;
                var a=new Aircraft();
                var r=new Rearmer();
                r.attachedUnit.rearmer=r;
                r.attachedUnit.NetworkHQ=a.NetworkHQ;
                a.NetworkHQ.RearmMissionController.Rearmers.Add(r);
                var old=new WeaponMount{jsonKey="old"};
                var next=new WeaponMount{jsonKey="new"};
                var groups=a.weaponManager.hardpointSets;
                a.definition.unitPrefab.manager=a.weaponManager;
                groups[0].weaponOptions.AddRange(new[]{old,next});
                groups[1].weaponOptions.Add(old);
                a.weaponManager.current=new Loadout(new[]{old,null}.Select(Loadout.Mount.FromWeaponMountSafe).ToList());
                for(int i=0;i<2;i++)groups[i].mount=a.loadout.mounts[i];
                a.weaponStations.Add(new WeaponStation{WeaponInfo=old.info});
                // Base scenarios start parked near its edge with no supply unit in range.
                var field=new Airbase{CurrentHQ=a.NetworkHQ};
                if(test>=17)
                {
                    a.position=99.9f;
                    a.NetworkHQ.fields.Add(field);
                    r.position=400;
                    a.NetworkHQ.RearmMissionController=null;
                }
                var area=ServiceArea.AirbaseOrPoint;
                switch(test)
                {
                    case 19:a.position=100.1f;break;
                    case 20:field.CurrentHQ=new FactionHQ();break;
                    case 21:field.disabled=true;break;
                    case 22:area=ServiceArea.PointOnly;break;
                    case 23:field.radius=0;break;
                    case 24:field.center=null;break;
                    case 25:a.gear.compressed=false;break;
                    case 26:a.speed=0.6f;break;
                    case 27:area=ServiceArea.AirbaseOnly;a.NetworkHQ.fields.Clear();
                        a.NetworkHQ.RearmMissionController=new Controller();r.position=a.position;
                        a.NetworkHQ.RearmMissionController.Rearmers.Add(r);break;
                    case 28:a.NetworkHQ.fields.Insert(0,new Airbase{CurrentHQ=a.NetworkHQ,radius=5});break;
                    case 29:a.position=90;a.speed=1.1f;break;
                    case 35:area=ServiceArea.AirbaseOnly;a.radarAlt=1.1f;break;
                }
                var b=new ServiceBay(a,area,test==26?0.5f:test==29?1.5f:1f,test==29?2f:0.5f,test==29?50:100);
                if(test>=19 && test<=27)
                {
                    Assert(b.Check(true)!=null && a.writes==0,"opening should be rejected "+test);
                    continue;
                }
                Assert(b.Check(true)==null,"opening");
                b.Prepare(null,null);
                if(test!=0 && test!=18)b.Stage(new Preset{Layout="Bay#1|Bay#1",Keys=new[]{"new","missing"}});
                b.Confirm();
                Assert(b.FinishAt>1 && a.writes==0 && r.requests==0 && r.Capacity==80,"preview only");
                if(test==29)Assert(b.FinishAt==6,"50% service duration rounded up");
                if(test!=2)UnityEngine.Time.time=200;
                switch(test)
                {
                    case 3:a.speed=1;break;
                    case 4:a.position=0.6f;break;
                    case 5:r.position=40;break;
                    case 6:a.gear.compressed=false;break;
                    case 7:a.IsHost=false;break;
                    case 8:r.attachedUnit.disabled=true;break;
                    case 9:r.attachedUnit.NetworkHQ=new FactionHQ();break;
                    case 10:a.Player.Allocation=0;break;
                    case 11:r.Capacity=20;break;
                    case 12:next.emptyCost++;break;
                    case 13:groups[0].weaponOptions.Remove(next);break;
                    case 14:next.info.nuclear=true;break;
                    case 15:a.Player=new Player();break;
                    case 16:a.NetworkHQ.RearmMissionController.Rearmers.Clear();break;
                    case 29:a.position+=1;break;
                    case 30:a.position=100.1f;break;
                    case 31:field.CurrentHQ=new FactionHQ();break;
                    case 32:field.disabled=true;break;
                    case 33:a.NetworkHQ.fields.Clear();break;
                    case 34:a.Player.Allocation=0;break;
                }
                string result=b.Commit();
                b.Commit();
                bool shouldWrite=test==1 || test==17 || test==18 || test==28 || test==29 || test==35;
                Assert(r.requests==(test==0?1:0) && a.writes==(shouldWrite?1:0),"case "+test+" "+result);
                Assert(r.Capacity==(test==1?40: test==11?20:80),"capacity "+test);
                if(test==18)Assert(groups[0].mount.WeaponMount==old,"base rearm retained existing rack");
                if(shouldWrite && test!=18)Assert(groups[0].mount.WeaponMount==next && groups[1].mount.WeaponMount==null,"preset recovery");
            }
            return total;
        }
    }
}
