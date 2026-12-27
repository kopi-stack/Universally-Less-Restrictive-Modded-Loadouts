#if !OFFLINE
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using HarmonyLib;
using S=ULRML.Surface;

namespace ULRML
{
    public sealed partial class Plugin
    {
        Hangar hangar;
        bool openPlanner;
        partial void InitHangar()
        {
            try
            {
                if(Config.Bind("Hangar","SafeTooltips",true,"Use text for incomplete projectile tooltips. Restart after changing.").Value)
                    Hook(typeof(AircraftSelectionMenu),"DisplayInfo","SafeDisplay",null,null);
                if(!Config.Bind("Hangar","Planner",true,"Show an optional hangar planner. Restart after changing.").Value)return;
                openPlanner=Config.Bind("Hangar","OpenOnEntry",false,"Open the two-row planner on entering the hangar.").Value;
                Hook(typeof(AircraftSelectionMenu),"OnEnable",null,"EnterHangar",null);
                Hook(typeof(AircraftSelectionMenu),"SpawnPreview",null,"DescribePreview",null);
                Hook(typeof(AircraftSelectionMenu),"DisplayInfo",null,"DescribeNative",null);
                Hook(typeof(WeaponSelector),"HoverWeapon",null,"HoverNative",null);
            }
            catch(Exception e){Warn("Partial hangar integration: "+e.Message);}
        }
        partial void CloseHangar(){if(hangar!=null)hangar.Dispose();hangar=null;}
        static void EnterHangar(AircraftSelectionMenu __instance)
        {
            if(!active || active.quitting)return;
            active.CloseHangar();
            active.hangar=new Hangar(__instance,active.openPlanner,active.Warn);
        }
        void LateUpdate()
        {
            if(hangar==null)return;
            try { if(quitting || !hangar.Tick())CloseHangar(); }
            catch(Exception e){Warn("Planner closed. Original controls remain available. "+e);CloseHangar();}
        }
        static void DescribePreview(AircraftSelectionMenu __instance){DescribeNative(__instance,null);}
        static bool SafeDisplay(AircraftSelectionMenu __instance,WeaponMount __0)
        {
            if(!active || active.quitting || !__instance)return true;
            try
            {
                var issue=HoverIssue(__0);
                if(issue==null)return true;
                var text=Hangar.Read<TMP_Text>(__instance,"info");
                var image=Hangar.Read<GameObject>(__instance,"weaponImageArea");
                var stats=Hangar.Read<GameObject>(__instance,"weaponInfoArea");
                if(!text || !image || !stats)return true;
                text.text=Picker.Name(__0)+"\n"+Picker.Describe(__0);
                image.SetActive(false);
                stats.SetActive(false);
                active.Warn("Text tooltip for "+Cell(__0.jsonKey)+" ("+issue+").");
                return false;
            }
            catch(Exception e){active.Warn("Text tooltip unavailable: "+e.Message);return true;}
        }
        static void DescribeNative(AircraftSelectionMenu __instance,WeaponMount __0)
        {
            if(!active)return;
            try
            {
                var text=Hangar.Read<TMP_Text>(__instance,"info");
                if(text && Picker.Blank(text.text))
                    text.text=__0 ? Picker.Describe(__0) : Hangar.Airframe(__instance.GetSelectedType());
            }
            catch(Exception e){active.Warn("Description fallback: "+e.Message);}
        }
        static void HoverNative(WeaponSelector __instance,TMP_Text __0)
        {
            if(!active || active.hangar==null || !__0)return;
            try { active.hangar.NativeLimit(__instance,__0.text); }
            catch(Exception e){active.Warn("Capacity hint: "+e.Message);}
        }
    }

