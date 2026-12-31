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

    internal sealed class PanelResizeGrip : MonoBehaviour,IBeginDragHandler,IDragHandler,IEndDragHandler
    {
        internal LoadoutPanel panel;
        public void OnBeginDrag(PointerEventData e){if(panel)panel.BeginResize(e.pressPosition);}
        public void OnDrag(PointerEventData e){if(panel)panel.ResizeTo(e.position);}
        public void OnEndDrag(PointerEventData e){if(panel)panel.FinishResize();}
        void OnDisable(){if(panel)panel.FinishResize();}
    }

    internal sealed partial class LoadoutPanel : MonoBehaviour
    {
        Preview preview;
        PresetBook book;
        Preset undo,recovery,editing;
        TMP_Text saveLabel;
        readonly PresetConfirmation confirmation=new PresetConfirmation();
        bool hiddenView;
        int hiddenCount;
        int[] missing;
        void CancelRecovery()
        {
            if(recovery==null)return;
            recovery=null;missing=null;
            if(recoveryBar)recoveryBar.gameObject.SetActive(false);
            if(listTitle)listTitle.gameObject.SetActive(true);
            if(undoButton)undoButton.gameObject.SetActive(true);
            if(hiddenButton)hiddenButton.gameObject.SetActive(hiddenCount>0);
            if(status)status.text="";
        }
        void Recover(bool leaveEmpty)
        {
            if(recovery!=null)Load(recovery,missing,leaveEmpty);
        }
        int selected;
        int activatedFrame=-1,endedFrame=-1;
        internal bool EditingPreset => input && input.isActiveAndEnabled &&
            (input.isFocused || endedFrame==Time.frameCount || (activatedFrame==Time.frameCount && EventSystem.current &&
                EventSystem.current.currentSelectedGameObject==input.gameObject));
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
            hiddenView=false;
            selected=Math.Max(0,preview.Slots.FindIndex(s=>s && s.GetValue()));
            if(!root)Build(info ? info.font : null);
            root.gameObject.SetActive(true);
            root.SetAsLastSibling();
            try{ArrangeHangar();}
            catch(Exception e){countermeasures=new RectTransform[0];Plugin.WarnOnce("Using original hangar spacing: "+e.Message);}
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
            FinishResize();
            inspecting=null;
            if(rows)rows.ResetRows();
            rows=null;
            CancelRecovery();
            editing=null;
            if(saveLabel)saveLabel.text="Save";
            if(input)input.onFocusSelectAll=true;
            if(root)root.gameObject.SetActive(false);
            if(input && input.isFocused)input.DeactivateInputField();
            confirmation.Clear();
            preview=null;undo=null;hovering=null;lastSelector=null;lastMount=null;
            items.Clear();filtered.Clear();capacities.Clear();
        }
        void OnDestroy(){if(rows)rows.ResetRows();FinishResize();if(root)Destroy(root.gameObject);}
        internal void Cargo(LoadoutSelector menu,bool open)
        {
            if(root && preview?.MenuRoot==menu){CancelRecovery();CancelConfirmation();root.gameObject.SetActive(!open);}
        }
        void LateUpdate()
        {
            if(!root || !root.gameObject.activeSelf || preview==null)return;
            if(!preview.MenuRoot){Close();return;}
            if(canvas && (screen!=new Vector2(Screen.width,Screen.height) ||
                canvasSize!=((RectTransform)canvas.transform).rect.size))
            {
                FinishResize();
                Position();
            }
            MeasureHangar();
            if(!resizing && saveScaleAt>0 && Time.unscaledTime>=saveScaleAt)FinishResize();
            if(confirmation.Expired(Time.unscaledTime))CancelConfirmation();
            if(!ReferenceEquals(hovering,null) && (!hovering || !hovering.IsExpanded))DisplaySelection();
        }
        internal void Changed(WeaponSelector selector)
        {
            if(applying || preview==null || !selector || !selector.gameObject.activeInHierarchy)return;
            int i=preview.Slots.IndexOf(selector);
            if(i<0)return;
            CancelRecovery();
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
            hovering=null;inspecting=null;
            if(capacity)capacity.color=Green;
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
            capacity.color=Green;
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
            CancelConfirmation();
            undoButton.interactable=undo!=null;
            items.Clear();
            var hidden=new List<Preset>();
            foreach(var p in book.For(preview.Id,preview.Unit).OrderBy(p=>p.Legacy).ThenBy(p=>book.Label(p),StringComparer.OrdinalIgnoreCase))
                (book.IsHidden(p)?hidden:items).Add(p);
            hiddenCount=hidden.Count;
            if(hiddenCount==0)hiddenView=false;
            if(hiddenView){items.Clear();items.AddRange(hidden);}
            hiddenButton.gameObject.SetActive(hiddenCount>0);
            hiddenLabel.text=hiddenView?"Back":"Hidden ("+hiddenCount+")";
            Filter(input.text);
        }
        void ToggleHidden()
        {
            if(editing!=null)EndRename();
            hiddenView=!hiddenView;
            input.SetTextWithoutNotify("");
            Refresh();
            Message(hiddenView?"Restore a preset to put it back in the list.":"Select a preset to load it.");
        }
        void Filter(string text)
        {
            CancelRecovery();
            CancelConfirmation();
            if(book==null || !root)return;
            string search=text.Trim();
            filtered.Clear();
            foreach(var p in items)if(book.Label(p).IndexOf(search,StringComparison.OrdinalIgnoreCase)>=0)filtered.Add(p);
            listTitle.text=(hiddenView?"HIDDEN    ":"PRESETS    ")+filtered.Count+" / "+items.Count;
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
        void CancelConfirmation()
        {
            if(confirmation.Target==null)return;
            confirmation.Clear();
            UpdateActions();
            Message("Confirmation cancelled.");
        }
        bool Confirm(string op,Preset p)
        {
            bool accepted=confirmation.Request(p,op,Time.unscaledTime);
            UpdateActions();
            if(!accepted)
            {
                string name=(p.Legacy?p.Source+" / ":"")+book.Label(p);
                Message((op=="delete"?"Confirm to delete ":"Press Save again to replace ")+name+" (5s).",true);
            }
            return accepted;
        }
        void EditPreset(Preset p)
        {
            if(book==null || p==null || hiddenView || !filtered.Contains(p))return;
            CancelConfirmation();CancelRecovery();
            editing=p;
            input.SetTextWithoutNotify(book.Label(p));
            saveLabel.text="Rename";
            input.onFocusSelectAll=false;
            input.Select();
            input.ActivateInputField();
            input.MoveTextEnd(false);
            Message(p.Legacy?"Local name only. × cancels.":"Rename only. × cancels.");
        }
        void EndRename()
        {
            editing=null;
            saveLabel.text="Save";
            input.onFocusSelectAll=true;
            input.SetTextWithoutNotify("");
            Refresh();
        }
        void ClearName()
        {
            if(editing==null){input.text="";return;}
            EndRename();Message("Rename cancelled.");
        }
        void Save()
        {
            if(book==null || preview==null)return;
            CancelRecovery();
            try
            {
                string name=input.text.Trim();
                if(!Preset.ValidName(name)){Message("Enter a name of 1–40 characters.",true);return;}
                if(editing!=null)
                {
                    book.Rename(editing,name);
                    EndRename();Message("Renamed to "+name);
                    return;
                }
                var old=book.Find(preview.Id,name);
                if(old!=null && !Confirm("replace",old))return;
                book.Commit(old,preview.Snapshot(name));
                hiddenView=false;
                input.SetTextWithoutNotify("");
                Refresh();Message("Saved "+name);
            }
            catch(Exception e){Message(e.Message,true);}
        }
        void ChangeVisibility(Preset p)
        {
            if(p==null || !p.Legacy || book==null || !filtered.Contains(p))return;
            if(editing!=null)EndRename();
            CancelRecovery();
            CancelConfirmation();
            try
            {
                bool restore=hiddenView;
                book.SetHidden(p,!restore);
                Refresh();
                Message((restore?"Restored ":"Hidden ")+p.Source+" / "+book.Label(p));
            }
            catch(Exception e){Message(e.Message,true);}
        }
        void DeletePreset(Preset p)
        {
            if(p==null || book==null || !filtered.Contains(p))return;
            if(editing!=null)EndRename();
            CancelRecovery();
            if(!Confirm("delete",p))return;
            try
            {
                book.Delete(p);
                Refresh();
                Message("Deleted "+(p.Legacy?p.Source+" / ":"")+book.Label(p));
            }
            catch(Exception e){Message(e.Message,true);}
        }
        void Load(Preset p,int[] approved=null,bool leaveEmpty=false)
        {
            if(p==null || preview==null || applying || (hiddenView && p!=undo))return;
            if(editing!=null)EndRename();
            CancelRecovery();
            CancelConfirmation();
            try
            {
                applying=true;
                var current=preview.Snapshot("Previous selection");
                string note=preview.Apply(p,approved,leaveEmpty);
                undo=p==undo?null:current;
                undoButton.interactable=undo!=null;
                Message(note=="Loaded "+p.Name?"Loaded "+book.Label(p):note);
            }
            catch(MissingStores gap)
            {
                if(p==undo){Message("Undo unavailable. A previous rack is missing.",true);return;}
                recovery=p;missing=gap.Indices;selected=missing[0];
                string numbers=String.Join(", ",missing.Select(i=>(i+1).ToString()).ToArray());
                if(numbers.Length>20)numbers=String.Join(", ",missing.Take(4).Select(i=>(i+1).ToString()).ToArray())+
                    " +"+(missing.Length-4)+" more";
                listTitle.gameObject.SetActive(false);
                hiddenButton.gameObject.SetActive(false);
                undoButton.gameObject.SetActive(false);
                emptyButton.interactable=gap.CanEmpty;
                recoveryBar.gameObject.SetActive(true);
                Message("Unavailable at "+numbers+"\n"+(gap.CanEmpty?p.Keys[selected]:"One station requires a payload."),true);
                Plugin.WarnOnce("Preset "+preview.Id+" / "+(p.Legacy?p.Source:"Local")+" / "+p.Name+
                    " missing "+String.Join(", ",missing.Select(i=>(i+1)+"="+p.Keys[i]).ToArray()));
            }
            catch(Exception e){Message(e.Message,true);Plugin.WarnOnce("Preset: "+e.Message);}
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