#if !OFFLINE
using System;
using System.Linq;
using System.Collections.Generic;
using NuclearOption.Networking;
using NuclearOption.SavedMission;
using NuclearOption.MissionEditorScripts;
using UnityEngine;

namespace ULRML
{
    public sealed partial class Plugin
    {
#if !SERVICE_FIXTURE
        bool serviceEnabled;
        ServiceBay bay;
        string serviceMessage;
        float messageUntil;
        CursorLockMode oldLock;
        bool oldCursor;

        void CloseService(string reason)
        {
            if(bay!=null)
            {
                bay=null;
                Cursor.lockState=oldLock;
                Cursor.visible=oldCursor;
            }
            serviceMessage=reason;
            messageUntil=Time.unscaledTime+5;
        }

        string HostCheck(out Aircraft a)
        {
            a=null;
            if(!GameManager.GetLocalAircraft(out a) || !a) return "Enter your aircraft first.";
            if(!a.IsHost || !a.IsServer || !a.networked) return "Service is limited to the solo pilot or local host.";
            if(!hostOptIn || audit) return "Enable hosting and disable AuditOnly to use service.";
            if(!liveEdits || dirty || pending || fitting!=null || !SamePeer()) return "Waiting for a stable ULRML session.";
            if(!a.definition || String.IsNullOrEmpty(a.definition.jsonKey) || exclude.Contains(a.definition.jsonKey)) return "Aircraft excluded from service.";
            if(!a.weaponManager || a.disabled || !a.Player || !a.NetworkHQ || a.Player.HQ!=a.NetworkHQ ||
                !GameManager.IsLocalPlayer(a.Player)) return "Active local pilot required.";
            return null;
        }

        void UpdateService()
        {
            if(!serviceEnabled) return;
            try
            {
                bool typing=InputFieldChecker.InsideInputField;
                bool toggle=!typing && Pressed(toggleService.Value);
                if(bay==null && !toggle) return;
                if(bay!=null && (toggle || (!typing && Pressed(cancelService.Value)) || !Application.isFocused))
                {CloseService("Service cancelled.");return;}
                string reason=HostCheck(out var a);
                if(reason!=null){CloseService(reason);return;}
                if(bay==null)
                {
                    var opened=new ServiceBay(a,serviceArea.Value,parkingSpeed.Value,parkingTolerance.Value,
                        serviceTime.Value,serviceScale.Value);
                    reason=opened.Check(true);
                    if(reason!=null){CloseService(reason);return;}
                    var data=ReadPresets(out var note);
                    opened.Prepare(data,note);
                    oldCursor=Cursor.visible;
                    oldLock=Cursor.lockState;
                    bay=opened;
                }
                if(a!=bay.Plane){CloseService("Aircraft changed.");return;}
                reason=bay.Check(false);
                if(reason!=null){CloseService(reason);return;}
                if(!toggle && !typing && bay.FinishAt<=0)
                {
                    if(Pressed(quickRearm.Value))bay.SelectRearm();
                    else if(Pressed(quickPresets.Value))bay.SelectPresets();
                }
                Cursor.lockState=CursorLockMode.None;
                Cursor.visible=true;
                if(bay.FinishAt>0 && Time.time>=bay.FinishAt)
                {
                    var working=bay;
                    CloseService(null); // A native callback must never cause a second attempt.
                    string result=working.Commit();
                    Logger.LogInfo("Ground service: "+result);
                    CloseService(result);
                }
                else if(Time.unscaledTime>=bay.RefreshAt) bay.Refresh();
            }
            catch(Exception ex)
            {
                CloseService("Service stopped. Check the aircraft and BepInEx log.");
                Logger.LogError("Ground service: "+ex);
            }
        }

#endif
        sealed partial class ServiceBay
        {
            internal readonly Aircraft Plane;
            readonly Player pilot;
            readonly FactionHQ faction;
            readonly LandingGear[] gear;
            readonly WeaponManager manager;
            readonly HardpointSet[] sets,live;
            readonly Loadout original;
            readonly WeaponMount[] before;
            WeaponMount[] chosen;
            Rearmer supplier;
            GlobalPosition origin;
            Airbase field;
            bool usingBase;
            // Airbase loadouts use the game's allocation settlement. Only mobile
            // service has an individual Rearmer inventory to debit.
            float? AvailableStock => usingBase ? (float?)null : (supplier?supplier.Capacity:0f);
            readonly ServiceArea area;
            readonly float maxSpeed,moveLimit;
            readonly int timePercent,windowPercent;
            string layout,notice,stagingError;
            PresetBook book;
            Preset[] saved;