    internal sealed class Hangar
    {
        readonly AircraftSelectionMenu menu;
        readonly Action<string> warn;
        bool open,dirty=true;
        S ui;
        RectTransform left,right;
        TMP_Text summary,details,status,heading;
        ScrollRect fleet;
        AircraftInventoryMenu inventory;
        LoadoutSelector loadout;
        AircraftDefinition plane;
        List<AircraftSelectionButton> buttons;
        WeaponSelector station;
        Family selected;
        List<WeaponSelector> stations=new List<WeaponSelector>();
        List<Family> types;
        List<Rack> racks;
        int stationPage,typePage,qtyPage,previousValue=-1;
        bool prevAllowed;
        float next;
        readonly List<Action> refresh=new List<Action>();
        const int Page=6;
        static readonly Dictionary<Type,Dictionary<string,FieldInfo>> fields=new Dictionary<Type,Dictionary<string,FieldInfo>>();
        internal static T Read<T>(object owner,string name)
        {
            if(owner==null)return default(T);
            Type type=owner.GetType();
            Dictionary<string,FieldInfo> map;
            if(!fields.TryGetValue(type,out map))fields[type]=map=new Dictionary<string,FieldInfo>();
            FieldInfo f;
            if(!map.TryGetValue(name,out f))map[name]=f=AccessTools.Field(type,name);
            if(f==null)throw new MissingFieldException(type.Name,name);
            return (T)f.GetValue(owner);
        }
        internal Hangar(AircraftSelectionMenu menu,bool open,Action<string> warn)
        {this.menu=menu;this.open=open;this.warn=warn;}
        internal void Dispose(){if(ui!=null)ui.Dispose();refresh.Clear();}
        static string Title(AircraftDefinition d)
        {
            if(!d)return "Select aircraft";
            var name=Picker.First(d.unitName,d.aircraftParameters==null ? "" : d.aircraftParameters.aircraftName,d.code,d.jsonKey);
            return !Picker.Blank(d.code) && name.IndexOf(d.code,StringComparison.OrdinalIgnoreCase)<0 ? d.code+"  "+name : name;
        }
        static string Cost(AircraftDefinition d)
        {
            return "$"+d.value.ToString("0.##")+"m    /    Rank "+(d.aircraftParameters==null ? "-" : d.aircraftParameters.rankRequired.ToString());
        }
        internal static string Airframe(AircraftDefinition d)
        {
            if(!d)return "";
            if(!Picker.Blank(d.description))return d.description;
            return Title(d)+"    /    "+Cost(d)+(d.length>0 && d.width>0 ? "    /    "+d.length.ToString("0.#")+" x "+d.width.ToString("0.#")+" m" : "");
        }
        static TMP_Dropdown Drop(WeaponSelector s){return s ? Read<TMP_Dropdown>(s,"dropdown") : null;}
        static bool Allowed(WeaponSelector s)
        {
            var d=Drop(s);
            return s && s.isActiveAndEnabled && d && d.isActiveAndEnabled && d.IsInteractable() && !d.IsExpanded;
        }
        static List<Rack> Options(WeaponSelector s)
        {
            var result=new List<Rack>();
            var dd=Drop(s);
            if(!dd)return result;
            var list=Read<IList>(s,"dropdownOptions");
            if(list==null || list.Count!=dd.options.Count)return result;
            for(int j=0;j<list.Count;j++)
            {
                var item=list[j];
                int kind=Convert.ToInt32(Read<object>(item,"Item1"));
                var w=Read<WeaponMount>(item,"Item2");
                if((kind==1 && !w && dd.options[j].text=="Empty") || (kind==2 && w && w.mountName==dd.options[j].text))
                    result.Add(new Rack{Index=j,Mount=w});
            }
            return result;
        }
        internal void NativeLimit(WeaponSelector selector,string name)
        {
            if(!menu || !menu.isActiveAndEnabled || !selector || !selector.transform.IsChildOf(menu.transform))return;
            var info=Read<TMP_Text>(menu,"info");
            if(!info || String.IsNullOrEmpty(info.text))return;
            var family=Picker.Group(Options(selector)).Where(f=>f.Racks.Any(r=>r.Mount.mountName==name)).ToList();
            if(family.Count==1 && family[0].Max>0)
            {
                string header=family[0].Capacity+"\n";
                if(!info.text.StartsWith(header,StringComparison.Ordinal))info.text=header+info.text;
            }
        }
        bool SameFleet(List<AircraftSelectionButton> current)
        {
            return buttons!=null && buttons.SequenceEqual(current);
        }
        internal bool Tick()
        {
            if(!menu || !menu.isActiveAndEnabled)return false;
            if(ui==null)
            {
                inventory=Read<AircraftInventoryMenu>(menu,"aircraftInventoryMenu");
                loadout=Read<LoadoutSelector>(menu,"loadoutSelector");
                if(!inventory || !loadout)return true;
                var face=Read<TMP_Text>(menu,"aircraftName");
                ui=new S("ULRML Hangar",face ? face.font : null,210);
                var toggle=ui.Button(ui.Root,open ? "Close planner" : "Loadout planner",612,12,182,36,delegate{open=!open;dirty=true;});
                heading=toggle.GetComponentInChildren<TMP_Text>();
            }
            if(!ui.Root)return false;
            if(!open)
            {
                if(left || right)
                {
                    S.Remove(left);S.Remove(right);left=right=null;buttons=null;refresh.Clear();
                    heading.text="Loadout planner";
                }
                return true;
            }
            if(!dirty && Time.unscaledTime<next)return true;
            next=Time.unscaledTime+.25f;
            heading.text="Close planner";
            var current=Read<List<AircraftSelectionButton>>(inventory,"listAircraftButtons");
            if(current==null)return true;
            if(!SameFleet(current))BuildFleet(current);
            var d=menu.GetSelectedType();
            var controls=Read<List<WeaponSelector>>(loadout,"weaponSelectors");
            var now=controls==null ? new List<WeaponSelector>() : controls.Where(s=>s && s.isActiveAndEnabled && Drop(s)).ToList();
            if(plane!=d || !stations.SequenceEqual(now))
            {
                bool changed=plane!=d;
                plane=d;stations=now;
                if(changed || !stations.Contains(station))Choose(stations.FirstOrDefault());
                dirty=true;
                if(changed && fleet && buttons.Count>8)
                {
                    int k=buttons.FindIndex(b=>b && b.definition==d);
                    if(k>=0)fleet.verticalNormalizedPosition=1-Mathf.Clamp01((k-3f)/(buttons.Count-8f));
                }
            }
            if(station && (previousValue!=Drop(station).value || prevAllowed!=Allowed(station)))dirty=true;
            // Preset managers can change a different station without firing a dropdown event.
            if(!dirty && stations.Any(s=>!savedValues.ContainsKey(s) || savedValues[s]!=State(s)))dirty=true;
            if(dirty){Draw();dirty=false;}
            foreach(var update in refresh)update();
            if(status)status.text=Readouts();
            return true;
        }
        readonly Dictionary<WeaponSelector,int> savedValues=new Dictionary<WeaponSelector,int>();
        static int State(WeaponSelector s)
        {
            var d=Drop(s);
            return ((d.options.Count*65537+d.value)*2)+(Allowed(s) ? 1 : 0);
        }
        string Readouts()
        {
            var parts=new List<string>();
            foreach(var key in new[]{"loadoutValue","grossWeight","TWR","RCS","warheads"})
            {
                var t=Read<TMP_Text>(menu,key);
                if(t && t.isActiveAndEnabled && !Picker.Blank(t.text))
                    parts.Add((key=="loadoutValue" ? "Cost" : key=="grossWeight" ? "Mass" : key=="warheads" ? "Warheads" : key)+" "+t.text);
            }
            var warnings=new List<string>();
            foreach(var key in new[]{"loadoutUnaffordable","overWeight","insufficientRank","insufficientWarheads"})
            {
                var i=Read<Image>(menu,key);
                if(i && i.isActiveAndEnabled && i.color.a>.1f)warnings.Add(key=="loadoutUnaffordable" ? "Funds" : key=="overWeight" ? "Weight" : key=="insufficientRank" ? "Rank" : "Warheads");
            }
            return (warnings.Count>0 ? "Check "+String.Join(", ",warnings.ToArray())+"    /    " : "")+String.Join("    ",parts.ToArray());
        }
        void BuildFleet(List<AircraftSelectionButton> current)
        {
            S.Remove(left);refresh.Clear();
            buttons=current.ToList();
            left=S.Panel(ui.Root,14,82,392,716,S.Ink);
            ui.Text(left,"AIRCRAFT    /    "+buttons.Count,16,9,354,28,17,S.Aqua);
            ui.Text(left,"Owned  /  Supply     R = reserved",16,37,357,22,14,S.Grey);
            var mask=S.Panel(left,10,70,372,560,S.Ink);
            mask.gameObject.AddComponent<RectMask2D>();
            fleet=mask.gameObject.AddComponent<ScrollRect>();
            fleet.viewport=mask;fleet.horizontal=false;fleet.movementType=ScrollRect.MovementType.Clamped;fleet.scrollSensitivity=36;
            var list=S.Box(mask,"Aircraft",0,0,372,Math.Max(560,70*buttons.Count));
            fleet.content=list;
            summary=ui.Text(left,"",16,638,360,70,15,S.Grey,true);
            for(int j=0;j<buttons.Count;j++)
            {
                var src=buttons[j];if(!src || !src.definition)continue;
                var def=src.definition;
                var native=Read<Button>(src,"button");
                var own=Read<Text>(src,"ownedValue");var supply=Read<Text>(src,"supplyValue");
                var row=ui.Button(list,null,0,j*70,372,66,delegate{
                    if(!src || !native || !native.enabled || !native.IsInteractable() || src.definition!=def)return;
                    src.OnClick(); dirty=true;
                });
                ui.Icon(row.transform,def.mapIcon ? def.mapIcon : def.friendlyIcon,8,7,54,52);
                ui.Text(row.transform,Title(def),72,4,291,23,16,S.White);
                ui.Text(row.transform,Cost(def),72,26,278,19,14,S.Grey);
                var meta=ui.Text(row.transform,"",72,44,290,19,14,S.Aqua);
                ui.Hint(row,delegate{if(summary)summary.text=Airframe(def);},delegate{if(summary)summary.text=Airframe(plane);});
                refresh.Add(delegate{
                    if(!src || !row)return;
                    row.interactable=native && native.enabled && native.IsInteractable();
                    row.image.color=plane==def ? S.Pick : S.Plate;
                    bool ok=Read<bool>(src,"isAvailable");
                    meta.color=ok ? S.Aqua : S.Gold;
                    meta.text=(own ? own.text : "-")+"  /  "+(supply ? supply.text : "-")+(ok ? "" : "    Unavailable here");
                });
            }
        }
        void Choose(WeaponSelector s)
        {
            station=s;stationPage=Math.Max(0,stations.IndexOf(s))/Page;
            selected=null;typePage=qtyPage=0;previousValue=-1;dirty=true;
        }
        void Pages(int y,string title,int page,int size,int count,Action<int> move)
        {
            int last=Math.Max(0,count-1)/size;
            ui.Text(right,title,18,y,441,32,16,S.Aqua);
            ui.Text(right,(page+1)+" / "+(last+1),470,y,72,32,15,S.White);
            ui.Button(right,"<",546,y,48,32,page==0 ? null : (Action)delegate{move(page-1);dirty=true;});
            ui.Button(right,">",600,y,48,32,page>=last ? null : (Action)delegate{move(page+1);dirty=true;});
        }
        string StationName(WeaponSelector s)
        {
            var label=Read<TMP_Text>(s,"hardpointName");
            var set=Read<HardpointSet>(s,"hardpointSet");
            return Picker.First(label ? label.text : "",set==null ? "" : set.name,"Station");
        }
        void Apply(WeaponSelector target,Rack choice)
        {
            try
            {
                if(!menu || !open || target!=station || !Allowed(target) || plane!=menu.GetSelectedType() ||
                    !Read<List<WeaponSelector>>(loadout,"weaponSelectors").Contains(target) ||
                    !Options(target).Any(r=>r.Index==choice.Index && object.ReferenceEquals(r.Mount,choice.Mount)))
                {
                    warn("Selection changed. Reopen the station and check the available racks.");
                    dirty=true;return;
                }
                // TMP invokes the game's DropdownChanged exactly once, including linked stations.
                Drop(target).value=choice.Index;
                dirty=true;
            }
            catch(Exception e){open=false;warn("Selection failed. Check the original selector. "+e.Message);}
        }
        void Draw()
        {
            savedValues.Clear();
            foreach(var s in stations)savedValues[s]=State(s);
            S.Remove(right);
            right=S.Panel(ui.Root,914,82,672,716,S.Ink);
            ui.Text(right,Title(plane),18,7,634,33,21,S.White);
            if(summary)summary.text=Airframe(plane);
            status=ui.Text(right,"",18,664,636,44,14,S.Gold,true);
            Pages(47,"01    STATION",stationPage,Page,stations.Count,delegate(int v){stationPage=v;});
            for(int i=0;i<Page && i+stationPage*Page<stations.Count;i++)
            {
                var item=stations[stationPage*Page+i];
                var dd=Drop(item);
                bool enabled=Allowed(item);
                var card=ui.Button(right,null,18+212*(i%3),85+53*(i/3),206,48,delegate{Choose(item);},item==station);
                ui.Text(card.transform,StationName(item),8,2,191,21,15,S.White);
                ui.Text(card.transform,!enabled ? "Locked" : dd.value>=0 && dd.value<dd.options.Count ? dd.options[dd.value].text : "-",8,23,191,21,14,enabled ? S.Grey : S.Gold);
            }
            if(!station)
            {
                ui.Text(right,"Select an aircraft with configurable stations.",18,222,634,55,17,S.Grey);return;
            }
            var target=station;
            previousValue=Drop(target).value;prevAllowed=Allowed(target);
            if(!prevAllowed)
            {
                ui.Text(right,"Station locked. Check adjacent stations or the original controls.",18,222,635,68,17,S.Gold,true);return;
            }
            racks=Options(target);
            types=Picker.Group(racks);
            if(selected!=null)
            {
                var before=selected;
                selected=types.FirstOrDefault(f=>f.Name==before.Name && f.Racks.Any(r=>before.Racks.Any(old=>old.Mount==r.Mount)));
            }
            typePage=Math.Min(typePage,Math.Max(0,types.Count-1)/Page);
            Pages(202,"02    WEAPON TYPE    /    "+StationName(target),typePage,Page,types.Count,delegate(int v){typePage=v;selected=null;qtyPage=0;});
            details=ui.Text(right,"",18,554,636,100,16,S.Grey,true);
            var empty=racks.FirstOrDefault(x=>!x.Mount);
            for(int i=0;i<Page && typePage*Page+i<types.Count;i++)
            {
                var group=types[typePage*Page+i];
                var item=group.Racks[0].Mount;
                var card=ui.Button(right,null,18+212*(i%3),240+75*(i/3),206,70,delegate{selected=group;qtyPage=0;dirty=true;},group==selected);
                bool equipped=group.Racks.Any(x=>x.Index==previousValue);
                var icon=item.info ? item.info.weaponIcon : null;
                if(icon)ui.Icon(card.transform,icon,7,5,43,38);
                ui.Text(card.transform,group.Name,icon ? 56 : 8,3,icon ? 143 : 190,42,15,S.White,true);
                ui.Text(card.transform,(equipped ? "Fitted   " : "")+group.Capacity,8,45,194,21,14,equipped ? S.Aqua : S.Grey);
                ui.Hint(card,delegate{ShowDetail(group,group.Racks[group.Racks.Count-1]);},ResetDetail);
            }
            int count=selected==null ? 0 : selected.Racks.Count;
            qtyPage=Math.Min(qtyPage,Math.Max(0,count-1)/4);
            Pages(398,"03    QUANTITY    /    "+(selected==null ? "Choose a type" : selected.Name),qtyPage,4,count,delegate(int v){qtyPage=v;});
            for(int i=0;i<4 && qtyPage*4+i<count;i++)
            {
                var rack=selected.Racks[qtyPage*4+i];
                var group=selected;
                var card=ui.Button(right,null,18+i*159,438,153,62,delegate{Apply(target,rack);},rack.Index==previousValue);
                ui.Text(card.transform,rack.Count>0 ? rack.Count+" x" : "Fit",8,2,138,24,17,S.Aqua);
                bool same=group.Racks.Any(r=>r!=rack && r.Count==rack.Count && r.Label==rack.Label);
                ui.Text(card.transform,same ? rack.Mount.jsonKey : rack.Label,8,25,138,34,13,S.White,true);
                ui.Hint(card,delegate{ShowDetail(group,rack);},ResetDetail);
            }
            ui.Button(right,"Clear station",18,510,143,34,empty==null ? null : (Action)delegate{Apply(target,empty);});
            ui.Text(right,"Use the original controls for symmetry, cargo and fuel.",172,509,482,36,14,S.Grey);
            ResetDetail();
        }
        void ShowDetail(Family group,Rack rack)
        {
            if(!details || !rack.Mount)return;
            details.text=group.Name+"    /    "+group.Capacity+"    /    "+rack.Label+"\n"+Picker.Describe(rack.Mount)+"\n"+rack.Mount.jsonKey;
        }
        void ResetDetail()
        {
            if(!details)return;
            if(selected!=null)ShowDetail(selected,selected.Racks[selected.Racks.Count-1]);
            else details.text=types.Count==0 ? "No matching options. Check the original selector." :
                "Hover for capacity and details. Choose a type, then click a rack to equip it. Quantities apply to each mount.";
        }
    }
}
#endif
