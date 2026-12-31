using System;

namespace ULRML
{
    internal static class ServiceRules
    {
        internal static string Gate(bool host, bool pilot, bool landed, bool compressed, float speed,
            bool inRange, bool operational, bool moved)
        {
            if(!host) return "Only the solo pilot or the local host can change loadout.";
            if(!pilot) return "Local pilot and aircraft required.";
            if(!landed || !compressed) return "Land with weight on the wheels.";
            if(!(speed>=0 && speed<1) || moved) return "Aircraft moved. Park below 1 m/s.";
            if(!inRange) return "Park within range of a friendly resupply point.";
            if(!operational) return "Resupply point unavailable or out of supplies.";
            return null;
        }

        internal static bool Amount(float amount)
        {
            return amount>=0 && amount<=float.MaxValue;
        }

        internal static string Resources(float cost,float funds,float mass,float supply)
        {
            if(!Amount(Math.Abs(cost)) || !Amount(funds) || !Amount(mass) || !Amount(supply))
                return "Invalid price or supplies.";
            if(cost>funds) return "Insufficient funds.";
            if(supply<=0 || mass>supply) return "Insufficient supplies.";
            return null;
        }

        internal static int Seconds(int changes,int refills,float mass)
        {
            return (int)Math.Min(120d,4d+changes*3d+refills+Math.Ceiling(mass/250d));
        }

        internal static bool SameQuote(float oldCost,float cost,float oldMass,float mass,int seconds,int oldSeconds)
        {
            return oldCost==cost && oldMass==mass && seconds==oldSeconds;
        }
    }
}
