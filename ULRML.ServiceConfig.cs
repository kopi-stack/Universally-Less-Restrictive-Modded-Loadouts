#if !OFFLINE && !SERVICE_FIXTURE
using BepInEx.Configuration;
using UnityEngine;

namespace ULRML
{
    public sealed partial class Plugin
    {
        ConfigEntry<KeyboardShortcut> toggleService,cancelService,quickRearm,quickPresets;
        ConfigEntry<ServiceArea> serviceArea;
        ConfigEntry<float> parkingSpeed,parkingTolerance;
        ConfigEntry<int> serviceTime,serviceScale;

        void ConfigureService()
        {
            const string group="Service";
            serviceEnabled=Switch(group,"Enabled",true,"Ground service for the local solo or host pilot. Restart after changing this.");
            serviceArea=Config.Bind(group,"Area",ServiceArea.AirbaseOrPoint,
                "AirbaseOrPoint uses an operational friendly airbase first, then a nearby supply point. PointOnly restores short range service.");
            parkingSpeed=Config.Bind(group,"MaxSpeedMps",1f,new ConfigDescription(
                "Speed must stay below this many metres per second with weight on a wheel.",new AcceptableValueRange<float>(0.1f,2.5f)));
            parkingTolerance=Config.Bind(group,"MovementToleranceMetres",0.5f,new ConfigDescription(
                "Cancel after moving this far from the opening position, in metres.",new AcceptableValueRange<float>(0.1f,5f)));
            serviceTime=Config.Bind(group,"TimePercent",100,new ConfigDescription(
                "Duration multiplier in percent. 50 halves the time. Final duration is 1 to 120 game seconds.",new AcceptableValueRange<int>(10,300)));
            serviceScale=Config.Bind(group,"WindowScalePercent",0,new ConfigDescription(
                "0 follows the hangar. A positive value scales this window independently, clamped to 70-160 percent.",new AcceptableValueRange<int>(0,160)));

            const string keys="Service.Keybinds";
            toggleService=Config.Bind(keys,"ToggleWindow",new KeyboardShortcut(KeyCode.X,KeyCode.LeftControl,KeyCode.LeftShift),
                "Open service or cancel and close it. Main key first, e.g. X + LeftControl + LeftShift. Either side of Ctrl, Shift or Alt works.");
            cancelService=Config.Bind(keys,"Cancel",new KeyboardShortcut(KeyCode.Escape),
                "Cancel and close the service window. None disables this binding.");
            quickRearm=Config.Bind(keys,"QuickRearm",new KeyboardShortcut(KeyCode.None),
                "Stage a refill in the open window. Confirmation is still required. None disables this binding.");
            quickPresets=Config.Bind(keys,"QuickPresetSwap",new KeyboardShortcut(KeyCode.None),
                "Show saved presets in the open window. None disables this binding.");
        }

        static bool Pressed(KeyboardShortcut shortcut)
        {
            if(shortcut.MainKey==KeyCode.None || !Input.GetKeyDown(shortcut.MainKey))return false;
            bool ctrl=false,shift=false,alt=false;
            foreach(var key in shortcut.Modifiers)
            {
                switch(key)
                {
                    case KeyCode.LeftControl: case KeyCode.RightControl: ctrl=true;break;
                    case KeyCode.LeftShift: case KeyCode.RightShift: shift=true;break;
                    case KeyCode.LeftAlt: case KeyCode.RightAlt: alt=true;break;
                    default: if(!Input.GetKey(key))return false;break;
                }
            }
            return ServiceRules.Modifiers(ctrl,shift,alt,
                Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl),
                Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift),
                Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt));
        }
    }
}
#endif
