#if OFFLINE
using System;
using System.Collections.Generic;
using System.IO;
using ULRML.Fit;

internal static class ProfileTests
{
    static int tests;
    static void Check(bool yes,string what)
    {
        if(!yes)throw new InvalidOperationException("Profile test failed: "+what);
        tests++;
    }
    static string Slot(string craft,int slot,params string[] guides)
    {return ProfileFile.StationKey(craft,slot,"position",true,guides);}
    internal static void Run()
    {
        string folder=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"profile-tests",Guid.NewGuid().ToString("N"));
        string file=Path.Combine(folder,"air-1.dat");
        var profile=new ProfileFile(file,"7-test");
        string a=Slot("A",0,"x","y"),b=Slot("A",1,"z");
        string yes=ProfileFile.Pair(a,"m1"),no=ProfileFile.Pair(b,"m1");
        profile.Read();
        Check(profile.Get(yes)==null,"first launch");
        profile.Put(yes,"+");profile.Put(no,"-");profile.Write();
        var next=new ProfileFile(file,"7-test");next.Read();
        Check(next.Get(yes)=="+" && next.Get(no)=="-","restart keeps acceptances and rejections");
        Check(!next.Changed,"warm start avoids rewrite");
        Check(a==Slot("A",0,"y","x"),"guide order independent");
        Check(next.Get(ProfileFile.Pair(Slot("A2",0,"x","y"),"m1"))==null,"new aircraft revision");
        Check(next.Get(ProfileFile.Pair(a,"m2"))==null,"new rack");
        Check(next.Get(ProfileFile.Pair(b,"m1-new"))==null,"updated weapon");
        Check(a!=ProfileFile.StationKey("A",0,"moved",true,new[]{"x","y"}),"hardpoint moved");
        Check(a!=ProfileFile.StationKey("A",0,"position",false,new[]{"x","y"}),"bay changed");
        Check(a!=Slot("A",0,"x","z") && next.Get(no)=="-","only affected guide misses");
        var changed=new ProfileFile(file,"8-test");changed.Read();
        Check(changed.Count==0,"game/rules invalidation");
        next.Put(no,"+");next.Write();profile.Read();
        Check(profile.Get(no)=="+","atomic update");
        next.Put(yes,"-");profile.Read();
        Check(profile.Get(yes)=="+","unfinished scan cannot change checkpoint");
        next.Retain(new HashSet<string>{yes});next.Write();profile.Read();
        Check(profile.Count==1 && profile.Get(no)==null,"bounded history");
        File.AppendAllText(file,"broken");
        bool bad=false;
        try{profile.Read();}catch(InvalidDataException){bad=true;}
        Check(bad && profile.Count==0,"reject damaged profile");
        profile.Put(yes,"+");profile.Write();next.Read();
        Check(next.Get(yes)=="+","recover after damage");
        var weapons=new ProfileFile(Path.Combine(folder,"weapons.dat"),"7-test");
        weapons.Put("mount-a","-1,-2,-3,1,2,3");weapons.Write();weapons.Read();
        Check(weapons.Get("mount-a")=="-1,-2,-3,1,2,3" && weapons.Get("mount-b")==null,"weapon profiles");
        Console.WriteLine(tests+" profile checks passed.");
    }
}
#endif
