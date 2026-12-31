#if !OFFLINE
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Bootstrap;
using HarmonyLib;
using NuclearOption.MissionEditorScripts;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Menu=ULRML.Fit.ShowListPatch;

namespace ULRML
{
    internal sealed class HintMount : MonoBehaviour {internal WeaponMount mount;internal int maximum;}

    public sealed partial class Plugin
    {
        bool cards,presets,readOld;
        PresetBook presetBook;
        LoadoutPanel panel;
        // NO_ChatUI polls both inside CheckChatBox and from a LateUpdate postfix.
        // Scope the shared input flag to that call, including its postfixes.
        static void BeginChatPoll(out bool __state)
        {
            __state=PresetFocus.Enter(active && active.panel && active.panel.EditingPreset,
                ref InputFieldChecker.InsideInputField);
        }
        static void EndChatPoll(bool __state)
        {
            PresetFocus.Exit(__state,ref InputFieldChecker.InsideInputField);
        }
        static HintMount currentHint;
        static bool ResolveHint(TMP_Text __0,Action<WeaponMount> ___OnHover)
        {
            if(!__0 || !__0.TryGetComponent<HintMount>(out var hint) || !hint.mount)return true;
            var prior=currentHint;
            try{currentHint=hint;___OnHover?.Invoke(hint.mount);}
            finally{currentHint=prior;}
            return false;
        }
        static void BindPanel(AircraftSelectionMenu __instance)
        {
            if(!active || active.quitting || !__instance)return;
            try
            {
                var menu=ReadField<LoadoutSelector>(__instance,"loadoutSelector");
                var craft=ReadField<Aircraft>(__instance,"previewAircraft");
                if(active.panel)active.panel.Close();
                if(!menu || !craft || !craft.definition)return;
                bool other=Chainloader.PluginInfos.ContainsKey("com.nikkorap.loadoutpresets") ||
                    Chainloader.PluginInfos.ContainsKey("com.nikkorap.spiny.loadoutpresets");
                string note=null;
                if(active.presets && other)
                {
                    note="Disable Loadout Presets in NOMM to use this panel.";
                    active.Warn(note);
                }
                if(active.presets && !other && active.presetBook==null)
                {
                    try
                    {
                        var data=new PresetBook(Path.Combine(Paths.ConfigPath,"ULRML","Presets.tsv"));
                        if(active.readOld)
                        {
                            foreach(string source in new[]{"Legacy","Spiny"})
                            {
                                string path=Path.Combine(Paths.ConfigPath,source=="Legacy" ?
                                    "com.nikkorap.loadoutpresets.cfg" : "com.nikkorap.spiny.loadoutpresets.cfg");
                                if(!File.Exists(path))continue;
                                try {Log.LogInfo("Read "+data.Import(File.ReadLines(path),source)+" "+source+" presets.");}
                                catch(Exception ex){active.Warn("Could not import "+source+": "+ex.Message);}
                            }
                        }
                        active.presetBook=data;
                    }
                    catch(Exception ex){note="Cannot read Presets.tsv. Check the log.";active.Warn(note+" "+ex.Message);}
                }
                if(!active.panel || active.panel.gameObject!=__instance.gameObject)
                {
                    if(active.panel)Destroy(active.panel);
                    active.panel=__instance.gameObject.AddComponent<LoadoutPanel>();
                }
                active.panel.Bind(menu,craft.definition,ReadField<TMP_Text>(__instance,"info"),
                    active.cards,active.presets && !other ? active.presetBook : null,note);
            }
            catch(Exception ex){if(active.panel)active.panel.Close();active.Warn("Loadout panel: "+ex);}
        }
        static void SelectionChanged(WeaponSelector __instance)
        {
            if(active && active.panel)active.panel.Changed(__instance);
        }
        static void Inspect(WeaponSelector __instance,TMP_Text __0)
        {
            if(active && active.panel && __0)active.panel.Hover(__instance,__0);
        }
        static void CargoVisibility(LoadoutSelector __instance,bool __1)
        {
            if(active && active.panel)active.panel.Cargo(__instance,__1);
        }
    }
}
#endif
