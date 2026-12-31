#if !OFFLINE
using System;
using System.Linq;
using UnityEngine;

namespace ULRML
{
    public sealed partial class Plugin
    {
        static bool ServiceFireGuard(WeaponManager __instance)
        {
            return !active || active.bay==null || !active.bay.Plane || active.bay.Plane.weaponManager!=__instance;
        }

        void OnGUI()
        {
            if(bay==null)
            {
                if(serviceMessage!=null && Time.unscaledTime<messageUntil)
                    GUI.Box(new Rect((UnityEngine.Screen.width-520)/2f,UnityEngine.Screen.height*0.2f,520,34),"ULRML   /   "+serviceMessage);
                return;
            }
            try
            {
                if(bay.Draw()) CloseService("Service cancelled.");
            }
            catch(ExitGUIException){throw;}
            catch(Exception ex)
            {
                CloseService("Panel closed. Check the BepInEx log.");
                Logger.LogWarning("Service panel: "+ex);
                GUIUtility.ExitGUI();
            }
        }

        sealed partial class ServiceBay
        {
            int selected;
            static string Title(WeaponMount w) => w ? Picker.Name(w)+"  x "+Picker.Count(w) : "Empty";
            static readonly Color mint=new Color(0.48f,1f,0.70f);
            static readonly Color amber=new Color(1f,0.79f,0.44f);
            static readonly Color slate=new Color(0.27f,0.41f,0.46f);
            Vector2 stationsScroll,optionsScroll;
            Rect bounds;
            bool showPresets;
            string[] labels,blocked;
            WeaponMount[] options;
            GUIStyle text,heading,button;

            void Choices()
            {
                var group=sets[selected];
                var rows=group.weaponOptions.Where(w=>w).Distinct().OrderBy(w=>Picker.Name(w)).ThenBy(Picker.Count).ToArray();
                var reasons=rows.Select(w=>Unavailable(selected,w)).ToArray();
                var entry=Fit.Library.Find(group);
                var hide=HideDuplicates ? Picker.Duplicates(rows,Array.IndexOf(rows,chosen[selected]),
                    reasons.Select(r=>r==null).ToArray(),rows.Select(w=>entry!=null && entry.addedSet.Contains(w)).ToArray())
                    : new bool[rows.Length];
                options=rows.Where((w,i)=>!hide[i]).ToArray();
                blocked=reasons.Where((r,i)=>!hide[i]).ToArray();
                var maxima=Picker.Capacities(options.Where((w,i)=>blocked[i]==null));
                labels=options.Select(w=>Title(w)+(CapacityHints && maxima.TryGetValue(Picker.Family(w),out int max)
                    ? "   /   max "+max : "")).ToArray();
            }

            static void Fill(Rect rect,Color color)
            {
                var old=GUI.color;
                GUI.color=color;
                GUI.DrawTexture(rect,Texture2D.whiteTexture);
                GUI.color=old;
            }
            bool Button(Rect rect,string label,bool focus=false,bool enabled=true)
            {
                var old=GUI.enabled;
                GUI.enabled=old && enabled;
                Fill(rect,focus?new Color(0.12f,0.51f,0.32f):slate);
                bool pressed=GUI.Button(rect,label,button);
                GUI.enabled=old;
                return pressed;
            }
            void Label(Rect rect,string label,Color color,bool bold=false)
            {
                var style=bold?heading:text;
                style.normal.textColor=color;
                GUI.Label(rect,label,style);
            }

            internal bool Draw()
            {
                if(text==null)
                {
                    text=new GUIStyle(GUI.skin.label){fontSize=14,alignment=TextAnchor.MiddleLeft,richText=false,wordWrap=true};
                    heading=new GUIStyle(text){fontStyle=FontStyle.Bold,fontSize=15};
                    button=new GUIStyle(GUI.skin.button){fontSize=13,richText=false,clipping=TextClipping.Clip};
                    Choices();
                }
                var old=GUI.matrix;
                float scale=Math.Min(Mathf.Clamp((windowPercent==0?PanelPercent.Value:windowPercent)/100f,0.7f,1.6f),
                    Mathf.Min(UnityEngine.Screen.width/744f,UnityEngine.Screen.height/502f));
                if(scale<=0)return false;
                GUI.matrix=Matrix4x4.Scale(new Vector3(scale,scale,1));
                float width=UnityEngine.Screen.width/scale, height=UnityEngine.Screen.height/scale;
                if(bounds.width==0)bounds=new Rect((width-724)/2,(height-482)/2,724,482);
                bounds.x=Mathf.Clamp(bounds.x,0,width-724);
                bounds.y=Mathf.Clamp(bounds.y,0,height-482);
                bool close=false;
                try
                {
                    bounds=GUI.Window(0x554c52,bounds,_=>{close=Contents();},"",GUIStyle.none);
                }
                finally{GUI.matrix=old;}
                return close;
            }

