// Adapted from Echocean20/MoreLoadouts v1.6.0 (MIT). See Fitting/LICENSE.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace ULRML.Fit
{
    /// <summary>
    /// The positions an aircraft's moving parts go through: landing gear, gear and bay doors, flaps and other control surfaces,
    /// slats, airbrakes and nozzle doors. An aircraft's prefab only shows them parked, so they are worked out the way the game does.
    /// </summary>
    internal static class Moving
    {
        /// <summary>Some parts somewhere along their way. What is attached to them comes along.</summary>
        internal class Pose
        {
            internal readonly Dictionary<Transform, (Vector3 position, Quaternion rotation)> moved = new Dictionary<Transform, (Vector3, Quaternion)>();

            internal void Turn(Transform part, Quaternion rotation) => Move(part, null, rotation);

            internal void Move(Transform part, Vector3? position, Quaternion? rotation)
            {
                if (part == null)
                    return;
                (Vector3 position, Quaternion rotation) now = moved.TryGetValue(part, out var known) ? known : (part.localPosition, part.localRotation);
                moved[part] = (position ?? now.position, rotation ?? now.rotation);
            }

            /// <summary>Where a part is in this pose.</summary>
            internal Matrix4x4 Place(Transform part, Transform root)
            {
                if (part == root || part.parent == null)
                    return part.localToWorldMatrix;
                (Vector3 position, Quaternion rotation) = moved.TryGetValue(part, out var known) ? known : (part.localPosition, part.localRotation);
                return Place(part.parent, root) * Matrix4x4.TRS(position, rotation, part.localScale);
            }
        }

        private const int GearSteps = 10, DoorSteps = 5, FlapSteps = 4;

        internal static List<Pose> Poses(Transform root)
        {
            List<Pose> poses = new List<Pose>();
            foreach (MonoBehaviour part in root.GetComponentsInChildren<MonoBehaviour>(true))
                try
                {
                    switch (part)
                    {
                        case LandingGear gear: Gear(gear, poses); break;
                        case ControlSurface surface: Surface(surface, poses); break;
                        case CargoRamp _: break;
                        case BayDoor door: Door(door, poses); break;
                        case Airbrake brake: Brake(brake, poses); break;
                        case HighLiftDevice lift: Lift(lift, poses); break;
                        case SwivelDuctSystem duct: Duct(duct, poses); break;
                    }
                }
                catch (Exception e)
                {
                    Plugin.Log.LogWarning($"Couldn't work out how {part.name} on {root.name} moves: {e.Message}");
                }
            return poses.Where(p => p.moved.Count > 0).ToList();
        }

        private static T Get<T>(object from, string field) => AccessTools.Field(from.GetType(), field)?.GetValue(from) is T value ? value : default;

        private static IEnumerable<float> Steps(int count, float from = 0, float to = 1) => Enumerable.Range(0, count + 1).Select(i => Mathf.Lerp(from, to, i / (float)count));

        private static void Gear(LandingGear gear, List<Pose> poses)
        {
            Transform hinge = Get<Transform>(gear, "gearHinge"), strut = Get<Transform>(gear, "strutRotationTransform");
            if (strut == null)
                strut = Get<GameObject>(gear, "unsprung")?.transform;
            if (hinge != null)
            {
                Vector3 angles = Get<Vector3>(gear, "hingeBaseAngles");
                if (angles == Vector3.zero)
                    angles = hinge.localEulerAngles;
                float fold = Get<float>(gear, "foldDegrees"), twist = Get<float>(gear, "strutRotation");
                Vector3 shift = Get<Vector3>(gear, "hingeFoldMotion");
                foreach (float amount in Steps(GearSteps))
                {
                    Pose pose = new Pose();
                    pose.Move(hinge, hinge.localPosition + shift * amount, Quaternion.Euler(angles + new Vector3(fold * amount, 0, 0)));
                    if (twist != 0)
                        pose.Turn(strut, Quaternion.Euler(0, twist * amount, 0));
                    foreach (GearPart part in Get<GearPart[]>(gear, "movingParts") ?? Array.Empty<GearPart>())
                        if (part.transform != null && part.foldAngles != Vector3.zero)
                            pose.Turn(part.transform, Quaternion.Euler(Vector3.Lerp(Vector3.zero, part.foldAngles, amount)));
                    poses.Add(pose);
                }
            }
            foreach (float amount in Steps(DoorSteps))
            {
                Pose pose = new Pose();
                foreach (LandingGear.GearDoor door in Get<List<LandingGear.GearDoor>>(gear, "gearDoors") ?? new List<LandingGear.GearDoor>())
                    pose.Turn(door.transform, Quaternion.Euler(Vector3.Lerp(door.closedAngle, door.openAngle, amount)));
                poses.Add(pose);
            }
        }

        private static void Surface(ControlSurface surface, List<Pose> poses)
        {
            Transform mesh = Get<GameObject>(surface, "visibleMesh")?.transform;
            if (mesh != null)
            {
                float pitch = Get<float>(surface, "pitchRange");
                float most = Mathf.Abs(pitch) + Mathf.Abs(Get<float>(surface, "rollRange")) + Mathf.Abs(Get<float>(surface, "yawRange"));
                foreach (float angle in Get<bool>(surface, "flap") ? Steps(FlapSteps, 0, -pitch) : Steps(FlapSteps * 2, -most, most))
                {
                    Pose pose = new Pose();
                    pose.Turn(mesh, mesh.localRotation * Quaternion.AngleAxis(angle, Vector3.right));
                    poses.Add(pose);
                }
            }
            float split = Get<float>(surface, "maxSplit");
            Transform upper = Get<Transform>(surface, "splitUpper"), lower = Get<Transform>(surface, "splitLower");
            if (split > 0 && upper != null && lower != null)
                foreach (float angle in Steps(FlapSteps, 0, split))
                {
                    Pose pose = new Pose();
                    pose.Turn(upper, upper.localRotation * Quaternion.AngleAxis(angle, Vector3.right));
                    pose.Turn(lower, upper.localRotation * Quaternion.AngleAxis(-angle, Vector3.right));
                    poses.Add(pose);
                }
        }

        private static void Door(BayDoor door, List<Pose> poses)
        {
            Vector3 angles = door.transform.localEulerAngles;
            foreach (float amount in Steps(DoorSteps))
            {
                Pose pose = new Pose();
                pose.Turn(door.transform, Quaternion.Euler(angles.x, angles.y, amount * Get<float>(door, "hingeAngle")));
                poses.Add(pose);
            }
        }

        private static void Brake(Airbrake brake, List<Pose> poses)
        {
            foreach (float amount in Steps(DoorSteps))
            {
                Pose pose = new Pose();
                foreach (Transform part in Get<Transform[]>(brake, "transforms") ?? Array.Empty<Transform>())
                    if (part != null)
                        pose.Turn(part, part.localRotation * Quaternion.Euler(amount * Get<float>(brake, "maxAngle"), 0, 0));
                poses.Add(pose);
            }
        }

        private static void Lift(HighLiftDevice lift, List<Pose> poses)
        {
            foreach (float amount in Steps(FlapSteps))
            {
                Pose pose = new Pose();
                foreach (object part in Get<IEnumerable>(lift, "movingParts") ?? Array.Empty<object>())
                    pose.Move(Get<Transform>(part, "transform"),
                        Get<bool>(part, "move") ? Vector3.Lerp(Get<Vector3>(part, "positionRetracted"), Get<Vector3>(part, "positionDeployed"), amount) : (Vector3?)null,
                        Get<bool>(part, "rotate") ? Quaternion.Euler(Vector3.Lerp(Get<Vector3>(part, "anglesRetracted"), Get<Vector3>(part, "anglesDeployed"), amount)) : (Quaternion?)null);
                poses.Add(pose);
            }
        }

        private static void Duct(SwivelDuctSystem duct, List<Pose> poses)
        {
            foreach (float amount in Steps(DoorSteps))
            {
                Pose pose = new Pose();
                foreach (System.Reflection.FieldInfo field in AccessTools.GetDeclaredFields(typeof(SwivelDuctSystem)))
                    if (field.FieldType.IsArray && field.GetValue(duct) is Array parts)
                        foreach (object part in parts)
                            if (part != null && part.GetType().Name == "ThrustDoor")
                                pose.Turn(Get<Transform>(part, "transform"), Quaternion.Euler(Vector3.Lerp(Get<Vector3>(part, "minAngle"), Get<Vector3>(part, "maxAngle"), amount)));
                            else if (part != null && part.GetType().Name == "MovingPanel")
                                pose.Move(Get<Transform>(part, "transform"), Vector3.Lerp(Get<Vector3>(part, "minPosition"), Get<Vector3>(part, "maxPosition"), amount),
                                    Quaternion.Euler(Vector3.Lerp(Get<Vector3>(part, "minRotation"), Get<Vector3>(part, "maxRotation"), amount)));
                poses.Add(pose);
            }
        }
    }
}
