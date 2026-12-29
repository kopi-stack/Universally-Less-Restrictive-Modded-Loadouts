#if !OFFLINE
using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Menu=ULRML.Fit.ShowListPatch;

namespace ULRML
{
    internal sealed class PanelGrip : MonoBehaviour,IDragHandler
    {
        internal LoadoutPanel panel;
        public void OnDrag(PointerEventData e){if(panel)panel.MoveBy(e.delta);}
    }

    internal sealed partial class LoadoutPanel : MonoBehaviour
    {
        Preview preview;
        PresetBook book;
        Preset undo,pending;
        string operation;
        float deadline;
        int selected;
        bool collapsed,applying,card;
        TMP_Dropdown hovering;
        WeaponSelector lastSelector;
        WeaponMount lastMount;
        readonly List<Preset> items=new List<Preset>();
        readonly List<Preset> filtered=new List<Preset>();
        readonly Dictionary<WeaponSelector,Dictionary<string,int>> capacities=new Dictionary<WeaponSelector,Dictionary<string,int>>();
        internal void Bind(LoadoutSelector menu,AircraftDefinition craft,TMP_Text info,bool showCard,PresetBook data,string notice)
        {
            preview=new Preview(menu,craft);
            card=showCard;
            book=data;
            selected=Math.Max(0,preview.Slots.FindIndex(s=>s && s.GetValue()));
            if(!root)Build(info ? info.font : null);
            root.gameObject.SetActive(true);
            root.SetAsLastSibling();
            if(book!=null)
            {
                input.SetTextWithoutNotify("");
                Refresh();
                Message("Select a preset to load it. Type to find or save.");
            }
            else Message(notice??"",true);
            Position();
            DisplaySelection();
        }
        internal void Close()
        {
            if(root)root.gameObject.SetActive(false);
            if(input && input.isFocused)input.DeactivateInputField();
            preview=null;undo=pending=null;hovering=null;lastSelector=null;lastMount=null;
            items.Clear();filtered.Clear();capacities.Clear();
        }
        void OnDestroy(){if(root)Destroy(root.gameObject);}
        internal void Cargo(LoadoutSelector menu,bool open)
        {
            if(root && preview?.MenuRoot==menu)root.gameObject.SetActive(!open);
        }
        void LateUpdate()
        {
            if(!root || !root.gameObject.activeSelf || preview==null)return;
            if(!preview.MenuRoot){Close();return;}
            if(screen!=new Vector2(Screen.width,Screen.height))Position();
            if(pending!=null && Time.unscaledTime>deadline){pending=null;Message("Confirmation expired.");}
            if(!ReferenceEquals(hovering,null) && (!hovering || !hovering.IsExpanded))DisplaySelection();
        }
        internal void Changed(WeaponSelector selector)
        {
            if(applying || !card || preview==null || !selector || !selector.gameObject.activeInHierarchy)return;
            int i=preview.Slots.IndexOf(selector);
            if(i<0)return;
            selected=i;
            capacities.Clear();
            DisplaySelection();
        }
        internal void Hover(WeaponSelector selector,TMP_Text label)
        {
            if(!card || preview==null || !selector || collapsed)return;
            try
            {
                int i=preview.Slots.IndexOf(selector);
                if(i<0)return;
                var dropdown=Menu.Dropdown(selector);
                if(!dropdown || !dropdown.IsExpanded){DisplaySelection();return;}
                var toggle=label.GetComponentInParent<Toggle>();
                int index=-1;
                if(toggle && toggle.name.StartsWith("Item ",StringComparison.Ordinal))
                {
                    int end=toggle.name.IndexOf(':');
                    if(end>5 && !Int32.TryParse(toggle.name.Substring(5,end-5),out index))index=-1;
                }
                var opts=Menu.Choices(selector);
                if(index<0 || index>=opts.Count)
                {
                    string title=label.text;
                    index=dropdown.options.FindIndex(o=>o.text==title);
                    if(index<0 || index>=opts.Count)return;
                }
                if(hovering!=dropdown)capacities.Remove(selector);
                hovering=dropdown;
                Show(i,Menu.MountOf(opts[index]),true);
            }
            catch(Exception ex){ReportCard(ex);}
        }
        void Cycle(int delta)
        {
            if(preview==null || preview.Slots.Count==0)return;
            selected=(selected+delta+preview.Slots.Count)%preview.Slots.Count;
            DisplaySelection();
        }
        void DisplaySelection()
        {
            hovering=null;
            if(!card || collapsed || preview==null || !root)return;
            try
            {
                if(preview.Slots.Count==0)
                {
                    station.text="PAYLOAD";title.text="No stations";capacity.text="";
                    Body("This aircraft has no selectable payloads.");return;
                }
                Show(selected,preview.Slots[selected].GetValue(),false);
            }
            catch(Exception ex){ReportCard(ex);}
        }
        void ReportCard(Exception ex)
        {
            if(title){title.text="Payload unavailable";capacity.text="";Body("Reopen this aircraft to refresh its stations.");}
            Plugin.Log.LogWarning("Payload card: "+ex.Message);
        }
        void Show(int i,WeaponMount mount,bool hover)
        {
            var selector=preview.Slots[i];
            string heading=(hover?"PREVIEW":"EQUIPPED")+"   /   "+(i+1)+"   "+Menu.Station(selector).name;
            if(lastSelector==selector && lastMount==mount && station.text==heading && capacities.ContainsKey(selector))return;
            station.text=heading;
            title.text=mount ? Picker.Name(mount) : "Empty station";
            Body(Picker.Describe(mount));
            if(!capacities.TryGetValue(selector,out var table))
            {
                table=Picker.Capacities(Menu.Choices(selector).Cast<object>().Select(Menu.MountOf));
                capacities.Add(selector,table);
            }
            int count=Picker.Count(mount),max=0;
            if(mount)table.TryGetValue(Picker.Family(mount),out max);
            capacity.text=mount?"Qty "+count+"    /    Max "+Math.Max(count,max)+" per mount":"No payload selected";
            lastSelector=selector;lastMount=mount;
        }
        void Refresh()
        {
            pending=null;
            undoButton.interactable=undo!=null;
            items.Clear();
            items.AddRange(book.For(preview.Id,preview.Unit).OrderBy(p=>p.Legacy).ThenBy(p=>p.Name,StringComparer.OrdinalIgnoreCase));
            Filter(input.text);
        }
        void Filter(string text)
        {
            pending=null;
            if(book==null || !root)return;
            string search=text.Trim();
            filtered.Clear();
            foreach(var p in items)if(p.Name.IndexOf(search,StringComparison.OrdinalIgnoreCase)>=0)filtered.Add(p);
            listTitle.text="PRESETS    "+filtered.Count+" / "+items.Count;
            empty.text=items.Count==0?"No saves for this aircraft":"No matches";
            empty.gameObject.SetActive(filtered.Count==0);
            list.content.sizeDelta=new Vector2(list.content.sizeDelta.x,Math.Max(1,filtered.Count*RowHeight));
            topRow=-1;
            list.StopMovement();
            list.content.anchoredPosition=Vector2.zero;
            PlaceBar(list,listThumb);
            DrawRows();
        }
        void Message(string note,bool warn=false)
        {
            status.text=note;
            status.color=warn ? Amber : Dim;
        }
        bool Confirm(string op,Preset p)
        {
            if(pending==p && operation==op && Time.unscaledTime<=deadline){pending=null;return true;}
            pending=p;operation=op;deadline=Time.unscaledTime+5;
            Message("Press again to "+op+" "+p.Name+".",true);
            return false;
        }
        void Save()
        {
            if(book==null || preview==null)return;
            try
            {
                string name=input.text.Trim();
                if(!Preset.ValidName(name)){Message("Enter a name of 1–40 characters.",true);return;}
                var old=book.Find(preview.Id,name);
                if(old!=null && !Confirm("replace",old))return;
                book.Commit(old,preview.Snapshot(name));
                input.SetTextWithoutNotify("");
                Refresh();Message("Saved "+name);
            }
            catch(Exception e){Message(e.Message,true);}
        }
        void Remove(Preset p)
        {
            if(p==null || p.Legacy || !Confirm("delete",p))return;
            try{book.Commit(p,null);Refresh();Message("Deleted "+p.Name);}
            catch(Exception e){Message(e.Message,true);}
        }
        void Load(Preset p)
        {
            if(p==null || preview==null || applying)return;
            pending=null;
            try
            {
                applying=true;
                var current=preview.Snapshot("Previous selection");
                string note=preview.Apply(p);
                undo=p==undo?null:current;
                undoButton.interactable=undo!=null;
                Message(note);
            }
            catch(Exception e){Message(e.Message,true);Plugin.Log.LogWarning("Preset: "+e.Message);}
            finally
            {
                applying=false;
                capacities.Clear();
                DisplaySelection();
            }
        }
    }
}
#endif