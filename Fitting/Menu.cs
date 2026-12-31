// Adapted from Echocean20/MoreLoadouts v1.6.0 (MIT). See Fitting/LICENSE.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ULRML.Fit
{
    /// <summary>Added weapons the player doesn't want to see. They only disappear from this player's menu.</summary>
    internal static class Hidden
    {
        private const string Heading = "# Weapons hidden from the loadout menu: aircraft | place | weapon. Delete a line to bring one back.";

        private static string File => Path.Combine(Paths.ConfigPath, "ULRML hidden weapons.txt");

        private static HashSet<string> all;

        private static HashSet<string> All
        {
            get
            {
                if (all != null)
                    return all;
                all = new HashSet<string>();
                try
                {
                    if (System.IO.File.Exists(File))
                        all.UnionWith(System.IO.File.ReadAllLines(File).Select(l => l.Trim()).Where(l => l != "" && l[0] != '#'));
                }
                catch (Exception e)
                {
                    Plugin.Log.LogWarning("Couldn't read the hidden weapons: " + e.Message);
                }
                return all;
            }
        }

        private static string Line(Entry entry, WeaponMount mount) => $"{entry.craftKey} | {entry.index} {entry.slotName} | {mount.jsonKey}";

        internal static bool Has(Entry entry, WeaponMount mount) => All.Contains(Line(entry, mount));

        internal static void Set(Entry entry, WeaponMount mount, bool hidden)
        {
            if (!(hidden ? All.Add(Line(entry, mount)) : All.Remove(Line(entry, mount))))
                return;
            try
            {
                System.IO.File.WriteAllLines(File, new[] { Heading }.Concat(All.OrderBy(l => l, StringComparer.Ordinal)));
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Couldn't save the hidden weapons: " + e.Message);
            }
        }
    }

    /// <summary>Computer-controlled aircraft pick at random from everything on the list.</summary>
    [HarmonyPatch(typeof(WeaponManager), nameof(WeaponManager.SelectAIAircraftWeapons))]
    internal static class AiPatch
    {
        internal static bool Choosing { get; private set; }

        private static void Prefix() => Choosing = true;

        private static void Finalizer() => Choosing = false;
    }

    [HarmonyPatch(typeof(WeaponSelector), "PopulateOptions")]
    internal static class PopulatePatch
    {
        /// <summary>What was added to the list that is being filled in, if anything.</summary>
        internal static Entry Current { get; private set; }

        private static void Prefix(HardpointSet hardpointSet) => Current = Library.Find(hardpointSet);

        private static void Finalizer() => Current = null;
    }

    [HarmonyPatch(typeof(WeaponChecker), nameof(WeaponChecker.GetAvailableWeaponsNonAlloc))]
    internal static class AvailablePatch
    {
        private static void Postfix(HardpointSet hardpointSet, List<WeaponMount> outAvailable)
        {
            if (AiPatch.Choosing)
            {
                if (Library.Find(hardpointSet) is Entry entry)
                    outAvailable.RemoveAll(m => m != null && entry.addedSet.Contains(m) && (!Plugin.AiUsesAdded.Value || Neighbours.Overflows(entry, m)));
            }
            else if (PopulatePatch.Current is Entry entry)
                outAvailable.RemoveAll(m => m != null && entry.addedSet.Contains(m)
                    && (!Plugin.ShowHidden.Value && Hidden.Has(entry, m) || Neighbours.NeverFits(entry, hardpointSet, m) || Neighbours.Overflows(entry, m)));
        }
    }

    /// <summary>The menu sorts by name. This keeps the aircraft's own weapons together at the top.</summary>
    [HarmonyPatch]
    internal static class SortPatch
    {
        private static MethodBase Comparison() => typeof(WeaponSelector).GetNestedTypes(AccessTools.all).SelectMany(t => t.GetMethods(AccessTools.all))
            .FirstOrDefault(m => m.Name.StartsWith("<PopulateOptions>") && m.ReturnType == typeof(int)
                && m.GetParameters().Select(p => p.ParameterType).SequenceEqual(new[] { typeof(WeaponMount), typeof(WeaponMount) }));

        private static bool Prepare()
        {
            if (Comparison() != null)
                return true;
            Plugin.Log.LogWarning("This game version sorts weapons differently, so added ones are mixed in with the others");
            return false;
        }

        private static MethodBase TargetMethod() => Comparison();

        private static void Postfix(WeaponMount __0, WeaponMount __1, ref int __result)
        {
            if (!(PopulatePatch.Current is Entry entry))
                return;
            bool first = entry.addedSet.Contains(__0), second = entry.addedSet.Contains(__1);
            if (first != second)
                __result = first ? 1 : -1;
        }
    }

    /// <summary>Every change made in the menu goes through here, before it reaches the aircraft.</summary>
    [HarmonyPatch(typeof(LoadoutSelector), nameof(LoadoutSelector.SaveDefaults))]
    internal static class ChangePatch
    {
        private static void Prefix(LoadoutSelector __instance)
        {
            if (Plugin.BlockTouching.Value)
                Neighbours.ClearClashing(__instance);
        }
    }

    /// <summary>Puts a button on every added weapon in an open list, to hide it.</summary>
    [HarmonyPatch(typeof(TMP_Dropdown), nameof(TMP_Dropdown.Show))]
    internal static class ShowListPatch
    {
        private static readonly AccessTools.FieldRef<WeaponSelector, TMP_Dropdown> DropdownOf =
            AccessTools.FieldRefAccess<WeaponSelector, TMP_Dropdown>("dropdown");
        private static readonly AccessTools.FieldRef<WeaponSelector, HardpointSet> SetOf =
            AccessTools.FieldRefAccess<WeaponSelector, HardpointSet>("hardpointSet");
        private static readonly FieldInfo Options = AccessTools.Field(typeof(WeaponSelector), "dropdownOptions");

        private static readonly FieldInfo Item = Options?.FieldType.GetGenericArguments().FirstOrDefault()?.GetField("Item2");
        // DifferentValues and Empty both have a null mount. Only Empty accepts SetValue(null).
        private static readonly FieldInfo OptionKind = Options?.FieldType.GetGenericArguments().FirstOrDefault()?.GetField("Item1");
        internal static bool IsEmpty(object option) => option!=null && OptionKind?.GetValue(option)?.ToString()=="Empty";
        internal static WeaponMount MountOf(object option) => Item?.GetValue(option) as WeaponMount;
        internal static IList Choices(WeaponSelector selector) => Options.GetValue(selector) as IList;
        internal static TMP_Dropdown Dropdown(WeaponSelector selector) => DropdownOf(selector);
        internal static HardpointSet Station(WeaponSelector selector) => SetOf(selector);

        private static bool TryGet(TMP_Dropdown dropdown, out Entry entry, out IList options) => TryGet(dropdown, out entry, out options, out _);

        private static bool TryGet(TMP_Dropdown dropdown, out Entry entry, out IList options, out WeaponSelector selector)
        {
            entry = null;
            options = null;
            selector = dropdown.GetComponentInParent<WeaponSelector>();
            if (selector == null || DropdownOf(selector) != dropdown || SetOf(selector) == null)
                return false;
            entry = Library.Find(SetOf(selector));
            options = Options?.GetValue(selector) as IList;
            return options!=null && options.Count == dropdown.options.Count;
        }

        // Weapons hidden the last time the list was open leave now, except one that is in use.
        private static void Prefix(TMP_Dropdown __instance,out bool __state)
        {
            __state=__instance.IsExpanded;
            // Clicking the scroll bar of an open list "shows" the same list again, and its lines have to keep matching the options.
            if (__instance.IsExpanded || Plugin.ShowHidden.Value || !TryGet(__instance, out Entry entry, out IList options) || entry==null)
                return;
            int selected = __instance.value;
            for (int i = options.Count - 1; i >= 0; i--)
            {
                WeaponMount mount = MountOf(options[i]);
                if (i == __instance.value || mount == null || !entry.addedSet.Contains(mount) || !Hidden.Has(entry, mount))
                    continue;
                options.RemoveAt(i);
                __instance.options.RemoveAt(i);
                if (i < selected)
                    selected--;
            }
            if (selected != __instance.value)
                __instance.SetValueWithoutNotify(selected);
        }

        // Before the list is fitted to the names, which are a bit wider with the button.
        [HarmonyPriority(Priority.High)]
        private static void Postfix(TMP_Dropdown __instance,bool __state)
        {
            if(__state || !TryGet(__instance, out Entry entry, out IList options, out WeaponSelector selector))return;
            Transform list = __instance.transform.Find("Dropdown List");
            if (list == null || options == null || options.Count != __instance.options.Count)
                return;
            if(entry==null && !Plugin.CapacityHints && !Plugin.HideDuplicates)return;
            Neighbours around = entry!=null && Plugin.BlockTouching.Value ? Neighbours.Of(selector) : null;
            var toggles=new Toggle[options.Count];
            var mounts=new WeaponMount[options.Count];
            var addedRows=new bool[options.Count];
            var capacities = Plugin.CapacityHints ? Picker.Capacities(options.Cast<object>().Select(MountOf)) : null;
            foreach (Toggle item in list.GetComponentsInChildren<Toggle>())
            {
                // The game's dropdowns name their items "Item 3: AGM-48".
                string[] name = item.name.Split(' ', ':');
                if (name.Length < 2 || name[0] != "Item" || !int.TryParse(name[1], out int index) ||
                    index<0 || index>=options.Count)continue;
                toggles[index]=item;
                if(!(MountOf(options[index]) is WeaponMount mount))continue;
                mounts[index]=mount;
                bool added = entry != null && entry.addedSet.Contains(mount);
                addedRows[index]=added;
                if(Plugin.CapacityHints)
                {
                    var label=item.GetComponentInChildren<TMP_Text>();
                    capacities.TryGetValue(Picker.Family(mount),out int max);
                    if(label!=null)
                    {
                        if(max>1 && !label.text.Contains("  [max "))label.text+="  [max "+max+"]";
                        var hint=label.GetComponent<HintMount>() ?? label.gameObject.AddComponent<HintMount>();
                        hint.mount=mount;hint.maximum=max;
                    }
                }
                float button = added ? ((RectTransform)item.transform).rect.height + 2 : 0;
                // What is there now stays, even if a preset put two together that touch.
                if (index != __instance.value && around?.InTheWay(mount) is string place)
                    Block(item, place, button,entry.warnOnly);
                if (added)
                    AddButton(item, entry, mount);
            }
            if(Plugin.HideDuplicates && toggles.Length>1 && toggles.All(t=>t))
                FoldRows(toggles,mounts,addedRows,__instance.value);
        }

        // TMP indexes by sibling position. Keep all children and both backing lists intact.
        static void FoldRows(Toggle[] rows,WeaponMount[] mounts,bool[] added,int selected)
        {
            var content=rows[0].transform.parent as RectTransform;
            if(!content || rows.Any(t=>t.transform.parent!=content))return;
            bool[] hide=Picker.Duplicates(mounts,selected,rows.Select(t=>t.interactable).ToArray(),added);
            if(!hide.Any(x=>x))return;
            var visible=new List<Toggle>();
            float removed=0;
            for(int i=rows.Length-1;i>=0;i--)
            {
                var rect=(RectTransform)rows[i].transform;
                if(hide[i])
                {
                    rows[i].gameObject.SetActive(false);
                    removed+=rect.rect.height;
                }
                else
                {
                    rect.anchoredPosition-=new Vector2(0,removed);
                    if(rows[i].interactable)visible.Add(rows[i]);
                }
            }
            content.sizeDelta-=new Vector2(0,removed);
            for(int i=0;i<visible.Count;i++)
            {
                var nav=visible[i].navigation;
                nav.selectOnUp=nav.selectOnLeft=i+1<visible.Count?visible[i+1]:null;
                nav.selectOnDown=nav.selectOnRight=i>0?visible[i-1]:null;
                visible[i].navigation=nav;
            }
        }

        private static void Block(Toggle item, string place, float button,bool warnOnly)
        {
            TMP_Text label = item.GetComponentInChildren<TMP_Text>();
            if (label == null)
                return;
            // The game would paint it red.
            ColorBlock colors = item.colors;
            colors.disabledColor = colors.normalColor;
            colors.fadeDuration = 0;
            item.colors = colors;
            if(!warnOnly)item.interactable = false;
            label.color = new Color(0.36f, 0.18f, 0.31f); // grey, once the menu's green tint is on it
            TextMeshProUGUI reason = new GameObject("Blocked", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            reason.font = label.font;
            reason.fontSize = label.fontSize * 0.75f;
            reason.color = new Color(0.45f, 0.17f, 0.22f);
            reason.alignment = TextAlignmentOptions.MidlineRight;
            reason.raycastTarget = false;
            reason.textWrappingMode = TextWrappingModes.NoWrap;
            reason.text = (warnOnly?"risk: ":"hits ") + place;
            // One step further down than the names, which are measured to set the width of the list.
            GameObject holder = new GameObject("Blocked", typeof(RectTransform));
            RectTransform box = (RectTransform)holder.transform;
            box.SetParent(item.transform, false);
            float width = reason.GetPreferredValues(reason.text).x + 4;
            box.anchorMin = new Vector2(1, 0);
            box.anchorMax = Vector2.one;
            box.pivot = new Vector2(1, 0.5f);
            box.sizeDelta = new Vector2(width, 0);
            box.anchoredPosition = new Vector2(-button - 4, 0);
            reason.rectTransform.SetParent(box, false);
            reason.rectTransform.anchorMin = Vector2.zero;
            reason.rectTransform.anchorMax = Vector2.one;
            reason.rectTransform.sizeDelta = Vector2.zero;
            label.margin = new Vector4(label.margin.x, label.margin.y, Mathf.Max(label.margin.z, button + width + 10), label.margin.w);
        }

        private static void AddButton(Toggle item, Entry entry, WeaponMount mount)
        {
            TMP_Text label = item.GetComponentInChildren<TMP_Text>();
            if (label == null)
                return;
            GameObject button = new GameObject("Hide", typeof(RectTransform), typeof(Image), typeof(Button));
            RectTransform box = (RectTransform)button.transform;
            box.SetParent(item.transform, false);
            box.anchorMin = new Vector2(1, 0);
            box.anchorMax = new Vector2(1, 1);
            box.pivot = new Vector2(1, 0.5f);
            float size = ((RectTransform)item.transform).rect.height;
            box.sizeDelta = new Vector2(size, 0);
            box.anchoredPosition = new Vector2(-2, 0);

            TextMeshProUGUI sign = new GameObject("Sign", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            sign.rectTransform.SetParent(box, false);
            sign.rectTransform.anchorMin = Vector2.zero;
            sign.rectTransform.anchorMax = Vector2.one;
            sign.rectTransform.sizeDelta = Vector2.zero;
            sign.font = label.font;
            sign.fontSize = label.fontSize;
            sign.alignment = TextAlignmentOptions.Center;
            sign.raycastTarget = false;
            sign.textWrappingMode = TextWrappingModes.NoWrap;
            // Long names end before the button.
            label.margin = new Vector4(label.margin.x, label.margin.y, Mathf.Max(label.margin.z, size + 2), label.margin.w);

            button.AddComponent<HideButton>().Set(entry, mount, label, sign, size);
        }
    }

    /// <summary>
    /// Hiding takes two clicks: the first turns the x into a question, which goes away again if the mouse leaves it.
    /// Bringing a weapon back takes one.
    /// </summary>
    internal class HideButton : MonoBehaviour, IPointerExitHandler
    {
        private const string Question = "Hide?";
        /// <summary>A double click is one click by accident, not two on purpose.</summary>
        private const float Pause = 0.4f;

        private Entry entry;
        private WeaponMount mount;
        private TMP_Text label, sign;
        private Color normal;
        private float size, askedAt = -1;

        internal void Set(Entry entry, WeaponMount mount, TMP_Text label, TMP_Text sign, float size)
        {
            this.entry = entry;
            this.mount = mount;
            this.label = label;
            this.sign = sign;
            this.size = size;
            normal = label.color;
            GetComponent<Button>().onClick.AddListener(Click);
            Refresh();
        }

        private void Click()
        {
            if (Hidden.Has(entry, mount))
                Hidden.Set(entry, mount, false);
            else if (askedAt < 0)
            {
                askedAt = Time.unscaledTime;
                Refresh();
                return;
            }
            else if (Time.unscaledTime - askedAt < Pause)
                return;
            else
                Hidden.Set(entry, mount, true);
            askedAt = -1;
            Refresh();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (askedAt < 0)
                return;
            askedAt = -1;
            Refresh();
        }

        private void Refresh()
        {
            bool hidden = Hidden.Has(entry, mount), asking = askedAt >= 0;
            sign.text = asking ? Question : hidden ? "+" : "x";
            sign.color = asking ? Color.white : hidden ? new Color(0.5f, 1, 0.5f) : new Color(1, 0.6f, 0.5f);
            label.color = hidden ? new Color(normal.r, normal.g, normal.b, normal.a * 0.35f) : normal;
            GetComponent<Image>().color = asking ? new Color(0.7f, 0.1f, 0.1f, 1) : new Color(0, 0, 0, 0.35f);
            RectTransform box = (RectTransform)transform;
            box.sizeDelta = new Vector2(asking ? sign.GetPreferredValues(Question).x + size * 0.6f : size, box.sizeDelta.y);
        }
    }
}
