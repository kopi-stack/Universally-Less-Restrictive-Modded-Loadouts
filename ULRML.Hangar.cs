#if !OFFLINE
using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace ULRML
{
    // Runs after the native layout group. The same WeaponSelectors retain their
    // parent, listeners, order, symmetry, visibility and dropdown data.
    internal sealed class StationRows : MonoBehaviour, ILayoutController
    {
        sealed class Slot
        {
            internal RectTransform rect;
            internal Vector2 size,position;
            internal void Restore()
            {
                if(!rect)return;
                rect.sizeDelta=size;
                rect.anchoredPosition=position;
            }
        }
        RectTransform container,canvas;
        RectTransform[] sliders;
        readonly List<Slot> all=new List<Slot>(),shown=new List<Slot>();
        readonly Vector3[] corners=new Vector3[4];
        bool arranged;

        internal void Attach(Preview preview,RectTransform surface,RectTransform[] controls)
        {
            ResetRows();
            canvas=surface;sliders=controls;
            container=(RectTransform)transform;
            foreach(var selector in preview.Slots)
            {
                if(!selector || selector.transform.parent!=container){all.Clear();return;}
                all.Add(new Slot{rect=(RectTransform)selector.transform});
            }
            LayoutRebuilder.MarkLayoutForRebuild(container);
        }
        void Restore()
        {
            if(!arranged)return;
            arranged=false;
            foreach(var slot in shown)slot.Restore();
        }
        internal void ResetRows()
        {
            Restore();
            all.Clear();shown.Clear();sliders=null;
            if(container)LayoutRebuilder.MarkLayoutForRebuild(container);
        }
        void OnDisable(){Restore();}
        public void SetLayoutHorizontal()
        {
            // HorizontalLayoutGroup has just assigned native widths again.
            if(!arranged)return;
            var group=GetComponent<HorizontalLayoutGroup>();
            if(!group || !group.isActiveAndEnabled){Restore();return;}
            foreach(var slot in shown)
            {
                var r=slot.rect;
                if(!r)continue;
                r.anchoredPosition=new Vector2(r.anchoredPosition.x,slot.position.y);
                if(!group.childControlWidth)r.sizeDelta=new Vector2(slot.size.x,r.sizeDelta.y);
            }
            arranged=false;
        }
        public void SetLayoutVertical()
        {
            if(!canvas || all.Count==0 || arranged)return;
            try
            {
                shown.Clear();
                float left=float.MaxValue,right=float.MinValue,low=float.MaxValue,high=float.MinValue;
                foreach(var item in all)
                {
                    var r=item.rect;
                    if(!r || !r.gameObject.activeInHierarchy || r.parent!=container)continue;
                    item.position=r.anchoredPosition;item.size=r.sizeDelta;
                    shown.Add(item);
                    var p=r.localPosition;
                    left=Mathf.Min(left,p.x+r.rect.xMin);
                    right=Mathf.Max(right,p.x+r.rect.xMax);
                    low=Mathf.Min(low,p.y+r.rect.yMin);
                    high=Mathf.Max(high,p.y+r.rect.yMax);
                }
                if(shown.Count<4)return;
                left=Mathf.Max(left,container.rect.xMin);
                right=Mathf.Min(right,container.rect.xMax);
                float span=right-left,h=high-low;
                int cols=HangarLayout.Columns(shown.Count,span);
                if(cols==shown.Count || h<12 || h>canvas.rect.height*.22f)return;
                const float gap=5;
                float width=(span+gap)/cols-gap;
                if(width<60)return;
                canvas.GetWorldCorners(corners);
                float bottom=container.InverseTransformPoint(corners[0]).y;
                float top=container.InverseTransformPoint(corners[2]).y;
                var mask=container.GetComponentInParent<RectMask2D>();
                if(mask && mask.isActiveAndEnabled)
                {
                    mask.rectTransform.GetWorldCorners(corners);
                    bottom=Mathf.Max(bottom,container.InverseTransformPoint(corners[0]).y);
                    top=Mathf.Min(top,container.InverseTransformPoint(corners[2]).y);
                }
                if(top-bottom<2*h+gap)return;
                float start=top-high>low-bottom ? high+h+gap : high;
                start=Mathf.Clamp(start,bottom+2*h+gap,top);
                // Countermeasure controls can extend into the space above the stock strip.
                foreach(var slider in sliders)
                {
                    if(!slider || !slider.gameObject.activeInHierarchy)continue;
                    slider.GetWorldCorners(corners);
                    var a=container.InverseTransformPoint(corners[0]);
                    var b=container.InverseTransformPoint(corners[2]);
                    if(b.y<=start-2*h-gap || a.y>=start || b.x<=left || a.x>=right)continue;
                    if(a.x-left>right-b.x)right=a.x-gap;
                    else left=b.x+gap;
                }
                width=(right-left+gap)/cols-gap;
                if(width<60)return;
                arranged=true;
                for(int i=0;i<shown.Count;i++)
                {
                    var r=shown[i].rect;
                    r.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,width);
                    var p=r.localPosition;
                    p.x=left+HangarLayout.Left(i,shown.Count,cols,width,gap)-r.rect.xMin;
                    p.y=start-(i/cols)*(h+gap)-r.rect.yMax;
                    r.localPosition=p;
                }
            }
            catch(Exception e)
            {
                Restore();all.Clear();
                Plugin.WarnOnce("Using native station layout: "+e.Message);
            }
        }
    }

    internal sealed class PresetHover : MonoBehaviour,IPointerEnterHandler,IPointerExitHandler
    {
        internal Action<bool> change;
        public void OnPointerEnter(PointerEventData e){change(true);}
        public void OnPointerExit(PointerEventData e){change(false);}
        void OnDisable(){change?.Invoke(false);}
    }

    internal sealed partial class LoadoutPanel
    {
        StationRows rows;
        RectTransform[] countermeasures;
        readonly Vector3[] windowCorners=new Vector3[4];
        float nextMeasure,lower,upper;
        int sliderMask;
        bool compact;
        Button presetToggle;
        TMP_Text presetCaption;
        Preset inspecting;

        void ArrangeHangar()
        {
            lower=upper=nextMeasure=0;
            // Only inspect the menu on binding. No CNO assembly dependency or writes to sliders.
            countermeasures=GetComponentsInChildren<RectTransform>(true).Where(t=>
                t.name=="CnoEvil_FlareSelector" || t.name=="CnoEvil_ChaffSelector" ||
                t.name=="CnoEvil_DecoySelector").ToArray();
            if(!Plugin.TwoRows || preview.Slots.Count<4 || !preview.Slots[0] ||
                preview.MenuRoot.GetComponent("PylonMenu"))return;
            var parent=preview.Slots[0].transform.parent as RectTransform;
            if(!parent)return;
            rows=parent.GetComponent<StationRows>()??parent.gameObject.AddComponent<StationRows>();
            rows.Attach(preview,(RectTransform)canvas.transform,countermeasures);
        }

        void MeasureHangar()
        {
            if(!canvas || Time.unscaledTime<nextMeasure || resizing || countermeasures==null)return;
            nextMeasure=Time.unscaledTime+.3f;
            float bottom=0,top=0;
            var surface=(RectTransform)canvas.transform;
            foreach(var selector in preview.Slots)
                if(selector)Reserve((RectTransform)selector.transform);
            int mask=0;
            for(int i=0;i<countermeasures.Length;i++)
            {
                var t=countermeasures[i];
                if(!t || !t.gameObject.activeInHierarchy)continue;
                mask|=1<<i;
                Reserve(t);
            }
            if(mask!=sliderMask && rows)LayoutRebuilder.MarkLayoutForRebuild((RectTransform)rows.transform);
            sliderMask=mask;
            if(Mathf.Abs(bottom-lower)<.5f && Mathf.Abs(top-upper)<.5f)return;
            lower=bottom;upper=top;
            Position();

            void Reserve(RectTransform t)
            {
                if(!t.gameObject.activeInHierarchy)return;
                t.GetWorldCorners(windowCorners);
                var a=surface.InverseTransformPoint(windowCorners[0]);
                var b=surface.InverseTransformPoint(windowCorners[2]);
                var area=surface.rect;
                float right=area.xMax-14+offset.x;
                if(b.x<right-W*preferred/100f-8 || a.x>right+8 || b.y<=area.yMin || a.y>=area.yMax)return;
                if((a.y+b.y)*.5f<area.center.y)bottom=Mathf.Max(bottom,b.y-area.yMin+4);
                else top=Mathf.Max(top,area.yMax-a.y+4);
            }
        }

        void TogglePresetWindow()
        {
            if(!card || book==null)return;
            if(input && input.isFocused)input.DeactivateInputField();
            CancelConfirmation();CancelRecovery();
            compact=!compact;
            collapsed=false;
            inspecting=null;
            Position();DisplaySelection();
        }

        void InspectPreset(Preset p,bool enter)
        {
            if(!enter)
            {
                if(inspecting!=null && inspecting==p){inspecting=null;DisplaySelection();}
                return;
            }
            if(!card || collapsed || compact || preview==null || p==null || recovery!=null || applying || EditingPreset)return;
            try
            {
                var lines=new List<string>();
                int missingCount=0;
                for(int i=0;i<p.Keys.Length;i++)
                {
                    string key=p.Keys[i];
                    if(String.IsNullOrEmpty(key))continue;
                    var selector=i<preview.Slots.Count?preview.Slots[i]:null;
                    WeaponMount match=null;
                    if(selector && preview.Resolve(i,key,out match,out _)!=1)match=null;
                    if(!match)missingCount++;
                    lines.Add((i+1)+"   "+(match?Picker.Name(match)+" x "+Picker.Count(match):"Unavailable / "+key));
                }
                inspecting=p;
                station.text="PRESET   /   "+(p.Legacy?p.Source:"Local");
                title.text=book.Label(p);
                capacity.text=Mathf.RoundToInt(p.Fuel*100)+"% fuel    /    "+(lines.Count-missingCount)+" ready    /    "+missingCount+" unavailable";
                capacity.color=missingCount>0?Amber:Green;
                Body(lines.Count==0?"Empty loadout":String.Join("\n",lines));
            }
            catch(Exception ex){Plugin.WarnOnce("Preset summary unavailable: "+ex.Message);}
        }
    }
}
#endif
