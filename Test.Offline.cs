using System;
using System.Reflection;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using ULRML;
using Steamworks;
using NuclearOption.Networking;

public class JammingPod:UnityEngine.Object{}
public class PowerSupply:UnityEngine.Object{}
public class WeaponChecker{ public static void GetAvailableWeaponsNonAlloc(){} }
public class Simulated { public static bool Hooks=true; }
namespace P220Primrose {public class Thorn {public void PostSpawnMount(){} public void PreRemoveMount(){}}}
namespace HarmonyLib
{
    public class Patch
    {
        public MethodInfo PatchMethod;
        public Patch(string name){PatchMethod=typeof(P220Primrose.Thorn).GetMethod(name);}
    }
    public class Patches
    {
        public Patch[] Prefixes={new Patch("PreRemoveMount")};
        public Patch[] Postfixes={new Patch("PostSpawnMount")};
    }
}
class Test
{
    static Encyclopedia book;
    static Plugin p;
    static int count;
    static void Check(bool ok,string text)
    {
        if(!ok)throw new Exception(text);
        Console.WriteLine("PASS "+text);count++;
    }
    static void Call(string fn,params object[] args)
    {
        var m=typeof(Plugin).GetMethod(fn,BindingFlags.Static|BindingFlags.Instance|BindingFlags.NonPublic);
        m.Invoke(m.IsStatic?null:p,args);
    }
    static WeaponMount Store(string id,float kg,bool jam)
    {
        var w=new WeaponMount{jsonKey=id,mass=kg,LookupIndex=book.IndexLookup.Count};
        w.info.jammer=jam;
        if(jam) w.prefab.jammer=new JammingPod();
        book.weaponMounts.Add(w); book.IndexLookup.Add(w); Encyclopedia.WeaponLookup.Add(id,w);
        return w;
    }
    static HardpointSet Station(string name, params WeaponMount[] mounts)
    {
        return new HardpointSet{name=name,weaponOptions=mounts.ToList()};
    }
    static Aircraft Make(string name,params HardpointSet[] sets)
    {
        var d=new AircraftDefinition{jsonKey=name,unitPrefab=new UnityEngine.GameObject()};
        var a=new Aircraft{weaponManager=new WeaponManager{hardpointSets=sets},definition=d};
        d.unitPrefab.aircraft=a;book.aircraft.Add(d);return a;
    }
    static WeaponMount Bomb(string key,int count,float mass)
    {
        var w=Store(key,mass,false);
        w.info.bomb=true;w.ammo=count;return w;
    }
    static string Status()
    {
        return File.ReadAllText(Path.Combine(BepInEx.Paths.ConfigPath,"ULRML","Session.txt"));
    }
    static void RackAndSessionTests()
    {
        FakeSession.Host();
        book=Encyclopedia.i=new Encyclopedia();
        Encyclopedia.WeaponLookup.Clear();
        var anchor=Bomb("stock",2,600);
        var unknown=Bomb("different",2,600);
        var limit=Station("Outer pylon",anchor);limit.massLimit=250;
        var pylon=Station("Outer pylon",anchor);
        var bay=Station("Weapon bay",anchor);
        var off=Station("Pylon",anchor);
        var locked=Station("Pylon",unknown);
        var unlocked=Station("Pylon",unknown);
        var normal=Station("Pylon",anchor);
        var stock=Station("Pylon",anchor);
        var blocked=Station("Pylon",anchor);
        Make("Stock",stock);
        p=new Plugin();Call("Awake");Call("Capture",book);
        Make("NewPlane",pylon,bay,limit);
        Make("OptOut",off);Make("Locked",locked);Make("Unlocked",unlocked);
        Make("Normal",normal);Make("Block",blocked);
        var autoWing=Station("Pylon",anchor);
        var autoBay=Station("Weapon bay",anchor);
        Make("Automatic",autoWing,autoBay);
        var two=Bomb("FutureTwo",2,240);
        var four=Bomb("FutureFour",4,300);
        var six=Bomb("FutureSix",6,400);
        var eight=Bomb("FutureEight",8,500);
        var fifty=Bomb("FutureInternal",50,590);
        var bad=Bomb("Disabled",1,10);bad.disabled=true;
        var nuke=Bomb("Flagged",1,1);nuke.info.nuclear=true;
        var mismatch=Bomb("BadIndex",2,220);mismatch.LookupIndex=0;
        var over=Bomb("TooHeavy",1,650);
        var risk=Bomb("TooltipRisk",2,100);
        var prefab=risk.info.weaponPrefab=new UnityEngine.GameObject();
        Check(Plugin.HoverIssue(risk)==null,"no icon uses ordinary display path");
        risk.info.weaponIcon=new UnityEngine.GameObject();
        Check(Plugin.HoverIssue(risk).Contains("MissileSeeker"),"missing seeker detected");
        prefab.seeker=new MissileSeeker();
        Check(Plugin.HoverIssue(risk).Contains("no Missile"),"missing projectile component detected");
        prefab.missile=new Missile();
        Check(Plugin.HoverIssue(risk).Contains("definition"),"missing missile definition detected");
        prefab.missile.definition=new UnitDefinition();
        Check(Plugin.HoverIssue(risk)==null,"complete tooltip permitted");
        prefab.seeker=null;
        var many=Bomb("TooMany",9,250);
        var source=Station("External Pylon",anchor,two,four,six,eight,bad,nuke,mismatch,over,many,risk);
        Make("Donor",source,Station("Internal bay",anchor,fifty));
        Call("Refresh",true);
        Check(pylon.weaponOptions.Count==1 && SteamFriends.Data==null,"host must explicitly opt in");
        Check(Status().Contains("0 applied") && Status().Contains("EnableWhenHosting = true"),"inactive host receives actionable status");
        var inactive=book.aircraft.First(d=>d.jsonKey=="NewPlane").unitPrefab.aircraft;
        var state=new object[]{inactive.weaponManager,inactive,null};
        Call("StartAI",state);
        Check(!(bool)state[2],"no AI scope while host disabled");
        Call("OnDestroy");
        p=new Plugin();
        var config=p.Config.Settings;
        config["Session/EnableWhenHosting"]=true;
        config["Aircraft.OptOut/Enabled"]=false;
        config["Aircraft.NewPlane/TrialLargerRacks"]=true;
        config["Aircraft.NewPlane/ApproveLarger"]="0:FutureSix,0:FutureEight,1:FutureInternal,0:TooMany";
        config["Aircraft.Block/Block"]="0:FutureTwo";
        config["Aircraft.Block/AutoFitRacks"]=false;
        config["Aircraft.Normal/AutoFitRacks"]=false;
        config["Aircraft.Unlocked/OverrideRestrictions"]=true;
        Call("Awake");
        foreach(var d in book.aircraft.Skip(1))Call("AddedUnit",book,d);
        foreach(var w in book.weaponMounts.Skip(2))Call("AddedWeapon",book,w);
        Call("Refresh",true);
        Check(Status().StartsWith("ACTIVE") && Status().Contains("Active during this run=True"),"applied status recorded");
        Check(!pylon.weaponOptions.Contains(risk) && source.weaponOptions.Contains(risk),"tooltip exclusion preserves donor original");
        Check(File.ReadAllText(Path.Combine(BepInEx.Paths.ConfigPath,"ULRML","Compatibility.tsv")).Contains("TooltipRisk\ttooltip risk"),"tooltip risk in report");
        Call("TraceHover",risk,new NullReferenceException());
        Call("TraceHover",risk,new NullReferenceException());
        Check(normal.weaponOptions.SequenceEqual(new[]{anchor,two}),"manual AutoFitRacks opt-out keeps strict count ceiling");
        Check(autoWing.weaponOptions.Contains(eight) && !autoWing.weaponOptions.Contains(many),"default rack selection observes eight-round pylon ceiling");
        Check(autoBay.weaponOptions.SequenceEqual(new[]{anchor,fifty}),"default rack selection supports existing 50-round bay");
        Check(!autoWing.weaponOptions.Contains(fifty) && !autoBay.weaponOptions.Contains(eight),"internal and external donor lists separated");
        Check(pylon.weaponOptions.Contains(four) && pylon.weaponOptions.Contains(six) && pylon.weaponOptions.Contains(eight),"4 trial, 6 and 8 exact approvals");
        Check(pylon.weaponOptions.Count==5 && !pylon.weaponOptions.Contains(fifty),"external excludes over-limit, nuclear, disabled, invalid and internal mounts");
        Check(bay.weaponOptions.SequenceEqual(new[]{anchor,fifty}),"registered 50 round internal mount only");
        Check(limit.weaponOptions.SequenceEqual(new[]{anchor,two}),"pylon mass limit enforced in trial mode");
        Check(off.weaponOptions.Count==1 && stock.weaponOptions.Count==1,"individual opt-out and stock protection");
        Check(locked.weaponOptions.Count==1 && unlocked.weaponOptions.Contains(two),"only selected aircraft relaxes the shared-mount restriction");
        Check(blocked.weaponOptions.Count==1,"individual group block");
        var token=SteamFriends.Data;
        Check(token!=null && token.Length==69,"host publishes the effective plan");
        var net=NetworkManagerNuclearOption.i;
        net.Client.IsConnected=false;Call("Update");
        Check(Status().StartsWith("INACTIVE") && Status().Contains("Active during this run=True"),"disconnected status retains history");
        Check(pylon.weaponOptions.Count==1 && SteamFriends.Data==null,"disconnect rolls back and withdraws marker");
        net.Client.IsConnected=true;net.Client.IsHost=false;net.Server.Active=false;
        Call("Refresh",true);Check(pylon.weaponOptions.Count==1,"unmodded host denied");
        SteamFriends.Data="wrong";Call("Refresh",true);Check(pylon.weaponOptions.Count==1,"different plan denied");
        SteamFriends.Data=token;
        var sock=(Mirage.SteamworksSocket.SteamConnection)net.Client.Player.ConnectionHandle;
        sock.SteamID=new CSteamID();Call("Refresh",true);Check(pylon.weaponOptions.Count==1,"wrong Steam peer denied");
        sock.SteamID=SteamUser.Owner;SteamUtils.Clock=1061;Call("Refresh",true);
        Check(pylon.weaponOptions.Count==1,"expired approval denied");
        SteamUtils.Clock=1000;Call("Refresh",true);
        Check(pylon.weaponOptions.Contains(four),"matching Steam peer enabled");
        SteamFriends.Data=null;Call("Refresh",true);Check(pylon.weaponOptions.Count==1,"revocation restores originals");
        FakeSession.Host();
        source.weaponOptions.Remove(four);
        book.weaponMounts.Remove(four);Encyclopedia.WeaponLookup.Remove(four.jsonKey);
        Call("Refresh",true);Check(!pylon.weaponOptions.Contains(four) && pylon.weaponOptions.Contains(two),"removed donor no longer offered");
        SteamManager.ClientInitialized=false;SteamFriends.Data="untouched";
        Call("OnApplicationQuit");Call("Update");
        Check(pylon.weaponOptions.Count==1 && SteamFriends.Data=="untouched" && Status().Contains("Stopped"),"quit restores options without calling a stopped Steam client");
        Call("OnDestroy");
        Check(pylon.weaponOptions.SequenceEqual(new[]{anchor}),"clean teardown after session switches");
        Check(Plugin.Section("a[b]")!=Plugin.Section("a%005Bb%005D"),"config ID escaping");
    }
    static WeaponMount MissileRack(string key,float mass)
    {
        var w=Store(key,mass,false);w.info.missile=true;w.ammo=1;return w;
    }
    static void ExtendedTests()
    {
        SteamManager.ClientInitialized=true;
        FakeSession.Host();
        book=Encyclopedia.i=new Encyclopedia();
        Encyclopedia.WeaponLookup.Clear();
        var air=MissileRack("AAM_Sidebay",60);
        var tip=MissileRack("AAM_Wingtip",70);
        var rocket=MissileRack("Rocket_A",70);
        Make("Original",Station("Bay",air));
        p=new Plugin();
        var c=p.Config.Settings;
        c["Session/EnableWhenHosting"]=true;
        c["Aircraft.Test/UseStationLimitGroups"]="3,4";
        c["Aircraft.Test/SkipGroups"]="6";
        c["Aircraft.Test/SameRoleGroups"]="7";
        c["Aircraft.Off/ExtendedStations"]=false;
        c["Aircraft.Test/AutoFitRacks"]=false;
        c["Aircraft.Strict/Profile"]="Realistic";
        c["Aircraft.Strict/AutoFitRacks"]=true;
        c["Aircraft.Strict/ApproveLarger"]="0:AAM_Internal_Pair";
        c["Aircraft.Strict/TrialLargerRacks"]=true;
        Call("Awake");Call("Capture",book);
        var bay=Station("Heater Bays",air);
        var edge=Station("Wing-tip rail",tip);
        var rail=Station("Rocket Rails",rocket);
        var high=Station("Side bay",air);high.massLimit=80;
        var noLimit=Station("Heater bay",air);
        var aux=Station("Left aux",tip);
        var skip=Station("Fuselage R",tip);
        var normal=Station("Pylon",tip);
        var unnamed=Station(null,tip);
        var disabled=Station("Heater Bays",air);
        var tiny=Station("Heater Bays",MissileRack("IRM1_Sidebay_Tiny",20));
        var fixedSet=Station("Wingtip",tip);fixedSet.hardpoints[0].transform=null;
        var ac=Make("Test",bay,edge,rail,high,noLimit,aux,skip,normal,unnamed,tiny,fixedSet);
        Make("Off",disabled);
        var phantom=Station("Heater Pylons",tip);
        var automatic=Station("Heater Bays",air);
        var conservative=Station("Heater Bays",air);
        Make("F4E_Phantom",phantom);
        Make("Auto",automatic);Make("Strict",conservative);
        var light=MissileRack("SRIRM_Internal",50);
        var heavier=MissileRack("QAAM_Internal",75);
        var tooHeavy=MissileRack("AAM_Internal",81);
        var multi=MissileRack("AAM_Internal_Pair",55);multi.ammo=2;
        var outside=MissileRack("AAM_External",50);
        var rockets=MissileRack("Rocket_B",40);
        Make("Donor",Station("Bay",light,heavier,tooHeavy,multi,Bomb("Bomb_Internal",1,10)),
            Station("Pylon",outside,rockets,MissileRack("AGM_External",30)));
        Call("Refresh",true);
        Check(bay.weaponOptions.SequenceEqual(new[]{air,light}),"heater accepts one same-role internal rack within reference mass and count");
        Check(phantom.weaponOptions.Count==1,"Phantom spawn filter respected by default");
        Check(automatic.weaponOptions.Contains(multi) && !automatic.weaponOptions.Contains(heavier),"auto-fit on by default and keeps weight limit");
        Check(!conservative.weaponOptions.Contains(multi),"realistic rejects count overrides");
        Check(edge.weaponOptions.SequenceEqual(new[]{tip,outside}),"wingtip references stay local and external");
        Check(rail.weaponOptions.SequenceEqual(new[]{rocket,rockets}),"rocket rail keeps role");
        Check(high.weaponOptions.Contains(heavier) && !high.weaponOptions.Contains(tooHeavy),"explicit positive station limit controls wider match");
        Check(!noLimit.weaponOptions.Contains(heavier) && tiny.weaponOptions.Count==1,"missing limit and lightweight bay retain reference cap");
        Check(aux.weaponOptions.Contains(outside) && unnamed.weaponOptions.Contains(outside),"auxiliary and unnamed conventional groups");
        Check(normal.weaponOptions.Contains(outside),"opt-in same role on ordinary pylon");
        Check(skip.weaponOptions.Count==1 && disabled.weaponOptions.Count==1 && fixedSet.weaponOptions.Count==1,"group skip, opt-out and missing transform");
        var preview=Station("Side bay",air);preview.massLimit=80;
        var sets=(HardpointSet[])ac.weaponManager.hardpointSets.Clone();sets[3]=preview;
        Call("BeforeHangar",new Aircraft{definition=ac.definition,weaponManager=new WeaponManager{hardpointSets=sets}});
        Check(preview.weaponOptions.Contains(heavier),"preview honours station limit opt-in");
        Call("OnDestroy");
        Check(bay.weaponOptions.Count==1 && preview.weaponOptions.Count==1 && edge.weaponOptions.Count==1,"extended rollback");
    }
    static void NewPolicyTests()
    {
        Check(Policy.Mode("realistic",FitMode.Balanced)==FitMode.Realistic,"profile case");
        Check(Policy.Mode("Inherit",FitMode.Unrestricted)==FitMode.Unrestricted,"inherited mode");
        Check(Policy.Mode("2",FitMode.Balanced)==FitMode.Balanced,"unknown profile falls back");
        Check(!Policy.Accept(FitMode.Balanced,"warning clips 3"),"balanced blocks intersection");
        Check(!Policy.Accept(FitMode.Realistic,"warning gap"),"realistic blocks gap");
        Check(Policy.Accept(FitMode.Unrestricted,"warning launch direction"),"experimental warning");
        Check(!Policy.Accept(FitMode.Unrestricted,"unverified geometry"),"missing mesh is never a pass");
        Check(!Policy.Accept(FitMode.Unrestricted,"cache miss without graphics device"),"missing headless cache");
        Check(Policy.Accept(FitMode.Realistic,null),"clear shape accepted");
        Check(!Policy.AI(true,FitMode.Unrestricted) && Policy.AI(true,FitMode.Balanced),"experimental AI isolation");
        string a=new string('A',64),b=new string('B',64);
        Check(Policy.Peer(400,400,a,a),"matching peer");
        Check(!Policy.Peer(399,400,a,a),"protocol mismatch");
        Check(!Policy.Peer(400,400,a,b),"different plan");
        Check(!Policy.Peer(400,400,null,null),"incomplete plan");
        FakeSession.Host();
        NetworkManagerNuclearOption.i.Client=null;
        p=new Plugin();
        p.Config.Settings["Session/EnableWhenHosting"]=true;
        Call("Awake");Call("Refresh",true);
        Check(Status().Contains("Dedicated hosting requires"),"dedicated host opt-in");
        Call("OnDestroy");
        p=new Plugin();
        p.Config.Settings["Session/EnableWhenHosting"]=true;
        p.Config.Settings["Session/RequireMatchingPeers"]=true;
        Call("Awake");Call("Refresh",true);
        Check(Status().StartsWith("ACTIVE"),"dedicated host with peer checks");
        NetworkManagerNuclearOption.i.Server.Active=false;Call("Update");
        Check(Status().StartsWith("INACTIVE"),"dedicated stop restores session");
        Call("OnDestroy");
    }
    static void SamIntegrationTests()
    {
        FakeSession.Host();
        book=Encyclopedia.i=new Encyclopedia();
        Encyclopedia.WeaponLookup.Clear();
        var anchor=Store("aam_stock",500,false);anchor.info.missile=true;anchor.ammo=1;
        var sam=Store("air_tyen_SAM_Radar1_single",300,false);sam.info.missile=true;sam.ammo=1;
        var donor=Station("Wing pylon",sam);
        var target=Station("Wing pylon",anchor);
        var other=Station("Wing pylon",anchor);
        var light=Station("Wing pylon",anchor);light.massLimit=200;
        Make("Donor",donor);Make("F4E_Phantom",target,other,light);
        for(int pass=0;pass<4;pass++)
        {
            p=new Plugin();
            p.Config.Settings["Session/EnableWhenHosting"]=true;
            p.Config.Settings["Matching/IncludeLegacySAMs"]=pass!=0;
            p.Config.Settings["Aircraft.F4E_Phantom/TryPhantom"]=pass!=1;
            if(pass==2)p.Config.Settings["Aircraft.F4E_Phantom/Block"]="0:"+sam.jsonKey;
            Call("Awake");
            Call("AddedWeapon",book,sam);
            var routes=(Compatibility)typeof(Plugin).GetField("compatibility",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(p);
            routes.Record("F4EPhantom",new[]{0,2},sam.jsonKey);
            Call("Refresh",true);
            Check(target.weaponOptions.Contains(sam)==(pass==3),"SAM alias honours pack opt-in, Phantom guard and block list, case "+pass);
            Check(!other.weaponOptions.Contains(sam) && !light.weaponOptions.Contains(sam),"alias respects station and mass, case "+pass);
            Call("OnDestroy");
        }
        Check(target.weaponOptions.SequenceEqual(new[]{anchor}) && donor.weaponOptions.SequenceEqual(new[]{sam}),"alias shutdown restores original racks");
    }
    static void PanelSizingTests()
    {
        Check(PanelSizing.Limit(-20)==70 && PanelSizing.Limit(500)==160,"panel preference bounds");
        Check(PanelSizing.Limit(125)==125,"continuous sizing retains intermediate percentages");
        Check(PanelSizing.Drag(1,70,94,470)==120,"drag down-left enlarges panel");
        Check(PanelSizing.Drag(1,-70,-94,470)==80,"drag up-right shrinks panel");
        Check(PanelSizing.Drag(1,0,0,472)==100,"no drift without movement");
        Check(PanelSizing.Drag(1,1000,1000,472)==160 && PanelSizing.Drag(1,-500,-500,472)==70,"drag stops at bounds");
        var normal=PanelSizing.Fit(1920,1080,474,100,0,0);
        Check(normal.Scale==1 && normal.X==0 && normal.Y==0,"reset keeps default panel on screen");
        var folded=PanelSizing.Fit(1280,720,32,160,0,0);
        var open=PanelSizing.Fit(1280,720,474,160,0,0);
        Check(folded.Scale==1.6f && open.Scale<folded.Scale && open.Scale>1,"expanded panel respects height");
        Check(PanelSizing.Fit(1920,1080,474,160,0,0).Scale==1.6f,"larger canvas restores full preference");
        bool inside=true;
        foreach(int width in new[]{300,640,1280,1920,3440})
        foreach(int height in new[]{240,480,720,1080,1440})
        foreach(int panel in new[]{32,215,329,474})
        foreach(int percent in new[]{70,100,117,160})
        foreach(int x in new[]{-5000,0,5000})
        foreach(int y in new[]{-5000,0,5000})
        {
            var fit=PanelSizing.Fit(width,height,panel,percent,x,y);
            float right=width-14+fit.X,top=height*.5f+fit.Y+panel*fit.Scale*.5f;
            inside&=fit.Scale>0 && right<=width-7.99f && right-fit.Scale*PanelSizing.Width>=7.99f &&
                top<=height-7.99f && top-panel*fit.Scale>=7.99f;
        }
        Check(inside,"3,600 canvas, size, content and drag combinations keep controls in bounds");
    }
    static void UpdateTests()
    {
        var aliases=new Compatibility();
        var warnings=new List<string>();
        Action<string,string,string,string> log=(category,oldKey,status,details)=>warnings.Add(status);
        aliases.Record("F4EPhantom",new[]{2,-1,2},"sam");
        aliases.Record("Absent",new[]{1},"w");
        aliases.Resolve(new[]{"F4E_Phantom"},log);
        Check(aliases.At("F4E_Phantom",2).SetEquals(new[]{"sam"}) && aliases.At("F4E_Phantom",1)==null,
            "recover only named station and mount");
        Check(aliases.At("F4E_Phantom",-1)==null && warnings.Contains("absent aircraft"),"skip invalid and absent targets");
        aliases.Resolve(new[]{"F4E_Phantom","F4E-Phantom"},log);
        Check(aliases.At("F4E_Phantom",2)==null && warnings.Contains("ambiguous aircraft"),"drop ambiguous aliases after a pack change");
        aliases.Resolve(new[]{"F4EPhantom","F4E_Phantom"},log);
        Check(aliases.At("F4E_Phantom",2)==null && aliases.At("F4EPhantom",2)==null,"leave exact requests to Blueprinter");
        var sam=new WeaponMount{jsonKey="air_tyen_SAM_Radar1_single",mass=350,ammo=1};
        sam.info.missile=true;
        Check(Plugin.Describe(sam,false).Kind=="air","recognise SAM Radar1 missile");
        sam.jsonKey="air_tyen_SAM_Radar2_double_internal";sam.ammo=2;
        Check(Plugin.Describe(sam,true)!=null,"recognise SAM Radar2 internal missile");
        sam.radar=true;Check(Plugin.Describe(sam,true)==null,"never borrow radar hardware");sam.radar=false;
        sam.info.nuclear=true;Check(Plugin.Describe(sam,true)==null,"never borrow nuclear missile");sam.info.nuclear=false;
        sam.ammo=1;Check(Plugin.Describe(sam,true)==null,"mismatched SAM rack count rejected");
        sam.jsonKey="air_tyen_SAM_Radar2nuke_single";
        Check(Plugin.Describe(sam,false)==null,"nuclear ID rejected even without flag");
        sam.jsonKey="other_radar_single";Check(Plugin.Describe(sam,false)==null,"unknown radar ID stays excluded");

        var a=new WeaponMount{mountName="AGM-76 Axaltl x 3",ammo=3,mass=240,jsonKey="one"};
        a.info.missile=true;
        var b=new WeaponMount{mountName=a.mountName,ammo=3,mass=240,jsonKey="two",info=a.info};
        var rows=new[]{a,b,null};var on=new[]{true,true,true};var added=new[]{true,false,false};
        Check(Picker.Duplicates(rows,2,on,added).SequenceEqual(new[]{true,false,false}),"prefer native option and retain empty row");
        Check(Picker.Duplicates(rows,0,on,added).SequenceEqual(new[]{false,true,false}),"preserve equipped option");
        Check(Picker.Duplicates(rows,2,new[]{true,false,true},added)[1],"prefer usable duplicate");
        b.mass=245;Check(!Picker.Duplicates(rows,2,on,added).Any(h=>h),"different mass retained");b.mass=240;
        b.ammo=2;Check(!Picker.Duplicates(rows,2,on,added).Any(h=>h),"different count retained");b.ammo=3;
        b.info=new WeaponInfo{missile=true};
        Check(!Picker.Duplicates(rows,2,on,added).Any(h=>h),"different projectile retained");
        Check(rows[1]==b && b.jsonKey=="two","folding cannot change preset IDs");
        var text=Picker.WithCapacity(a,6,"Author text");
        Check(text.Contains("Max 6 per mount") && text.EndsWith("Author text"),"maximum and native description");
        Check(Picker.WithCapacity(a,6,text)==text && Picker.WithCapacity(a,0,"n/a").Length>4,"avoid duplicate hint and fill blank description");
        var file=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"test-results",Guid.NewGuid().ToString("N")+".tsv");
        var data=new PresetBook(file);
        var local=new Preset{Name="Original",Aircraft="A",Layout="2",Keys=new[]{"two",""},Fuel=.7f,Livery="blue"};
        data.Commit(null,local);data.Rename(local," New name ");
        var check=new PresetBook(file);
        var renamed=check.Find("A","New name");
        Check(renamed!=null && renamed.SameLoad(local) && renamed.Layout==local.Layout && check.Find("A","Original")==null,
            "rename persists payload, livery, fuel and layout");
        bool caught=false;
        try{data.Rename(local,"Stale");}catch(InvalidOperationException){caught=true;}
        Check(caught,"reject stale rename");
        var next=Preset.Decode(local.Encode());check.Commit(null,next);
        caught=false;try{check.Rename(next,"new NAME");}catch(InvalidOperationException){caught=true;}
        Check(caught && check.Find("A","Original")==next,"reject name collision without replacing either save");
        var lines=new[]{"[Aircraft:B:DEFAULT]","Saved = true","Fuel = 0.25","Hardpoint_0 = sam"};
        var legacy=lines.Select(x=>x.Replace("0.25","0.42")).ToArray();
        check.Import(lines,"Spiny");check.Import(legacy,"Legacy");
        var foreign=check.For("A2","B").First();
        check.Rename(foreign,"Sam / patrol");
        var again=new PresetBook(file);again.Import(lines,"Spiny");again.Import(legacy,"Legacy");
        var imported=again.For("A2","B").ToArray();
        Check(again.Label(imported[0])=="Sam / patrol" && again.Label(imported[1])=="DEFAULT","import aliases persist per source");
        Check(imported[0].Name=="DEFAULT" && imported[0].SameLoad(foreign),"rename keeps imported source identity");
        again.SetHidden(imported[0],true);again.Rename(imported[0],"DEFAULT");
        Check(again.IsHidden(imported[0]) && again.Label(imported[0])=="DEFAULT","reset alias preserves hidden state");
    }
    static void PickerTests()
    {
        var one=new WeaponMount{jsonKey="A1",mountName="AIM-9X",ammo=1,mass=70};
        var four=new WeaponMount{jsonKey="A4",mountName="4x AIM-9X",ammo=4,mass=305};
        var alternate=new WeaponMount{jsonKey="A4b",mountName="AIM-9X (x4)",ammo=4};
        var eight=new WeaponMount{jsonKey="A8",mountName="AIM-9X x8",ammo=8};
        var blocked=new WeaponMount{jsonKey="A50",mountName="AIM-9X x50",ammo=50};
        foreach(var m in new[]{one,four,alternate,eight,blocked})m.info.missile=true;
        Check(Picker.Maximum(one,new[]{one,four,alternate,eight})==8,"native dropdown capacity");
        eight.info.nuclear=true;
        Check(Picker.Maximum(one,new[]{null,four,eight})==4,"strategic variants ignored");
        four.info.missile=false;four.info.bomb=true;
        Check(Picker.Maximum(one,new[]{one,four})==1,"other roles ignored");
        Check(Picker.Maximum(one,new WeaponMount[0])==0,"empty selector");
        Check(Picker.Name(alternate)=="AIM-9X","preserve model numbers");
        Check(Picker.Describe(one).Contains("70 kg") && Picker.Describe(one).Contains("Missile"),"weapon metadata fallback");
        one.description="Mount text";one.info.description="No description";
        Check(Picker.Describe(one)=="Mount text","placeholder description fallback");
        one.info.description="Author text";
        Check(Picker.Describe(one)=="Author text","author text wins");
        var hardware=new WeaponMount{jsonKey="RadarKit",radar=true,info=null};
        Check(Picker.Describe(hardware).Contains("RadarKit"),"equipment without info or ammo");
        Check(Picker.Describe(null).Length>0,"empty station text");
    }
    static void PresetTests()
    {
        var radar=new WeaponMount{jsonKey="radar",radar=true,info=null};
        Check(Picker.Maximum(radar,new[]{radar})==1,"uncounted equipment is one unit");
        var special=new WeaponMount{mountName="Test missile",ammo=2};
        var regular=new WeaponMount{mountName="Test missile",ammo=8};
        special.info.nuclear=true;
        Check(Picker.Maximum(special,new[]{special,regular})==2,"special stores retain their own max");
        var file=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"test-results",Guid.NewGuid().ToString("N")+".tsv");
        var data=new PresetBook(file);
        var lines=new[]{"[Aircraft:A:DEFAULT]","Saved = true","Hardpoint_1 = ","Fuel = 0.25","Hardpoint_0 = p=2","Livery = (Builtin,0)",
            "[Aircraft:A:Lost]","Saved = false","Hardpoint_0 = a","Fuel = 0.1",
            "[Aircraft:A:Gap]","Hardpoint_2 = a","Saved = true","Fuel = 0.3",
            "[Aircraft:A:Invalid]","Hardpoint_0 = a","Saved = true","Fuel = NaN"};
        Check(data.Import(lines,"Legacy")==1,"skip deleted, gapped and malformed imports");
        Check(data.Import(lines,"Spiny")==0,"deduplicate matching imports");
        Check(data.Import(lines.Select(s=>s.Replace("p=2","q")),"Spiny")==1,"retain differing same-name imports");
        Check(!File.Exists(file),"no writes on discovery");
        var preset=data.For("id","A").First();
        Check(preset.Keys.SequenceEqual(new[]{"p=2",""}) && preset.Livery=="(Builtin,0)" && preset.Fuel==.25f,"legacy order, livery, fuel and blanks");
        Check(!data.For("id","a").Any(),"case-sensitive unit names");
        Check(preset.Check("",1,(i,k)=>1)==null,"ignore blank padding");
        Check(preset.Check("",0,(i,k)=>1)!=null && preset.Check("",3,(i,k)=>1)!=null,"reject missing stations or weapons beyond end");
        Check(preset.Check("",2,(i,k)=>0)!=null && preset.Check("",2,(i,k)=>2)!=null,"reject unavailable and ambiguous weapons");
        bool caught=false;
        try{data.Commit(preset,null);}catch(InvalidOperationException){caught=true;}
        Check(caught && !File.Exists(file),"local file writer rejects foreign entries");
        var fresh=new Preset{Aircraft="id",Name="Test + 50% / β",Layout="A|B",Keys=new[]{"ab\t=1",""},Fuel=.4f,Livery="Paint #1"};
        Check(fresh.Check("B|A",2,(i,k)=>1)!=null,"reject reordered local layouts");
        Check(!Preset.ValidName(" ") && !Preset.ValidName("<b>") && !Preset.ValidName(new string('a',41)),"guard names");
        data.Commit(null,fresh);
        var loaded=new PresetBook(file);
        var p=loaded.Find("id",fresh.Name.ToUpperInvariant());
        Check(p!=null && p.SameLoad(fresh) && p.Name==fresh.Name && p.Layout==fresh.Layout,"saved preset round trip");
        Check(loaded.Find("other",p.Name)==null,"isolate aircraft");
        caught=false;
        try{loaded.Commit(null,fresh);}catch(InvalidOperationException){caught=true;}
        Check(caught,"protect against unintended overwrite");
        fresh.Fuel=.75f;
        loaded.Commit(p,fresh);
        Check(new PresetBook(file+".bak").Find("id",p.Name).Fuel==.4f && new PresetBook(file).Find("id",p.Name).Fuel==.75f,"replace and backup");
        caught=false;
        try{data.Commit(fresh,null);}catch(IOException){caught=true;}
        Check(caught && data.Find("id",p.Name)!=null,"stale snapshot blocked, memory preserved");
        loaded.Delete(fresh);
        Check(!new PresetBook(file).For("id","A").Any(),"delete a local preset");
        Check(new PresetBook(file+".bak").Find("id",fresh.Name).SameLoad(fresh),"delete preserves last saved loadout in backup");
        var gate=new PresetConfirmation();
        Check(!gate.Request(p,"delete",1) && gate.Target==p,"first delete click only arms that row");
        Check(!gate.Request(fresh,"delete",2) && !gate.Request(fresh,"replace",3),"different row or action cannot confirm");
        Check(!gate.Request(p,"delete",4) && gate.Expired(10) && !gate.Request(p,"delete",10),"delete expires after five seconds");
        Check(gate.Request(p,"delete",12) && gate.Target==null,"second click confirms once");
        gate.Request(p,"delete",13);gate.Clear();
        Check(!gate.Request(p,"delete",14),"cleared confirmation cannot delete");
        var imports=new PresetBook(file);
        imports.Import(lines,"Legacy");
        imports.Import(lines.Select(s=>s.Replace("p=2","q")),"Spiny");
        var original=imports.For("id","A").First();
        var other=imports.For("id","A").Last();
        var beforeHide=File.ReadAllText(file);
        imports.SetHidden(other,true);
        Check(!imports.IsHidden(original) && imports.IsHidden(other),"only selected same-name import is hidden");
        var reopen=new PresetBook(file);
        reopen.Import(lines.Select(s=>s.Replace("p=2","q")),"Spiny");
        var again=reopen.For("id","A").Single();
        Check(reopen.IsHidden(again),"hidden import persists on reload");
        reopen.SetHidden(again,false);
        Check(!reopen.IsHidden(again) && File.ReadAllText(file)==beforeHide,"restore leaves local saves untouched");
        caught=false;
        try{imports.SetHidden(original,true);}catch(IOException){caught=true;}
        Check(caught && !imports.IsHidden(original),"stale hide operation cannot overwrite newer changes");
        caught=false;
        try{reopen.SetHidden(fresh,true);}catch(InvalidOperationException){caught=true;}
        Check(caught,"local presets cannot be mistaken for imports");
        // The hangar can show two DEFAULT rows with different sources and fuel.
        var legacyRows=lines.Select(s=>s.Replace("0.25","0.14")).ToArray();
        var spinyRows=lines.Select(s=>s.Replace("0.25","0.50")).ToArray();
        var records=new PresetBook(file);
        records.Import(legacyRows,"Legacy");
        records.Import(spinyRows,"Spiny");
        records.Import(legacyRows.Select(s=>s.Replace("Aircraft:A:","Aircraft:B:")),"Legacy");
        var own=new Preset{Aircraft="id",Name="DEFAULT",Keys=new[]{"mounted"},Fuel=.6f};
        records.Commit(null,own);
        var rows=records.For("id","A").ToArray();
        var first=rows.Single(v=>v.Source=="Legacy");
        var second=rows.Single(v=>v.Source=="Spiny");
        Check(!gate.Request(first,"delete",20) && !gate.Request(second,"delete",21),"same-name imported rows require independent confirmation");
        Check(gate.Request(second,"delete",22),"confirm targets the selected source");
        records.Delete(second);
        Check(records.For("id","A").SequenceEqual(new[]{own,first}),"delete Spiny leaves local and Legacy rows");
        var restart=new PresetBook(file);
        Check(restart.Import(spinyRows,"Spiny")==0 && restart.Import(legacyRows,"Legacy")==1,"removed source stays deleted after restart");
        Check(restart.Import(legacyRows.Select(s=>s.Replace("Aircraft:A:","Aircraft:B:")),"Legacy")==1,"deletion scoped to one aircraft");
        var remaining=restart.For("id","A").Single(v=>v.Legacy);
        restart.SetHidden(remaining,true);
        restart.Delete(remaining);
        Check(restart.For("id","A").Single().SameLoad(own),"delete from hidden preserves same-name local save");
        caught=false;
        try{records.Delete(first);}catch(IOException){caught=true;}
        Check(caught && records.For("id","A").Contains(first),"stale delete request does not change the list");
        Check(new PresetBook(file).Import(legacyRows,"Legacy")==0,"deleted hidden row does not return on restart");
        File.Delete(file+".deleted");File.Delete(file+".deleted.bak");
        File.Delete(file+".hidden");File.Delete(file+".hidden.bak");
        File.Delete(file);File.Delete(file+".bak");
    }
    static void RackTests()
    {
        string header="## Settings file was created by plugin Universally Less Restrictive Modded Loadouts v";
        string file="\n[Aircraft.NewPlane]\nAutoFitRacks = false\n[Aircraft.Other]\nAutoFitRacks=false\n[Other]\nAutoFitRacks=false";
        var saved=Plugin.OldRackSections(new StringReader(header+"0.4.6"+file));
        Check(saved.SequenceEqual(new[]{"Aircraft.NewPlane","Aircraft.Other"}),"upgrade covers existing aircraft and ignores other sections");
        Check(!Plugin.OldRackSections(new StringReader(header+"0.4.6"+file+"\n[Aircraft.Yes]\nAutoFitRacks=true")).Any(),"custom per-aircraft settings survive upgrade");
        Check(!Plugin.OldRackSections(new StringReader(header+Plugin.Release+file)).Any(),"later opt-outs survive restart");
        Check(!Plugin.OldRackSections(new StringReader(file)).Any(),"unknown configs left intact");
        var path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,Guid.NewGuid().ToString("N")+".cfg");
        var test=new Plugin();
        test.Config.ConfigFilePath=path;
        test.Config.Settings["Aircraft.NewPlane/AutoFitRacks"]=false;
        File.WriteAllText(path,header+"0.4.6"+file);
        var migrate=typeof(Plugin).GetMethod("UpgradeRackDefaults",BindingFlags.Instance|BindingFlags.NonPublic);
        migrate.Invoke(test,null);
        Check((bool)test.Config.Settings["Aircraft.NewPlane/AutoFitRacks"] && (bool)test.Config.Settings["Aircraft.Other/AutoFitRacks"],"old false values migrated through config bindings");
        Check(File.ReadAllText(path+".pre-0.4.7.bak")==header+"0.4.6"+file,"original config backed up");
        File.Delete(path);File.Delete(path+".pre-0.4.7.bak");
        var choices=new List<Plugin.RackChoice>();
        Action<string,string,int,bool,string> add=(key,kind,count,permit,reason)=>choices.Add(
            new Plugin.RackChoice{Rack=new ULRML.Store{Key=key,Kind=kind,Count=count},Approved=permit,Reason=reason});
        add("B","bomb",8,false,"auto fit");add("A","air",1,true,"approved trial");
        add("C","bomb",2,false,"match");add("D","air",4,false,"match");
        add("E","bomb",8,false,"auto fit");add("F","air",1,false,"match");
        Check(Plugin.Ranked(choices).Select(x=>x.Rack.Key).SequenceEqual(new[]{"A","C","D","B","F","E"}),"role variety, explicit approvals, exact matches and stable ties");
    }
    static void HangarTests()
    {
        Check(HangarLayout.Columns(3,300)==3 && HangarLayout.Columns(5,1000)==5,"short rows unchanged");
        Check(HangarLayout.Columns(4,600)==2,"narrow station strip");
        for(int n=6;n<=16;n++)
        {
            int cols=HangarLayout.Columns(n,1100);
            bool ok=cols==(n+1)/2;
            for(int i=0;i<n;i++)
            {
                float x=HangarLayout.Left(i,n,cols,115,5);
                ok&=x>=0 && x+115<=cols*120;
                if(i%cols!=0)ok&=x-HangarLayout.Left(i-1,n,cols,115,5)==120;
            }
            Check(ok,"two rows centred, no overlap "+n);
        }
        foreach(int width in new[]{960,1280,1920,2560})
        foreach(int percent in new[]{70,80,100,160})
        {
            float height=width*9f/16;
            var fit=HangarLayout.Dock(width,height,472,percent,0,-500,188,40);
            float centre=fit.Y+height/2,half=236*fit.Scale;
            Check(centre-half>=187.99f && centre+half<=height-39.99f,"slider space "+width+"/"+percent);
        }
        var on=HangarLayout.Dock(1280,720,472,100,0,0,300,0);
        var off=HangarLayout.Dock(1280,720,472,100,0,0,0,0);
        Check(on.Scale<off.Scale && off.Scale==1 && off.Y==0,"fit returns after sliders hidden");
    }
    static void ServiceTests()
    {
        Check(ServiceRules.Resources(25,25,1200,null)==null,"base service independent of truck capacity");
        Check(ServiceRules.Resources(26,25,1200,null)!=null,"base validates funds");
        Check(ServiceRules.Resources(0,25,float.NaN,null)!=null,"base rejects bad mass");
        Check(ServiceRules.Seconds(1,1,40,50)==5,"half time rounds up");
        Check(ServiceRules.Seconds(0,0,0,10)==1,"minimum time");
        Check(ServiceRules.Seconds(20,2,90,300)==120,"maximum time");
        for(int required=0;required<8;required++)
        {
            bool correct=true;
            for(int actual=0;actual<8;actual++)
                correct&=ServiceRules.Modifiers((required&1)!=0,(required&2)!=0,(required&4)!=0,
                    (actual&1)!=0,(actual&2)!=0,(actual&4)!=0)==(actual==required);
            Check(correct,"shortcut modifiers "+required);
        }
        Check(ServiceRules.Gate(true,true,true,true,0.99f,true,true,false)==null,"parked on wheels");
        for(int i=0;i<8;i++)
            Check(ServiceRules.Gate(i!=0,i!=1,i!=2,i!=3,i==4?1:0,i!=5,i!=6,i==7)!=null,"service gate "+i);
        Check(ServiceRules.Gate(true,true,true,true,float.NaN,true,true,false)!=null,"invalid speed");
        Check(ServiceRules.Resources(20,20,55,55)==null,"exact funds and stock");
        Check(ServiceRules.Resources(-5,0,0,1)==null,"credit on removal");
        Check(ServiceRules.Resources(21,20,0,1)!=null,"insufficient funds");
        Check(ServiceRules.Resources(1,2,1,0)!=null,"empty rearmer");
        Check(ServiceRules.Resources(1,2,3,2)!=null,"insufficient stock");
        Check(ServiceRules.Resources(float.NaN,2,0,1)!=null,"invalid price");
        Check(ServiceRules.Resources(1,2,float.PositiveInfinity,1)!=null,"invalid mass");
        Check(ServiceRules.Seconds(2,1,251)==13,"work and weight affect timer");
        Check(ServiceRules.Seconds(50,0,0)==120,"bounded service duration");
        Check(!ServiceRules.SameQuote(1,2,3,3,4,4),"confirm price drift");
        Check(!ServiceRules.SameQuote(1,1,2,3,4,4),"reject stock drift");
        Check(!ServiceRules.SameQuote(1,1,3,3,4,5),"reject work drift");
    }
    static void Main(string[] args)
    {
        HangarTests();
        ServiceTests();
        ProfileTests.Run();
        PanelSizingTests();
        UpdateTests();
        PickerTests();
        PresetTests();
        RackTests();
        BepInEx.Paths.ConfigPath=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"test-results");
        book=Encyclopedia.i=new Encyclopedia();
        FakeSession.Host();var basic=Store("AAM1",200,false); basic.info.missile=true;
        var pack=Store("P220_capPack",125,false);
        var small=Store("Aryx_SmallJammingPod",100,true);
        var inside=Store("Aryx_SmallJammingPod_Internal",100,true);
        var large=Store("JammingPod1",160,true);
        var external=Station("Outer wing pylons",null,basic);
        var bay=Station("Internal weapon bays",basic);
        var store=Station("Wing Pylon",basic);store.hardpoints[0].bayDoors=new object[]{new object()};
        var cargo=Station("Cargo Bay",basic);
        var light=Station("Wing pylons",basic);light.massLimit=105;
        var wrong=Station("Dorsal radar",basic);
        var fixedSet=Station("Outer pylons",basic);fixedSet.hardpoints[0].BuiltInWeapons=new object[]{new object()};
        var unpowered=Station("Wing Pylons",basic);Make("NoPower",unpowered).supply=null;
        var skua=Station("Weapon Bay",basic);Make("UT_Skua",skua);
        var mod=Make("UT_Angler",external,cargo,fixedSet);
        var original=external.weaponOptions;
        var native=Station("Inner Pylons",basic,large);
        Make("Fighter1",bay,light,wrong,store,native);
        var shared=Station("Left pylon",basic);Make("A",shared);Make("B",shared);
        Make("Unusual",Station("Unknown",basic));
        p=new Plugin();p.Config.Settings["Session/EnableWhenHosting"]=true;Call("Awake");Call("Refresh",true);
        Check(external.weaponOptions.Count==2,"waits for Blueprinter");
        Blueprinter.Api.CurrentState=Blueprinter.Api.State.Ready;Call("Refresh",true);
        Check(external.weaponOptions.SequenceEqual(new[]{null,basic,small,large,pack}),"external pod choices and capacitor");
        Check(bay.weaponOptions.SequenceEqual(new[]{basic,inside,pack}),"internal pod choice and capacitor");
        Check(store.weaponOptions.Contains(inside) && !store.weaponOptions.Contains(small),"bay door detection");
        Check(!object.ReferenceEquals(original,external.weaponOptions) && original.Count==2,"does not append to shared original list");
        Check(skua.weaponOptions.SequenceEqual(new[]{basic,pack}),"respect Skua jammer filter");
        Check(cargo.weaponOptions.Count==1 && wrong.weaponOptions.Count==1 && fixedSet.weaponOptions.Count==1,"cargo, sensor and built-in exclusions");
        Check(light.weaponOptions.SequenceEqual(new[]{basic,small}),"mass limit enforced");
        Check(unpowered.weaponOptions.Count==1,"skip aircraft without a power supply");
        Check(shared.weaponOptions.Count==1,"do not alter shared stations");
        Check(native.weaponOptions.Count(w=>w==large)==1,"no duplicates on equipped aircraft");
        var preview=Station("Outer wing pylons",null,basic);
        var ac=new Aircraft{definition=mod.definition,weaponManager=new WeaponManager{hardpointSets=new[]{preview,cargo,fixedSet}}};
        Call("BeforeHangar",ac);Call("BeforeHangar",ac);
        Check(preview.weaponOptions.SequenceEqual(external.weaponOptions),"repeated preview refresh");
        var ai=new object[]{mod.weaponManager,mod,null};Call("StartAI",ai);
        var options=new List<WeaponMount>(external.weaponOptions);Call("FilterAI",external,options);Call("EndAI",ai[2]);
        Check(options.SequenceEqual(original),"hide additions from the normal AI selector");
        var playerOptions=new List<WeaponMount>(external.weaponOptions);Call("FilterAI",external,playerOptions);
        Check(playerOptions.Count==5,"normal player options restored");
        var previouslyApplied=external.weaponOptions;
        var at=book.IndexLookup.IndexOf(small);
        book.IndexLookup[at]=null;
        Call("Refresh",true);
        Check(!external.weaponOptions.Contains(small),"same-size catalogue replacement invalidates the old mount");
        book.IndexLookup[at]=small;
        Call("Refresh",true);
        Check(external.weaponOptions.Contains(small),"same-size catalogue restoration re-enables a valid mount");
        previouslyApplied=external.weaponOptions;
        book.IndexLookup.Add(null);
        Call("Refresh",true);
        Check(Object.ReferenceEquals(previouslyApplied,external.weaponOptions),"ignore unrelated index growth");
        book.IndexLookup.RemoveAt(book.IndexLookup.Count-1);
        Call("Refresh",true);
        Check(!Object.ReferenceEquals(previouslyApplied,external.weaponOptions) && external.weaponOptions.Count==5,"revalidate on lookup shrink");
        var late=Station("Right pylon",basic);Make("LateVariant",late);
        Call("Refresh",true);
        Check(late.weaponOptions.Count==4 && external.weaponOptions.Count==5,"late aircraft and idempotent rescan");
        var report=Path.Combine(BepInEx.Paths.ConfigPath,"ULRML","Compatibility.tsv");
        Check(File.ReadAllText(report).Contains("UT_Skua"),"TSV report");
        var other=Store("AnotherPlugin",100,false);external.weaponOptions.Add(other);Call("OnDestroy");
        Check(external.weaponOptions.SequenceEqual(new[]{null,basic,other}),"preserve additions made by another plugin");
        Check(bay.weaponOptions.Count==1 && native.weaponOptions.SequenceEqual(new[]{basic,large}),"rollback original choices");
        Simulated.Hooks=false; small.LookupIndex=0;inside.prefab.jammer=null;
        p=new Plugin();p.Config.Settings["Session/EnableWhenHosting"]=true;Call("Awake");Call("Refresh",true);
        Check(!external.weaponOptions.Contains(pack),"missing capacitor hooks");
        Check(!external.weaponOptions.Contains(small),"unregistered mount index");
        Check(!bay.weaponOptions.Contains(inside),"missing directed jammer component");
        Call("OnDestroy");
        p=new Plugin();p.Config.Settings["Session/EnableWhenHosting"]=true;p.Config.Audit=true;Call("Awake");Call("Refresh",true);
        Check(!external.weaponOptions.Contains(large) && File.ReadAllText(report).Contains("proposed"),"audit only");
        Call("OnDestroy");
        var x=Station("Left Pylon",basic);
        Check(!Plugin.Fits(large,x,120,true) && Plugin.Fits(large,x,120,false),"optional mass reference");
        x.massLimit=50;Check(!Plugin.Fits(large,x,120,false),"group limit even without reference mass");
        RackAndSessionTests();
        ExtendedTests();NewPolicyTests();SamIntegrationTests();
        Console.WriteLine(count+" checks passed.");
        if(args.Length>0)
        {
            int inner=0,outer=0;var keys=new HashSet<string>();
            foreach(var line in File.ReadAllLines(args[0]).Skip(1))
            {
                var r=line.Split('\t'); if(r.Length<2 || r[1]=="-" || r[1].IndexOf(' ')<0)continue;
                var s=Station(r[1].Substring(r[1].IndexOf(' ')+1),basic);bool isBay;float mass;
                if(Plugin.Classify(s,out isBay,out mass)!=null)continue;
                if(isBay)inner++;else outer++; keys.Add(r[0]);
            }
            Console.WriteLine("Name-only screen using a dummy reference: "+inner+" bays, "+outer+" external groups across "+keys.Count+" IDs.");
        }
    }
}