            internal float FinishAt,RefreshAt;
            static string Money(float amount) => amount.ToString("#,0.##");
            Quote displayed,accepted;

            internal ServiceBay(Aircraft a,ServiceArea area=ServiceArea.AirbaseOrPoint,
                float speed=1f,float tolerance=0.5f,int duration=100,int scale=0)
            {
                this.area=area;
                maxSpeed=speed;moveLimit=tolerance;timePercent=duration;windowPercent=scale;
                Plane=a;
                pilot=a.Player;
                faction=a.NetworkHQ;
                manager=a.weaponManager;
                original=manager.GetCurrentLoadout();
                gear=a.GetComponentsInChildren<LandingGear>(true);
                live=manager.hardpointSets;
                sets=a.definition.unitPrefab.GetComponentInChildren<WeaponManager>(true).hardpointSets;
                before=original.mounts.Select(m=>m.WeaponMount).ToArray();
                chosen=(WeaponMount[])before.Clone();
            }

            bool Inside(Airbase candidate)
            {
                if(!candidate || !candidate.center || candidate.disabled || candidate.CurrentHQ!=faction)return false;
                float radius=candidate.GetRadius();
                return radius>0 && ServiceRules.Amount(radius) &&
                    FastMath.InRange(Plane.GlobalPosition(),candidate.center.GlobalPosition(),radius);
            }

            Airbase FindField()
            {
                // The nearest centre can be outside a smaller base while a larger
                // one still contains the aircraft. Search once, then pin the field.
                var nearest=faction.GetNearestAirbase(Plane.transform.position,float.MaxValue,default(RunwayQuery));
                if(Inside(nearest))return nearest;
                foreach(var candidate in faction.GetAirbases())
                    if(candidate!=nearest && Inside(candidate))return candidate;
                return null;
            }

            internal string Check(bool opening)
            {
                if(!Plane || Plane.disabled || !manager || !pilot || !faction || Plane.Player!=pilot || Plane.NetworkHQ!=faction ||
                    manager.GetCurrentLoadout()!=original || manager.hardpointSets!=live)
                    return "Aircraft or loadout changed.";
                if(sets.Length==0 || sets.Length!=live.Length || before.Length!=sets.Length)
                    return "Unsupported station layout. Use the hangar.";
                bool contact=false;
                foreach(var g in gear)
                    if(g && g.isActiveAndEnabled && g.WeightOnWheel(0f)){contact=true;break;}
                var controller=faction.RearmMissionController;
                if(opening)
                {
                    origin=Plane.GlobalPosition();
                    field=FindField();
                    usingBase=area!=ServiceArea.PointOnly && field;
                    if(!usingBase && area!=ServiceArea.AirbaseOnly && controller)
                        controller.TryGetRearmer(Plane,out supplier);
                }

                bool near,active;
                if(usingBase)
                {
                    near=Inside(field) && faction.ContainsAirbase(field);
                    active=near;
                }
                else
                {
                    var point=supplier ? supplier.attachedUnit : null;
                    near=controller && supplier && controller.Rearmers.Contains(supplier) &&
                        FastMath.InRange(Plane.GlobalPosition(),supplier.GetPosition(),supplier.Range);
                    active=point && point!=Plane && point.NetworkHQ==faction && !point.disabled &&
                        point.isActiveAndEnabled && supplier.isActiveAndEnabled && supplier.Capacity>0 &&
                        point.GetComponent<Rearmer>()==supplier;
                }
                var reason=ServiceRules.Gate(Plane.IsHost && Plane.IsServer,Plane.Player==pilot,
                    Plane.IsLanded() && (usingBase || Plane.radarAlt<=1),contact,Plane.speed,near,active,
                    !FastMath.InRange(Plane.GlobalPosition(),origin,moveLimit),maxSpeed,
                    usingBase ? ServiceArea.AirbaseOnly : area);
                if(reason!=null)return reason;
                if(FinishAt>0)
                    return ServiceRules.Resources(accepted.Cost,pilot.Allocation,accepted.Mass,AvailableStock);
                return null;
            }

