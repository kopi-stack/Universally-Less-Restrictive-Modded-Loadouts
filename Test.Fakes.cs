// Stand-ins for offline tests. These files are never compiled into ULRML.dll.
using System;
using System.Collections.Generic;
using System.Reflection;
namespace BepInEx.Logging { public class StubLog { public void LogWarning(object x){Console.WriteLine("Expected simulation warning: "+x);} public void LogError(object x){throw new Exception(x.ToString());} public void LogInfo(object x){Console.WriteLine(x);} } }
namespace BepInEx
{
    public class BepInPlugin:Attribute {public BepInPlugin(string a,string b,string c){}}
    public class BepInDependency:Attribute {public BepInDependency(string a,string b){}}
    public class BaseUnityPlugin {public StubConfig Config=new StubConfig(); public Logging.StubLog Logger=new Logging.StubLog();}
    public class Entry<T>
    {
        T value;
        public Action<T> Write;
        public T Value{get{return value;}set{this.value=value;if(Write!=null)Write(value);}}
    }
    public class StubConfig
    {
        public string ConfigFilePath;
        public bool Audit;
        public bool SaveOnConfigSet=true;
        public void Save(){}
        public Dictionary<string,object> Settings=new Dictionary<string,object>();
        public Entry<T> Bind<T>(string group,string key,T val,string doc)
        {
            string name=group+"/"+key;
            object v;
            T initial=Settings.TryGetValue(name,out v)?(T)v:key=="AuditOnly" ? (T)(object)Audit : val;
            return new Entry<T>{Value=initial,Write=x=>Settings[name]=x};
        }
    }
    public static class Paths {public static string ConfigPath;}
}
namespace HarmonyLib
{
    public class HarmonyMethod {public int priority; public HarmonyMethod(Type t,string n){if(t.GetMethod(n,BindingFlags.Static|BindingFlags.NonPublic)==null)throw new Exception(n);}}
    public class Harmony {public Harmony(string n){} public static Patches GetPatchInfo(MethodInfo m){return Simulated.Hooks ? new Patches() : null;} public void Patch(MethodInfo a,HarmonyMethod b,HarmonyMethod c,object d,HarmonyMethod e,object f){} public void UnpatchSelf(){}}
    public class Priority {public const int First=800,Last=0;}
    public static class AccessTools {public static MethodInfo DeclaredMethod(Type t,string n,Type[] a){return t.GetMethod(n,BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static|BindingFlags.Instance,null,a,null);}}
}
namespace UnityEngine
{
    public class Object {public static implicit operator bool(Object o){return (object)o!=null;}}
    public class Transform:Object {}
    public class GameObject:Object
    {
        public Aircraft aircraft; public JammingPod jammer; public Missile missile;public MissileSeeker seeker;
        public T GetComponent<T>() where T:class {return aircraft as T ?? missile as T ?? seeker as T;}
        public T GetComponentInChildren<T>(bool b) where T:class {if(typeof(T)==typeof(JammingPod))return jammer as T;return aircraft==null ? aircraft as T : (aircraft as T ?? aircraft.weaponManager as T);}
    }
    public static class Time {public static float unscaledTime;}
}
namespace Blueprinter
{
    public static class Api { public enum State{NotStarted,Ready} public static State CurrentState; }
    namespace Ops {public class EncyclopediaLoader {private static void AddUnit(Encyclopedia e,UnitDefinition d){} private static void AddWeaponMount(Encyclopedia e,WeaponMount m){}}}
}
public class Encyclopedia:UnityEngine.Object
{
    public static Encyclopedia i;
    public List<AircraftDefinition> aircraft=new List<AircraftDefinition>();
    public List<WeaponMount> weaponMounts=new List<WeaponMount>();
    public List<INetworkDefinition> IndexLookup=new List<INetworkDefinition>();
    public static Dictionary<string,WeaponMount> WeaponLookup=new Dictionary<string,WeaponMount>();
    private void AfterLoad(){}
}
public interface INetworkDefinition {int? LookupIndex{get;set;}}
public class UnitDefinition:UnityEngine.Object {public string jsonKey; public UnityEngine.GameObject unitPrefab;}
public class AircraftDefinition:UnitDefinition{}
public class Airbase{}
public class WeaponManager:UnityEngine.Object
{
    public HardpointSet[] hardpointSets;
    public void SelectAIAircraftWeapons(Airbase a){}
    public T GetComponentInParent<T>() where T:class {return null;}
}
public class Aircraft:UnityEngine.Object {public PowerSupply supply=new PowerSupply(); public PowerSupply GetPowerSupply(){return supply;} public AircraftDefinition definition; public WeaponManager weaponManager;}
public class WeaponInfo:UnityEngine.Object
{public float costPerRound;public string weaponName,shortName,description;public UnityEngine.GameObject weaponIcon,weaponPrefab;
    public bool nuclear,strategic,cargo,troops,sling,gun,energy,jammer,jato,mountedUnit,hideInDisplay,bomb,glideBomb,missile;}
public class WeaponMount:UnityEngine.Object,INetworkDefinition
{
    public bool turret,radar,countermeasure,tailHook,slingloadHook,Cargo,Troops,GunAmmo,disabled;
    public int? LookupIndex{get;set;}
    public string jsonKey,mountName,description;
    public WeaponInfo info=new WeaponInfo();
    public UnityEngine.GameObject prefab=new UnityEngine.GameObject();
    public int ammo;
    public float mass,emptyCost,drag,RCS,emptyMass,emptyRCS,emptyDrag;
    public bool missileBay,GearSafety,GroundSafety;
    public bool IsAllowed(bool b){return !disabled;}
}
public class Hardpoint
{
    public void SpawnMount(){} public void RemoveMount(){} public UnityEngine.Transform transform=new UnityEngine.Transform();
    public object[] BuiltInWeapons,BuiltInTurrets,bayDoors;
}
public class HardpointSet
{
    public string name;
    public List<Hardpoint> hardpoints=new List<Hardpoint>{new Hardpoint()};
    public List<WeaponMount> weaponOptions=new List<WeaponMount>();
    public float massLimit;
}
public class LoadoutSelector{public void ShowHardpoints(){}}

public class MissileSeeker:UnityEngine.Object {}
public class Missile:UnityEngine.Object {public UnitDefinition definition;}
public class AircraftSelectionMenu {public void DisplayInfo(WeaponMount w){}}
public static class SteamManager {public static bool ClientInitialized=true;}
