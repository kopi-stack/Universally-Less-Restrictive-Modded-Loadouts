// Adapted from Echocean20/MoreLoadouts v1.6.0 (MIT). See Fitting/LICENSE.
using System.Linq;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SharedByMods
{
    /// <summary>
    /// Widens the weapon list that opens from a hardpoint, so long names aren't cut off.
    /// Compiled into both Split Pylons and ULRML, so either works alone. With both, the first to run does it.
    /// Hangar Presets has its own copy; measuring again gives the same width, so the order doesn't matter.
    /// </summary>
    [HarmonyPatch(typeof(TMP_Dropdown), nameof(TMP_Dropdown.Show))]
    internal static class WideWeaponList
    {
        // Wide enough that no weapon name is squeezed while it is being measured.
        private const float MeasuringWidth = 4000f;

        /// <summary>An empty object left in a list that has been widened. It goes away with the list.</summary>
        private const string Mark = "Widened";

        private static readonly AccessTools.FieldRef<WeaponSelector, TMP_Dropdown> WeaponDropdown =
            AccessTools.FieldRefAccess<WeaponSelector, TMP_Dropdown>("dropdown");

        private static void Prefix(GameObject ___m_Dropdown, out GameObject __state) => __state = ___m_Dropdown;

        // After ULRML puts its buttons in the list, which take up room.
        [HarmonyPriority(Priority.Low)]
        private static void Postfix(TMP_Dropdown __instance, GameObject ___m_Dropdown, GameObject __state)
        {
            // Clicking the scroll bar of an open list "shows" the same list again.
            if (!ULRML.Fit.Library.Offered || ___m_Dropdown == null || ___m_Dropdown == __state || ___m_Dropdown.transform.Find(Mark) != null)
                return;

            // Every dropdown in the game comes through here; only touch the hardpoint weapon lists.
            WeaponSelector selector = __instance.GetComponentInParent<WeaponSelector>();
            if (selector == null || WeaponDropdown(selector) != __instance)
                return;

            GameObject mark = new GameObject(Mark, typeof(RectTransform));
            mark.SetActive(false);
            mark.transform.SetParent(___m_Dropdown.transform, false);
            FitToNames((RectTransform)___m_Dropdown.transform, __instance.GetComponentInParent<Canvas>().rootCanvas);
        }

        private static void FitToNames(RectTransform list, Canvas canvas)
        {
            // Only the names themselves: other mods may put more in the list.
            TMP_Text[] labels = list.GetComponentsInChildren<TMP_Text>().Where(l => l.transform.parent.TryGetComponent(out Toggle _)).ToArray();
            if (labels.Length == 0)
                return;

            float originalWidth = list.rect.width;
            float left = list.localPosition.x + list.rect.xMin;

            // The labels shrink their font when short of space, so give them plenty before measuring.
            list.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, MeasuringWidth);
            float width = originalWidth;
            foreach (TMP_Text label in labels)
            {
                label.ForceMeshUpdate();
                float surround = MeasuringWidth - label.rectTransform.rect.width; // scrollbar, padding
                float text = label.textBounds.size.x + label.margin.x + label.margin.z;
                width = Mathf.Max(width, surround + text + label.fontSize);
            }

            // Grow to the right, keeping the left edge lined up with the hardpoint's column.
            list.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
            Vector3 position = list.localPosition;
            position.x += left - (position.x + list.rect.xMin);
            list.localPosition = position;

            // Slide back left if that runs off the screen.
            RectTransform screen = (RectTransform)canvas.transform;
            float right = screen.InverseTransformPoint(list.TransformPoint(list.rect.max)).x;
            float overflow = right - screen.rect.xMax;
            if (overflow > 0f)
                list.position -= screen.TransformVector(new Vector3(overflow, 0f, 0f));
        }
    }
}
