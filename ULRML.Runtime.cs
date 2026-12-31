#if !OFFLINE
using System;
using System.Linq;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using TMPro;
using UnityEngine;

namespace ULRML
{
    public sealed partial class Plugin
    {
        internal static ManualLogSource Log;
        internal static ConfigEntry<bool> AiUsesAdded,ShowHidden,BlockTouching;
        internal static bool CapacityHints,HideDuplicates,TwoRows;
        internal static ConfigEntry<int> PanelPercent;
        internal static bool Strict => active && !active.audit && active.strictNetwork && !active.quitting;
        internal static bool RequiresPeers => Strict && active.hostOptIn;
        internal static string CurrentPlan => Strict && !active.dirty && !active.pending && active.fitting==null ? active.signature : null;
        float nextReport;
        internal static void Progress(string aircraftId)
        {
            if(!active || Time.unscaledTime<active.nextReport)return;
            active.nextReport=Time.unscaledTime+5;
            active.Status("Checking fit for "+Cell(aircraftId)+". Wait for the final report.");
        }
        static void BeforeCollect(System.Collections.Generic.List<INetworkDefinition> __1,out int __state)
        {__state=__1?.Count??-1;}
        static void AfterCollect(Blueprinter.LoadedBundle __0,System.Collections.Generic.List<INetworkDefinition> __1,int __state)
        {
            try{Fit.Saved.Record(__0,__1,__state);}
            catch(Exception ex){Log.LogWarning("Bundle revision unavailable: "+ex.Message);}
        }
        partial void RegisterSources()
        {
            if(Switch("Compatibility","AircraftAliases",true,"Check unique aircraft ID spelling changes on Blueprinter weapon requests. Only eligible donors on the requested station are considered."))
            {
                try{Hook(typeof(Blueprinter.Ops.OpAddWeaponToHardpointHandler),"Handle",null,"ObserveRequests",null);}
                catch(Exception ex){Warn("Aircraft alias support unavailable: "+ex.Message);}
            }
            try{Hook(typeof(Blueprinter.Ops.EncyclopediaLoader),"Collect","BeforeCollect","AfterCollect",null);}
            catch(Exception e){Warn("Using runtime geometry stamps only: "+e.Message);}
        }
        partial void ConfigureRuntime()
        {
            Log=Logger;
            serviceEnabled=Switch("Service","Enabled",true,"Ctrl+Shift+X for parked aircraft. Solo and the local host pilot only.");
            PanelPercent=Config.Bind("NativeMenu","PanelScalePercent",PanelSizing.Default,
                new ConfigDescription("Preferred ULRML hangar panel size. Click the percentage to reset.",
                    new AcceptableValueRange<int>(PanelSizing.Minimum,PanelSizing.Maximum)));
            TwoRows=Switch("NativeMenu","TwoStationRows",true,"Wrap crowded hangar weapon stations into two rows unless Split Pylons manages them.");
            cards=Switch("NativeMenu","PayloadCard",true,"Show the selected or hovered payload and the maximum listed quantity per mount.");
            presets=Switch("NativeMenu","PresetPanel",true,"Show the right-hand aircraft presets panel. Disable standalone Loadout Presets first.");
            readOld=Switch("NativeMenu","ReadLegacyPresets",true,"List saved Loadout Presets and Spiny entries read-only.");
            AiUsesAdded=Config.Bind("Matching","AllowAI",false,"Allow computer-controlled aircraft to use compatible new weapons.");
            ShowHidden=Config.Bind("NativeMenu","ShowHidden",false,"Show hidden weapons with a restore button.");
            BlockTouching=Config.Bind("NativeMenu","BlockTouching",true,"Block additions that intersect another store. Requires a graphics device.");
            HideDuplicates=Switch("NativeMenu","HideDuplicatePayloads",true,"Collapse duplicate payload rows in the dropdown without removing preset or network IDs.");
            CapacityHints=Switch("NativeMenu","CapacityHints",true,"Add the largest listed quantity to hover descriptions and native dropdown choices.");
        }
        partial void StartRuntime()
        {
            patches.PatchAll(typeof(Plugin).Assembly);
            if(serviceEnabled)
            {
                try
                {
                    Hook(typeof(WeaponManager),"Fire","ServiceFireGuard",null,null);
                    Hook(typeof(WeaponManager),"FireGuns","ServiceFireGuard",null,null);
                }
                catch(Exception ex){serviceEnabled=false;Warn("Ground service disabled: "+ex.Message);}
            }
            if(cards || presets || CapacityHints || TwoRows)
            {
                try
                {
                    Hook(typeof(WeaponSelector),"HoverWeapon","ResolveHint",cards?"Inspect":null,null);
                    if(cards || presets || TwoRows)
                    {
                        Hook(typeof(AircraftSelectionMenu),"SpawnPreview",null,"BindPanel",null);
                        Hook(typeof(WeaponSelector),"DropdownChanged",null,"SelectionChanged",null);
                        Hook(typeof(LoadoutSelector),"CargoManagerToggled",null,"CargoVisibility",null);
                    }
                }
                catch(Exception ex){Warn("Hangar integration unavailable: "+ex.Message);}
            }
            if(presets)
            {
                try {Hook(typeof(MessageUI),"LateUpdate","BeginChatPoll",null,"EndChatPoll");}
                catch(Exception ex){Warn("Preset chat focus protection unavailable: "+ex.Message);}
            }
            bool safe=Switch("NativeMenu","SafeTooltips",true,"Use text for incomplete projectile tooltips.");
            if(safe || CapacityHints)
                Hook(typeof(AircraftSelectionMenu),"DisplayInfo",safe?"SafeDisplay":null,"Description",null);
            if(strictNetwork)Logger.LogWarning("Matching peer check enabled. Enabled hosts require matching plans before joining.");
        }
        partial void StopRuntime(){CloseService(null);if(panel)Destroy(panel);Fit.Library.Reset();Fit.Saved.ClearSources();}
        partial void Decision(HardpointSet set,WeaponMount w,ref string result){result=Fit.Library.Result(set,w);}
        partial void TrackLists(bool enabled){Fit.Library.Track(enabled,plans.Values);}
        static T ReadField<T>(object target,string field) where T:class
        {return AccessTools.Field(target.GetType(),field)?.GetValue(target) as T;}
        static void Description(AircraftSelectionMenu __instance,WeaponMount __0)
        {
            if(!active || !__instance || !__0)return;
            try
            {
                var text=ReadField<TMP_Text>(__instance,"info");
                if(!text)return;
                int max=CapacityHints && currentHint && currentHint.mount==__0 ? currentHint.maximum : 0;
                if(max>0 || Picker.Blank(text.text))text.text=Picker.WithCapacity(__0,max,text.text);
            }
            catch(Exception e){active.Warn("Description fallback: "+e.Message);}
        }
        static bool SafeDisplay(AircraftSelectionMenu __instance,WeaponMount __0)
        {
            if(!active || active.quitting || !__instance)return true;
            try
            {
                var issue=HoverIssue(__0);
                if(issue==null)return true;
                var text=ReadField<TMP_Text>(__instance,"info");
                var image=ReadField<GameObject>(__instance,"weaponImageArea");
                var stats=ReadField<GameObject>(__instance,"weaponInfoArea");
                if(!text || !image || !stats)return true;
                text.text=Picker.Name(__0)+"\n"+Picker.Describe(__0);
                image.SetActive(false);stats.SetActive(false);
                active.Warn("Text tooltip for "+Cell(__0.jsonKey)+" ("+issue+").");
                return false;
            }
            catch(Exception e){active.Warn("Text tooltip unavailable: "+e.Message);return true;}
        }
    }
}
#endif