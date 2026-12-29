using System;
using System.Collections.Generic;

namespace ULRML
{
    // A donor is evidence of a working aircraft rack, not a guarantee of clearance.
    internal sealed class Store
    {
        internal string Key, Kind;
        internal float Kg;
        internal int Count;
        internal bool Inside;
        internal object Handle;
        internal HashSet<string> Shared = new HashSet<string>(StringComparer.Ordinal);
    }

    internal static class Rules
    {
        internal static bool Any(string s, params string[] parts)
        {
            foreach (string part in parts) if (s.Contains(part)) return true;
            return false;
        }
        internal static bool KnownVariant(string key)
        {
            return key.StartsWith("JP_", StringComparison.Ordinal) ||
                key == "AH90" || key == "EA12" || key == "A19J" ||
                key == "F4E_Phantom" || key == "UT_Angler" || key == "UT_Skua" ||
                key == "HeavyLiftTandem1";
        }

        internal static bool Equipment(string label)
        {
            return Any(label, "cargo","cabin","cockpit","rescue","sling","tank","fuel","radome",
                "jammer","electronic","dorsal","radar","sonar","buoy","turret","gun","cannon",
                "laser","countermeasure","chaff","flare","engine","booster","troop","utility",
                "avionic","camera","supply","tailhook","jato","aerial refuel","dipping","ecm",
                "tow hook","equipment","sensor","hatch","conformal","ferry");
        }

        internal static bool Special(string key, bool referenceOnly=false)
        {
            return Equipment(key) || Any(key,"nuclear","nuke","strategic","genie","air-2","air2_",
                "rotary","drum","pallet","container","submunition","silo","ground","shipmount",
                "tandem","rackonly","hull","built_in","builtin","torpedo","depthcharge","_torp",
                "dummy","training","smoke","testonly","_test","_drone","_tel","_vls","floorlauncher",
                "internalfuel","_livery","_chimera","_darkreach","_ucav","_ta30","_utilityhelo",
                "_vtol","ut_air_","ut_buoy") || (!referenceOnly && Any(key,
                "_wingtip","bayouter","fuselage","_sidebay","_mainbay","_raised","_rearsliding",
                "_side_","_outer","_inner","_left","_right"));
        }

        internal static bool Extended(string name, bool bay)
        {
            string n=(name??"").ToLowerInvariant().Replace('-',' ').Replace('_',' ');
            return Any(n,"heater","wingtip","wing tip","rail","sidebay","side bay","fuselage","aux") ||
                (!bay && !Any(n,"pylon","wing","rack","store","outer","inner","outboard","inboard","stub",
                    "ventral","belly","centerline","centreline","bomb","mount","mid l","mid r","outrigger","external"));
        }

        internal static string Kind(string key, bool bomb, bool missile)
        {
            if (bomb) return "bomb";
            if (!missile) return "";
            if (Any(key,"ashm","anti_ship","antiship","tusko","hasm","agm","atgm","cruise",
                "bomb","arad","lrmc","blackout","mpbm","kinzhal","lcm1","arm1","arm2","_arm_",
                "spice","kh47","hypersonic","kem1","r6_single","kh29","kh31",
                "mafat_lm50","mafat_chandelier","mafat_firefly")) return "strike";
            if (Any(key,"aam","heater","srirm","irms","irm1","irm2","ir_missile","air_tyen","karambit","havedash",
                "plr27","aim-","aim_","aim9","aim120","_r27","_r60","_r73","_r77")) return "air";
            if (Any(key,"rocket","agr","hydra")) return "rocket";
            return "";
        }

        internal static bool Positive(float value)
        {
            return value > 0 && !float.IsInfinity(value) && !float.IsNaN(value);
        }

        static readonly int[] TrialSizes={2,4,6,8,12,16,24,32,40,50};

        // Evidence is limited to the pre-scan lists. A matching rack in another
        // aircraft is only a proxy for fit, especially with closed bay doors.
        internal static string Evaluate(Store rack, List<Store> original, bool bay, float limit,
            int ceiling, bool relax, bool trial, bool approved, bool sameRole=false, bool useLimit=false)
        {
            if (rack.Inside != bay || rack.Count < 1 || rack.Count > ceiling ||
                !Positive(rack.Kg) || float.IsNaN(limit) || float.IsInfinity(limit) || limit < 0 ||
                (limit > 0 && rack.Kg > limit + 0.01f)) return "limit";
            bool wider=sameRole && rack.Kind!="missile" && !String.IsNullOrEmpty(rack.Kind);
            // One pass per candidate. An exact shared rack has priority over a same-role match.
            int most=0;
            bool useStationMass=useLimit && limit>0;
            foreach(var x in original)
            {
                if(x.Inside!=bay || x.Count<1 || !Positive(x.Kg))continue;
                if(!useStationMass && x.Kg+0.01f<rack.Kg)continue;
                if(!relax && x.Kind!=rack.Kind)continue;
                bool shared=!relax && rack.Shared.Contains(x.Key);
                if(!relax && !wider && !shared)continue;
                if(x.Count>=rack.Count)
                {
                    if(relax)return "override";
                    if(shared)return "match";
                }
                most=Math.Max(most,x.Count);
            }
            if(most==0)return "no anchor";
            if(most>=rack.Count)return "same role";
            if(approved)return "approved trial";
            if(trial)
                foreach(int size in TrialSizes)
                    if(size>most)return rack.Count<=size ? "trial" : "review";
            return "review";
        }
    }
}