            internal void Prepare(PresetBook data,string note)
            {
                book=data;
                string unit=Plane.definition.unitName;
                var id=String.IsNullOrWhiteSpace(Plane.definition.jsonKey)?"unit:"+unit:Plane.definition.jsonKey;
                saved=data==null ? new Preset[0] : data.For(id,unit).Where(p=>!data.IsHidden(p)).ToArray();
                layout=String.Join("|",sets.Select(s=>Uri.EscapeDataString(s.name??"")+"#"+s.hardpoints.Count));
                notice=note;
                Refresh();
            }

            internal void Stage(Preset preset)
            {
                var next=new WeaponMount[sets.Length];
                var gaps=new List<int>();
                string error=preset.Check(layout,sets.Length,(i,key)=>{
                    if(key=="")return 1;
                    var choices=sets[i].weaponOptions.Where(w=>w && w.jsonKey==key).Distinct().ToArray();
                    if(choices.Length>1)return choices.Length;
                    if(choices.Length==0 || Unavailable(i,choices[0])!=null) gaps.Add(i+1);
                    else next[i]=choices[0];
                    return 1;
                });
                if(error!=null){notice=error;stagingError=error;Refresh();return;}
                stagingError=null;
                chosen=next;
                notice=gaps.Count==0 ? "Staged "+book.Label(preset)+". Stores only." :
                    "Missing or restricted. Leaving empty at "+String.Join(", ",gaps)+".";
                Refresh();
            }

            static bool Special(WeaponMount w) => w && (w.Cargo || w.Troops ||
                (w.info && (w.info.cargo || w.info.troops || w.info.nuclear)));

            string Unavailable(int i, WeaponMount w)
            {
                if(!w)return null;
                if(Special(w))return "Use hangar for cargo, troops or nuclear stores.";
                if(!WeaponChecker.MountAllowedHardpoint(w,sets[i]) || !WeaponChecker.MountAllowedHardpoint(w,live[i]))
                    return "Rack unavailable on this station.";
                if(!WeaponChecker.MountAllowedHQ(w,faction))return "Mission or faction restriction.";
                if(!WeaponChecker.MountAllowedAirbase(w,field))return "Unavailable at this base.";
                var entry=Fit.Library.Find(sets[i]);
                if(entry!=null && entry.addedSet.Contains(w) && Fit.Hidden.Has(entry,w))return "Hidden rack.";
                if(w.ammo<0 || !ServiceRules.Amount(w.emptyCost) ||
                    (w.info && (!ServiceRules.Amount(w.info.costPerRound) || !ServiceRules.Amount(w.info.massPerRound))))
                    return "Invalid rack data.";
                return null;
            }

            sealed class Quote
            {
                internal float Cost,Mass;
                internal int Changes,Refills,Duration;
                internal string Error;
                internal Loadout Proposed;
            }

            internal void Refresh()
            {
                RefreshAt=Time.unscaledTime+0.5f;
                var quote=new Quote();
                quote.Error=Calculate(quote);
                displayed=quote;
                if(accepted!=null && (quote.Error!=null || !Same(quote,accepted)))
                {
                    FinishAt=0;
                    accepted=null;
                    notice="Service cancelled. Review the updated quote.";
                }
            }
            static bool Same(Quote a,Quote b) => a.Changes==b.Changes && a.Refills==b.Refills &&
                ServiceRules.SameQuote(a.Cost,b.Cost,a.Mass,b.Mass,a.Duration,b.Duration);

