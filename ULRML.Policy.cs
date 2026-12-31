using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ULRML
{
    internal enum FitMode { Balanced, Realistic, Unrestricted }

    internal static class Policy
    {
        internal static FitMode Mode(string text,FitMode fallback)
        {
            foreach(FitMode option in Enum.GetValues(typeof(FitMode)))
                if(String.Equals(option.ToString(),text,StringComparison.OrdinalIgnoreCase))return option;
            return fallback;
        }
        internal static bool AI(bool enabled,FitMode mode)
        {return enabled && mode!=FitMode.Unrestricted;}
        internal static bool Accept(FitMode mode,string result)
        {return result==null || (mode==FitMode.Unrestricted && result.StartsWith("warning ",StringComparison.Ordinal));}
        internal static bool Peer(int version,int expected,string own,string remote)
        {return version==expected && own!=null && own.Length==64 && String.Equals(own,remote,StringComparison.Ordinal);}
    }

    public sealed partial class Plugin
    {
        // Apply the option limit only after physical checks. Otherwise a rejected
        // heavy rack could displace a smaller, usable one before it is measured.
        System.Collections.IEnumerator FinaliseGroups()
        {
            var frame=System.Diagnostics.Stopwatch.StartNew();
            foreach(var pair in plans.ToArray())
            {
                if(frame.ElapsedMilliseconds>=2){yield return null;frame.Restart();}
                var plan=pair.Value;
                foreach(var note in plan.Notes)
                {
                    int j=note.Key;
                    string label=j+" "+plan.Groups[j].name;
                    int n=0,arms=0;
                    List<WeaponMount> choices;
                    if(plan.Added.TryGetValue(j,out choices))
                    {
                        var keep=new List<WeaponMount>();
                        foreach(var w in choices)
                        {
                            string result=null;
                            Decision(plan.Groups[j],w,ref result);
                            bool ok=Policy.Accept(plan.Mode,result);
                            string detail=j+":"+w.jsonKey+" x"+w.ammo+" "+w.mass.ToString(CultureInfo.InvariantCulture)+" kg";
                            if(!ok){Row(pair.Key,label,"fit rejected",detail+" / "+result);continue;}
                            if(!Equipment(w) && arms++>=capOptions){Row(pair.Key,label,"choice limit",detail);continue;}
                            if(result!=null)Row(pair.Key,label,"fit warning",detail+" / "+result);
                            keep.Add(w);
                            Row(pair.Key,label,plan.Reasons[j][w],detail);
                        }
                        n=keep.Count;
                        if(n==0)plan.Added.Remove(j);else plan.Added[j]=keep;
                    }
                    int cut=note.Value.IndexOf(',');
                    Row(pair.Key,label,note.Value.Substring(0,cut),n+" proposed"+note.Value.Substring(cut)+", "+plan.Mode);
                }
                plan.Notes.Clear();plan.Reasons.Clear();
                if(plan.Added.Count==0)plans.Remove(pair.Key);
            }
        }
        partial void Decision(HardpointSet set,WeaponMount w,ref string result);
    }
}