            internal void SelectRearm()
            {
                stagingError=null;
                chosen=(WeaponMount[])before.Clone();
                notice="Current loadout selected. Confirm to refill.";
                showPresets=false;
                optionsScroll=Vector2.zero;
                Refresh(); Choices();
            }
            internal void SelectPresets()
            {
                showPresets=true;
                optionsScroll=Vector2.zero;
            }

            bool Contents()
            {
                bool running=accepted!=null;
                Fill(new Rect(0,0,724,482),new Color(0.067f,0.104f,0.125f,0.99f));
                Fill(new Rect(0,0,724,4),mint);
                Label(new Rect(16,8,570,30),"ULRML    /    GROUND SERVICE      "+Plane.definition.unitName,mint,true);
                GUI.DragWindow(new Rect(0,4,582,36));
                if(Button(new Rect(594,10,116,28),running?"Cancel":"Close"))return true;
                if(Button(new Rect(14,48,175,32),"Quick Rearm",false,!running))SelectRearm();
                if(Button(new Rect(196,48,182,32),"Quick Preset Swap",showPresets,!running))SelectPresets();
                string source=usingBase ? "Airbase  /  "+Money(field.GetRadius())+" m radius" :
                    "Stock  "+Money(AvailableStock.Value)+" kg";
                Label(new Rect(393,46,315,36),"Funds  "+Money(pilot.Allocation)+"    /    "+source,Color.white);

                Label(new Rect(14,84,310,27),"STATIONS    /    proposed",mint,true);
                Label(new Rect(332,84,380,27),showPresets?"SAVED PRESETS":"OPTIONS    /    "+sets[selected].name,mint,true);
                stationsScroll=GUI.BeginScrollView(new Rect(14,113,307,213),stationsScroll,new Rect(0,0,282,sets.Length*47));
                for(int i=0;i<sets.Length;i++)
                {
                    string mark=chosen[i]!=before[i]?"* ":"";
                    if(Button(new Rect(0,i*47,282,44),mark+(i+1)+"   "+sets[i].name+"\n"+Title(chosen[i]),i==selected && !showPresets,!running))
                    {
                        selected=i;showPresets=false;optionsScroll=Vector2.zero;Choices();
                    }
                }
                GUI.EndScrollView();

                int count=showPresets?saved.Length:options.Length+1;
                optionsScroll=GUI.BeginScrollView(new Rect(332,113,378,213),optionsScroll,new Rect(0,0,353,count*35));
                if(showPresets)
                {
                    if(saved.Length==0)Label(new Rect(2,0,345,60),"No saved presets available for this aircraft.",amber);
                    for(int i=0;i<saved.Length;i++)
                    {
                        var p=saved[i];
                        if(Button(new Rect(0,i*35,353,32),(p.Legacy?p.Source+"   /   ":"")+book.Label(p),false,!running))
                            Stage(p);
                    }
                }
                else
                {
                    for(int i=-1;i<options.Length;i++)
                    {
                        WeaponMount w=i<0?null:options[i];
                        string why=i<0?null:blocked[i];
                        string label=i<0?"Leave empty":(why==null?"":"[!]  ")+labels[i];
                        if(!Button(new Rect(0,(i+1)*35,353,32),label,chosen[selected]==w,!running))continue;
                        if(why!=null){notice=why;continue;}
                        stagingError=null;
                        chosen[selected]=w;
                        notice="Staged   /   "+sets[selected].name+"   /   "+Title(w);
                        Refresh();
                    }
                }
                GUI.EndScrollView();

                var q=accepted??displayed;
                Label(new Rect(14,331,696,38),notice??"Choose a station or a preset. Changes apply only after confirmation.",Color.white);
                string summary=(q.Cost<0?"Est. credit  ":"Est. cost  ")+Money(Math.Abs(q.Cost))+
                    "      /      Supply  "+Money(q.Mass)+" kg      /      "+q.Duration+" s      /      "+q.Changes+" changes";
                Label(new Rect(14,372,696,28),q.Duration>0?summary:"No active quote",mint,true);
                Label(new Rect(14,405,475,52),running?"Servicing   /   "+Mathf.CeilToInt(FinishAt-Time.time)+" s remaining":
                    q.Error??"Compatible   /   Stay parked until complete.",q.Error==null?mint:amber);
                if(Button(new Rect(503,407,207,42),running?"Working...":q.Changes==0?"Confirm rearm":"Confirm change",true,
                    !running && q.Error==null))Confirm();
                if(running)
                {
                    Fill(new Rect(14,463,696,5),slate);
                    Fill(new Rect(14,463,696*Mathf.Clamp01(1-(FinishAt-Time.time)/q.Duration),5),mint);
                }
                return false;
            }
        }
    }
}
#endif