            string Calculate(Quote q)
            {
                if(stagingError!=null)return stagingError;
                if(!usingBase && field && !Inside(field))field=null;

                for(int i=0;i<sets.Length;i++)
                {
                    if(live[i].name!=sets[i].name || live[i].hardpoints.Count!=sets[i].hardpoints.Count ||
                        live[i].hardpoints.Count==0 || live[i].hardpoints.Any(h=>h==null || !h.transform) ||
                        live[i].mount.WeaponMount!=before[i] || original.mounts[i].WeaponMount!=before[i])
                        return "Station "+(i+1)+" changed or damaged. Use the hangar.";
                    if(chosen[i]!=before[i]) q.Changes++;
                }

                // A normal top-up uses the same per-round prices and weights as Rearmer.
                var remaining=new Dictionary<WeaponInfo,int>();
                foreach(var station in Plane.weaponStations)
                {
                    var info=station.WeaponInfo;
                    if(!info || info.cargo)continue;
                    int rounds=station.GetAmmoTotal();
                    if(rounds<0 || !ServiceRules.Amount(info.massPerRound) || !ServiceRules.Amount(info.costPerRound))
                        return "Invalid ammunition data.";
                    remaining.TryGetValue(info,out int n);
                    remaining[info]=checked(n+rounds);
                    int need=station.FullAmmo-rounds;
                    if(need<=0 || info.massPerRound==0)continue;
                    if(info.nuclear)return "Use native rearm for nuclear stores.";
                    q.Refills++;
                    if(q.Changes==0 && !usingBase)
                    {
                        q.Cost+=need*info.costPerRound;
                        q.Mass+=need*info.massPerRound;
                    }
                }
                if(q.Changes==0 && q.Refills==0)return "Already fully armed.";
                // A new Loadout object also restores an unchanged conventional load
                // through the host's normal weapon replacement and pricing hooks.
                if(q.Changes>0 || usingBase)
                {
                    if(before.Any(Special))return "Remove cargo, troops or nuclear stores in the hangar first.";
                    q.Proposed=new Loadout(chosen.Select(Loadout.Mount.FromWeaponMountSafe).ToList());
                    float total=0;
                    for(int i=0;i<sets.Length;i++)
                    {
                        var w=chosen[i];
                        if(!w)continue;
                        var why=Unavailable(i,w);
                        if(why!=null)return "Station "+(i+1)+" / "+why;
                        if(!WeaponChecker.MountAllowedConflict(sets[i],q.Proposed) ||
                            !WeaponChecker.MountAllowedConflict(live[i],q.Proposed))
                            return "Station "+(i+1)+" blocked by another station.";
                        total+=WeaponChecker.GetMountCost(w,sets[i]);
                        if(!w.info)continue;
                        int count=checked(w.ammo*sets[i].hardpoints.Count);
                        remaining.TryGetValue(w.info,out int stock);
                        int reused=Math.Min(count,stock);
                        remaining[w.info]=stock-reused;
                        q.Mass+=(count-reused)*w.info.massPerRound;
                    }
                    string clash=Fit.Neighbours.ServiceClash(sets,chosen);
                    if(clash!=null)return "Station "+clash+".";
                    // The native SpawnWeapons handler debits the change in current value.
                    q.Cost=total-manager.GetCurrentValue(true);
                }
                q.Duration=ServiceRules.Seconds(q.Changes,q.Refills,q.Mass,timePercent);
                return ServiceRules.Resources(q.Cost,pilot.Allocation,q.Mass,AvailableStock);
            }

            internal void Confirm()
            {
                var prior=displayed;
                Refresh();
                if(displayed.Error!=null || !Same(displayed,prior)){notice="Quote changed. Review and confirm again.";return;}
                accepted=displayed;
                FinishAt=Time.time+accepted.Duration;
                notice="Keep parked. Cancel to stop without applying.";
            }

            internal string Commit()
            {
                if(accepted==null || FinishAt<=0 || Time.time<FinishAt)return "Service is not due.";
                FinishAt=0;
                string reason=Check(false);
                if(reason!=null)return reason;
                var q=new Quote();
                reason=Calculate(q);
                if(reason!=null || !Same(q,accepted))return reason??"Quote changed. Service cancelled.";
                if(q.Changes==0 && !usingBase)
                    return supplier.ProcessRearmRequest(Plane,out _) ? "Rearm processed. Check ammunition." : "No ammunition supplied.";
                float balance=pilot.Allocation;
                // The host SyncVar invokes WeaponManager_OnLoadoutChanged on both ends.
                // Never call SpawnWeapons or AddAllocation a second time.
                Plane.Networkloadout=q.Proposed;
                if(!usingBase && Plane.loadout==q.Proposed && q.Mass>0)
                    supplier.attachedUnit.RpcUpdateRearmerCapacity(Math.Max(0,supplier.Capacity-q.Mass));
                if(Plane.loadout!=q.Proposed || live.Where((s,i)=>s.mount.WeaponMount!=chosen[i]).Any())
                    return "Incomplete swap. Inspect stations before flight.";
                return (q.Changes==0?"Rearmed. Net cost ":"Loadout changed. Net cost ")+Money(balance-pilot.Allocation)+".";
            }
        }
    }
}
#endif
