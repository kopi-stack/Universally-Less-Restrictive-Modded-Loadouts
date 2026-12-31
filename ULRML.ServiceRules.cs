using System;

namespace ULRML
{
    public enum ServiceArea { AirbaseOrPoint, AirbaseOnly, PointOnly }

    internal static class ServiceRules
    {
        internal static bool Modifiers(bool ctrl,bool shift,bool alt,bool actualCtrl,bool actualShift,bool actualAlt)
        {
            return ctrl==actualCtrl && shift==actualShift && alt==actualAlt;
        }

        internal static string Gate(bool host, bool pilot, bool landed, bool compressed, float speed,
            bool inRange, bool operational, bool moved,float speedLimit=1f,ServiceArea area=ServiceArea.PointOnly)
        {
            if(!host) return "Only the solo pilot or the local host can change loadout.";
            if(!pilot) return "Local pilot and aircraft required.";
            if(!landed || !compressed) return "Land with weight on the wheels.";
            if(!(speed>=0 && speed<speedLimit))return "Park below "+speedLimit.ToString("0.##")+" m/s.";
            if(moved)return "Aircraft moved from its parking position.";
            if(!inRange)
            {
                if(area==ServiceArea.PointOnly)return "Park within range of a friendly resupply point.";
                if(area==ServiceArea.AirbaseOnly)return "Park inside an operational friendly airbase.";
                return "Park inside a friendly airbase or near a resupply point.";
            }
            if(!operational) return "Resupply point unavailable or out of supplies.";
            return null;
        }

        internal static bool Amount(float amount)
        {
            return amount>=0 && amount<=float.MaxValue;
        }

        internal static string Resources(float cost,float funds,float mass,float? supply)
        {
            if(!Amount(Math.Abs(cost)) || !Amount(funds) || !Amount(mass) || (supply.HasValue && !Amount(supply.Value)))
                return "Invalid price or supplies.";
            if(cost>funds) return "Insufficient funds.";
            if(supply.HasValue && (supply.Value<=0 || mass>supply.Value)) return "Insufficient supplies.";
            return null;
        }

        internal static int Seconds(int changes,int refills,float mass,int percent=100)
        {
            double seconds=4d+changes*3d+refills+Math.Ceiling(mass/250d);
            return (int)Math.Max(1d,Math.Min(120d,Math.Ceiling(seconds*percent/100d)));
        }

        internal static bool SameQuote(float oldCost,float cost,float oldMass,float mass,int seconds,int oldSeconds)
        {
            return oldCost==cost && oldMass==mass && seconds==oldSeconds;
        }
    }
}
