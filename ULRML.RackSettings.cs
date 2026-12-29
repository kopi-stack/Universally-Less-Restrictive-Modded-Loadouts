using System;
using System.Collections.Generic;
using System.IO;

namespace ULRML
{
    public sealed partial class Plugin
    {
        const string RackHelp="Balanced only. Test larger existing racks within count, mass and fit limits. Set false for this aircraft to opt out.";

        // Old builds wrote false for every aircraft, even if no preference had been set.
        // Detect that uniform configuration before BepInEx refreshes its version header.
        internal static List<string> OldRackSections(TextReader input)
        {
            var sections=new List<string>();
            const string header="## Settings file was created by plugin Universally Less Restrictive Modded Loadouts v";
            string first=input.ReadLine() ?? "";
            Version old;
            if(!first.StartsWith(header,StringComparison.Ordinal) ||
               !Version.TryParse(first.Substring(header.Length),out old) ||
               old.Major!=0 || old.Minor!=4 || old.Build<0 || old.Build>=7)return sections;
            string line,section=null;
            while((line=input.ReadLine())!=null)
            {
                line=line.Trim();
                if(line.StartsWith("[",StringComparison.Ordinal))
                {
                    section=line.StartsWith("[Aircraft.",StringComparison.Ordinal) && line.EndsWith("]",StringComparison.Ordinal)
                        ? line.Substring(1,line.Length-2) : null;
                    continue;
                }
                if(section==null || !line.StartsWith("AutoFitRacks",StringComparison.Ordinal))continue;
                int eq=line.IndexOf('=');
                if(eq<0 || line.Substring(0,eq).Trim()!="AutoFitRacks")continue;
                // Somebody already configured individual aircraft. Preserve their whole selection.
                if(!String.Equals(line.Substring(eq+1).Trim(),"false",StringComparison.OrdinalIgnoreCase))
                {sections.Clear();break;}
                sections.Add(section);
            }
            return sections;
        }

        void UpgradeRackDefaults()
        {
            var path=Config.ConfigFilePath;
            if(!File.Exists(path))return;
            List<string> previous;
            using(var input=File.OpenText(path))previous=OldRackSections(input);
            if(previous.Count==0)return;
            string backup=path+".pre-0.4.7.bak";
            if(!File.Exists(backup))File.Copy(path,backup);
            foreach(var section in previous)
                Config.Bind(section,"AutoFitRacks",true,RackHelp).Value=true;
            Logger.LogInfo("Enabled AutoFitRacks for "+previous.Count+" previous aircraft entries. Balanced only. Backup: "+backup);
        }

        sealed class AircraftSettings
        {
            internal FitMode Profile;
            internal bool Extended,Arms,Electronics,Relax,Automatic,Trial;
            internal int BayMax,PylonMax;
            internal HashSet<string> Wider,Limits,Skip,Blocked,Approved;
        }

        AircraftSettings ReadAircraftSettings(string id)
        {
            string cfg=Section(id);
            bool mod=registered.Contains(id) || Rules.KnownVariant(id) || extraPlanes.Contains(id) ||
                (captured && !originals.Contains(id));
            if(!Switch(cfg,"Enabled",true,"Enable ULRML additions for this aircraft."))
            {Row(id,"-","disabled","");return null;}
            bool extend=Switch(cfg,"ExtendedStations",true,"Try same-role racks on heater bays, rails, auxiliary and unrecognised weapon groups.");
            var wider=Keys(Config.Bind(cfg,"SameRoleGroups","","Additional group numbers, comma-separated, or * for all eligible groups. Check clearance.").Value);
            var limits=Keys(Config.Bind(cfg,"UseStationLimitGroups","","Experimental. Exact group numbers allowed heavier weapons up to a positive declared station limit. Check clearance.").Value);
            var skip=Keys(Config.Bind(cfg,"SkipGroups","","Group numbers, comma-separated. Skip all additions on these stations.").Value);
            var profile=Policy.Mode(Config.Bind(cfg,"Profile","Inherit","Inherit, Realistic, Balanced or Unrestricted.").Value,mode);
            if(id=="F4E_Phantom" && !Switch(cfg,"TryPhantom",false,"Experimental. The Phantom validates its loadout at spawn and may remove unapproved mounts."))
            {Row(id,"-","aircraft filter","Phantom spawn validation. TryPhantom is disabled.");return null;}
            bool arms=Switch(cfg,"Weapons",true,"Offer compatible mod weapons.") && (mod || stock);
            bool ea=Switch(cfg,"Electronics",true,"Allow jammers and capacitors on powered aircraft.");
            bool relax=Switch(cfg,"OverrideRestrictions",false,"Risk of clipping or rejected saves. Relax role and common-rack rules on mod aircraft only. Other plugins retain final say.") && mod;
            bool automatic=Switch(cfg,"AutoFitRacks",true,RackHelp) && profile==FitMode.Balanced;
            bool trial=Switch(cfg,"TrialLargerRacks",false,"Experimental. Allow one step up in round count within mass limits. Test releases offline.");
            if(profile==FitMode.Realistic){relax=false;trial=false;}
            if(profile==FitMode.Unrestricted){relax=mod;trial=true;}
            int outer=Math.Max(0,Math.Min(8,Config.Bind(cfg,"PylonMax",8,"Maximum rounds per new external weapon mount, 0-8.").Value));
            int inner=Math.Max(0,Math.Min(50,Config.Bind(cfg,"BayMax",50,"Maximum rounds per new internal weapon mount, 0-50.").Value));
            var blocked=Keys(Config.Bind(cfg,"Block","","Exact mount IDs or groupIndex:mount pairs to exclude. Comma-separated.").Value);
            var approved=Keys(Config.Bind(cfg,"ApproveLarger","","Experimental groupIndex:mount pairs. Bypasses count evidence only. Respect ceilings.").Value);
            if(profile==FitMode.Realistic){wider.Clear();limits.Clear();approved.Clear();}
            if(relax || trial || approved.Count!=0 || limits.Count!=0 || wider.Count!=0) Warn(id+" experimental loadouts: check bay doors, separation, saved choices and rearming before multiplayer. Third-party filters may refuse them.");
            return new AircraftSettings
            {
                Profile=profile,Extended=extend,Arms=arms,Electronics=ea,Relax=relax,
                Automatic=automatic,Trial=trial,BayMax=inner,PylonMax=outer,
                Wider=wider,Limits=limits,Skip=skip,Blocked=blocked,Approved=approved
            };
        }
    }
}
