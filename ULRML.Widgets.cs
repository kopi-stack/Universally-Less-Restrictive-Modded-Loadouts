#if !OFFLINE
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Events;
using UnityEngine.EventSystems;

namespace ULRML
{
    internal sealed partial class LoadoutPanel
    {
        const int W=PanelSizing.Width, RowHeight=36, Visible=5;
        static readonly Color Panel=new Color(.05f,.07f,.08f,.94f),Field=new Color(.11f,.13f,.15f),
            Row=new Color(.14f,.17f,.19f),Alt=new Color(.12f,.145f,.165f),Box=new Color(.24f,.31f,.34f),
            Green=new Color(.30f,.62f,.40f),Red=new Color(.62f,.22f,.20f),Amber=new Color(.85f,.55f,.24f),
            Ink=new Color(.90f,.93f,.92f),Dim=new Color(.60f,.66f,.66f);
        RectTransform root,details,controls,listThumb,bodyThumb;
        Canvas canvas;
        TMP_FontAsset font;
        TMP_Text station,title,capacity,body,status,listTitle,empty,fold;
        ScrollRect list,description;
        TMP_InputField input;
        Button undoButton,emptyButton,hiddenButton;
        RectTransform recoveryBar;
        TMP_Text hiddenLabel;
        Vector2 offset,desired,screen,canvasSize,dragOrigin;
        RectTransform grip;
        TMP_Text scaleText;
        Button smaller,larger;
        int preferred;
        bool resizing;
        float actualScale,dragScale,dragHeight,dragTop,dragRight,saveScaleAt;
        sealed class CellRow
        {
            internal RectTransform rect;
            internal TMP_Text name,meta,deleteLabel,visibilityLabel;
            internal Button delete,visibility,load,edit;
            internal Preset preset;
        }
        readonly CellRow[] pool=new CellRow[Visible+1];
        int topRow=-1;

        RectTransform Rect(Transform parent,string id,float x,float y,float w,float h)
        {
            var obj=new GameObject(id,typeof(RectTransform));
            obj.layer=parent.gameObject.layer;
            var rt=(RectTransform)obj.transform;
            rt.SetParent(parent,false);
            rt.anchorMin=rt.anchorMax=rt.pivot=new Vector2(0,1);
            rt.anchoredPosition=new Vector2(x,-y);
            rt.sizeDelta=new Vector2(w,h);
            return rt;
        }
        Image Fill(RectTransform rt,Color c)
        {
            var img=rt.gameObject.AddComponent<Image>();img.color=c;return img;
        }
        TMP_Text Text(RectTransform parent,string value,float x,float y,float w,float h,float size,Color colour,
            TextAlignmentOptions align=TextAlignmentOptions.MidlineLeft,bool wrap=false)
        {
            var label=Rect(parent,"Text",x,y,w,h).gameObject.AddComponent<TextMeshProUGUI>();
            if(font)label.font=font;
            label.raycastTarget=false;label.richText=false;
            label.fontSize=size;label.color=colour;label.alignment=align;
            label.textWrappingMode=wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            label.overflowMode=TextOverflowModes.Ellipsis;
            label.text=value;
            return label;
        }
        Button ButtonAt(RectTransform parent,string caption,float x,float y,float w,float h,Color colour,UnityAction run)
        {
            var rt=Rect(parent,"Action "+caption,x,y,w,h);
            var img=Fill(rt,colour);
            var b=rt.gameObject.AddComponent<Button>();b.targetGraphic=img;
            var colors=b.colors;colors.highlightedColor=new Color(1.3f,1.3f,1.3f);
            colors.colorMultiplier=1.1f;colors.disabledColor=new Color(.6f,.6f,.6f,.6f);b.colors=colors;
            b.navigation=new Navigation{mode=Navigation.Mode.None};
            b.onClick.AddListener(run);
            if(caption!="")Text(rt,caption,0,0,w,h,15,Ink,TextAlignmentOptions.Midline);
            return b;
        }
        ScrollRect Scroller(RectTransform parent,string name,float x,float y,float w,float h)
        {
            var area=Rect(parent,name,x,y,w,h);
            Fill(area,Field);
            var view=Rect(area,"Viewport",0,0,w,h);
            view.gameObject.AddComponent<RectMask2D>();
            var scroll=area.gameObject.AddComponent<ScrollRect>();
            scroll.viewport=view;
            scroll.content=Rect(view,"Content",0,0,w,1);
            scroll.horizontal=false;scroll.vertical=true;
            scroll.scrollSensitivity=30;scroll.movementType=ScrollRect.MovementType.Clamped;
            return scroll;
        }
        RectTransform Indicator(ScrollRect scroll)
        {
            var bar=Rect(scroll.viewport,"Position",scroll.viewport.sizeDelta.x-3,0,3,1);
            Fill(bar,Green).raycastTarget=false;
            scroll.onValueChanged.AddListener(_=>PlaceBar(scroll,bar));
            return bar;
        }
        void PlaceBar(ScrollRect scroll,RectTransform bar)
        {
            float view=scroll.viewport.sizeDelta.y,total=scroll.content.sizeDelta.y;
            bar.gameObject.SetActive(total>view);
            if(total<=view)return;
            float height=Mathf.Max(10,view*view/total);
            bar.sizeDelta=new Vector2(3,height);
            bar.anchoredPosition=new Vector2(bar.anchoredPosition.x,
                -(view-height)*Mathf.Clamp01(scroll.content.anchoredPosition.y/(total-view)));
        }
        void Build(TMP_FontAsset face)
        {
            font=face;
            preferred=PanelSizing.Limit(Plugin.PanelPercent.Value);
            canvas=GetComponentInParent<Canvas>().rootCanvas;
            root=Rect(transform,"ULRML • Loadout",0,0,W,472);
            root.gameObject.SetActive(false);
            Fill(root,Panel);
            root.pivot=root.anchorMin=root.anchorMax=new Vector2(1,.5f);
            var bar=Rect(root,"Drag",0,0,W,32);
            Fill(bar,Row);
            bar.gameObject.AddComponent<PanelGrip>().panel=this;
            Fill(Rect(bar,"Accent",0,0,4,32),Green).raycastTarget=false;
            Text(bar,"LOADOUT",10,0,84,32,16,Ink);
            presetToggle=ButtonAt(bar,"Presets",92,3,77,26,Box,TogglePresetWindow);
            presetCaption=presetToggle.GetComponentInChildren<TMP_Text>(true);
            presetCaption.fontSize=13;
            smaller=ButtonAt(bar,"-",174,3,30,26,Box,()=>StepSize(-10));
            var reset=ButtonAt(bar,"100%",207,3,59,26,Box,()=>SetSize(PanelSizing.Default));
            scaleText=reset.GetComponentInChildren<TMP_Text>(true);
            scaleText.fontSize=14;
            larger=ButtonAt(bar,"+",269,3,30,26,Box,()=>StepSize(10));
            var toggle=ButtonAt(bar,"^",W-42,3,38,26,Box,()=>{
                CancelRecovery();CancelConfirmation();collapsed=!collapsed;Position();DisplaySelection();
            });
            fold=toggle.GetComponentInChildren<TMP_Text>(true);
            details=Rect(root,"Payload",10,38,W-20,139);
            station=Text(details,"",0,0,259,24,13,Dim);
            ButtonAt(details,"<",264,0,31,24,Box,()=>Cycle(-1));
            ButtonAt(details,">",299,0,31,24,Box,()=>Cycle(1));
            title=Text(details,"",0,24,330,26,19,Ink);
            capacity=Text(details,"",0,50,330,21,15,Green);
            description=Scroller(details,"Description",0,75,330,64);
            bodyThumb=Indicator(description);
            body=Text(description.content,"",6,3,316,58,14,Ink,TextAlignmentOptions.TopLeft,true);
            controls=Rect(root,"Presets",10,183,330,242);
            listTitle=Text(controls,"PRESETS",0,0,140,26,15,Ink);
            hiddenButton=ButtonAt(controls,"Hidden",144,0,106,25,Box,ToggleHidden);
            hiddenLabel=hiddenButton.GetComponentInChildren<TMP_Text>(true);
            hiddenButton.gameObject.SetActive(false);
            recoveryBar=Rect(controls,"Unavailable stations",0,0,330,26);
            emptyButton=ButtonAt(recoveryBar,"Leave empty",0,0,119,25,Green,()=>Recover(true));
            ButtonAt(recoveryBar,"Keep current",123,0,125,25,Box,()=>Recover(false));
            ButtonAt(recoveryBar,"Cancel",252,0,78,25,Box,CancelRecovery);
            recoveryBar.gameObject.SetActive(false);
            undoButton=ButtonAt(controls,"Undo",255,0,75,25,Box,()=>Load(undo));
            var field=Rect(controls,"Name",0,30,215,28);
            var bg=Fill(field,Field);
            // The TMP caret is a sibling of the text. Give both the same inset and line metrics.
            var view=Rect(field,"Editor",6,3,203,22);
            view.gameObject.AddComponent<RectMask2D>();
            var hint=Text(view,"Name / filter",0,0,203,22,15,Dim,TextAlignmentOptions.Left);
            var value=Text(view,"",0,0,203,22,15,Ink,TextAlignmentOptions.Left);
            foreach(var line in new[]{hint,value})
            {
                var rt=line.rectTransform;
                rt.anchorMin=Vector2.zero;rt.anchorMax=Vector2.one;
                rt.pivot=new Vector2(0,.5f);
                rt.offsetMin=rt.offsetMax=Vector2.zero;
                line.enableAutoSizing=false;
                line.margin=new Vector4(2,0,2,0);
            }
            value.overflowMode=TextOverflowModes.Overflow;
            input=field.gameObject.AddComponent<TMP_InputField>();
            input.targetGraphic=bg;input.textViewport=view;input.textComponent=value;input.placeholder=hint;
            input.lineType=TMP_InputField.LineType.SingleLine;input.characterLimit=40;input.richText=false;
            input.pointSize=15;input.caretWidth=1;input.customCaretColor=true;input.caretColor=Ink;
            input.selectionColor=new Color(.30f,.62f,.40f,.45f);
            input.onSelect.AddListener(_=>activatedFrame=Time.frameCount);
            input.onEndEdit.AddListener(_=>{activatedFrame=-1;endedFrame=Time.frameCount;});
            input.onValueChanged.AddListener(valueText=>{if(editing==null)Filter(valueText);});
            ButtonAt(controls,"×",219,30,31,28,Box,ClearName);
            saveLabel=ButtonAt(controls,"Save",255,30,75,28,Green,Save).GetComponentInChildren<TMP_Text>(true);
            saveLabel.fontSize=14;
            list=Scroller(controls,"Saved loadouts",0,64,330,Visible*RowHeight);
            listThumb=Indicator(list);
            empty=Text(list.viewport,"",0,4,330,30,14,Dim,TextAlignmentOptions.Midline);
            for(int i=0;i<pool.Length;i++)
            {
                var row=pool[i]=new CellRow();
                row.rect=Rect(list.content,"Preset",0,i*RowHeight,330,RowHeight-2);
                row.load=ButtonAt(row.rect,"",0,0,254,RowHeight-2,i%2==0?Row:Alt,()=>Load(row.preset));
                row.load.gameObject.AddComponent<PresetHover>().change=enter=>InspectPreset(row.preset,enter);
                row.name=Text((RectTransform)row.load.transform,"",7,0,174,19,15,Ink);
                row.meta=Text((RectTransform)row.load.transform,"",7,18,174,15,12,Dim);
                row.edit=ButtonAt(row.rect,"Edit",140,2,46,30,Box,()=>EditPreset(row.preset));
                row.edit.GetComponentInChildren<TMP_Text>(true).fontSize=13;
                row.visibility=ButtonAt(row.rect,"Hide",190,2,64,30,Box,()=>ChangeVisibility(row.preset));
                row.visibilityLabel=row.visibility.GetComponentInChildren<TMP_Text>(true);
                row.visibilityLabel.fontSize=13;
                row.delete=ButtonAt(row.rect,"Delete",258,2,68,30,Red,()=>DeletePreset(row.preset));
                row.deleteLabel=row.delete.GetComponentInChildren<TMP_Text>(true);
                row.deleteLabel.fontSize=14;
            }
            list.onValueChanged.AddListener(_=>DrawRows());
            status=Text(root,"",35,430,305,36,13,Dim,TextAlignmentOptions.MidlineLeft,true);
            grip=Rect(root,"Resize",4,0,26,26);
            Fill(grip,Box);
            Text(grip,"//",0,0,26,26,15,Ink,TextAlignmentOptions.Midline);
            grip.gameObject.AddComponent<PanelResizeGrip>().panel=this;
        }
        void UpdateActions()
        {
            foreach(var row in pool)
            {
                if(row==null || row.preset==null)continue;
                bool armed=confirmation.Target==row.preset && confirmation.Operation=="delete";
                row.deleteLabel.text=armed?"Confirm":"Delete";
                row.delete.image.color=armed?new Color(.76f,.19f,.13f):Red;
            }
        }
        void DrawRows()
        {
            int first=Math.Max(0,Mathf.FloorToInt(list.content.anchoredPosition.y/RowHeight));
            if(topRow==first)return;
            if(confirmation.Operation=="delete")CancelConfirmation();
            if(inspecting!=null)InspectPreset(inspecting,false);
            topRow=first;
            for(int i=0;i<pool.Length;i++)
            {
                var row=pool[i];
                int n=first+i;
                Preset entry=n<filtered.Count?filtered[n]:null;
                row.rect.gameObject.SetActive(entry!=null);
                row.rect.anchoredPosition=new Vector2(0,-n*RowHeight);
                row.preset=entry;
                if(entry==null)continue;
                row.load.interactable=!hiddenView;
                float width=entry.Legacy && !hiddenView?136:186;
                row.edit.gameObject.SetActive(!hiddenView);
                ((RectTransform)row.edit.transform).anchoredPosition=new Vector2(width+4,-2);
                row.meta.rectTransform.sizeDelta=new Vector2(width-12,15);
                ((RectTransform)row.load.transform).sizeDelta=new Vector2(width,RowHeight-2);
                row.name.rectTransform.sizeDelta=new Vector2(width-12,19);
                row.name.text=book.Label(entry);
                string fuel=Mathf.RoundToInt(entry.Fuel*100)+"%";
                row.meta.text=(entry.Legacy?entry.Source:"Local")+"   /   "+fuel;
                row.visibility.gameObject.SetActive(entry.Legacy);
                row.visibilityLabel.text=hiddenView?"Restore":"Hide";
                row.visibility.image.color=hiddenView?Green:Box;
            }
            UpdateActions();
        }
        void Body(string value)
        {
            body.text=value;
            float height=Mathf.Max(58,body.GetPreferredValues(value,316,Mathf.Infinity).y+2);
            body.rectTransform.sizeDelta=new Vector2(316,height);
            description.content.sizeDelta=new Vector2(330,height+6);
            description.StopMovement();description.content.anchoredPosition=Vector2.zero;
            PlaceBar(description,bodyThumb);
        }
        internal void MoveBy(Vector2 delta)
        {
            desired=offset+delta/Mathf.Max(.01f,canvas.scaleFactor);
            Position();
        }
        void StepSize(int step)
        {
            int current=Mathf.RoundToInt(actualScale*100);
            SetSize(step<0?current+step:preferred+step);
        }
        void SetSize(int percent)
        {
            percent=PanelSizing.Limit(percent);
            if(preferred==percent)return;
            CancelConfirmation();
            preferred=percent;
            saveScaleAt=Time.unscaledTime+.5f;
            Position();
        }
        internal void BeginResize(Vector2 pointer)
        {
            if(collapsed || !root || !canvas)return;
            CancelConfirmation();
            dragOrigin=pointer;
            dragScale=actualScale;
            dragHeight=root.sizeDelta.y;
            dragTop=offset.y+dragHeight*actualScale/2;
            dragRight=offset.x;
            resizing=true;
        }
        internal void ResizeTo(Vector2 pointer)
        {
            if(!resizing || !canvas)return;
            var delta=(pointer-dragOrigin)/Mathf.Max(.01f,canvas.scaleFactor);
            SetSize(PanelSizing.Drag(dragScale,-delta.x,-delta.y,dragHeight));
        }
        internal void FinishResize()
        {
            resizing=false;
            if(saveScaleAt<=0)return;
            saveScaleAt=0;
            try{Plugin.PanelPercent.Value=preferred;}
            catch(Exception ex){Plugin.WarnOnce("Unable to save panel size: "+ex.Message);}
        }
        void Position()
        {
            screen=new Vector2(Screen.width,Screen.height);
            bool saves=book!=null && !collapsed && (!card || !compact);
            presetToggle.gameObject.SetActive(card && book!=null);
            presetCaption.text=saves?"Presets -":"Presets +";
            if(!card && book==null){root.gameObject.SetActive(false);return;}
            details.gameObject.SetActive(card && !collapsed);
            controls.gameObject.SetActive(saves);
            fold.text=collapsed?"v":"^";
            float y=38+(card && !collapsed?145:0);
            controls.anchoredPosition=new Vector2(10,-y);
            if(saves)y+=249;
            status.gameObject.SetActive(!collapsed && (saves || (book==null && !string.IsNullOrEmpty(status.text))));
            status.rectTransform.anchoredPosition=new Vector2(35,-y);
            float h=collapsed?32:y+(status.gameObject.activeSelf?42:32);
            grip.gameObject.SetActive(!collapsed);
            grip.anchoredPosition=new Vector2(4,30-h);
            root.sizeDelta=new Vector2(W,h);
            var area=((RectTransform)canvas.transform).rect;
            canvasSize=area.size;
            if(area.width<=0 || area.height<=0)return;
            var fit=HangarLayout.Dock(area.width,area.height,h,preferred,desired.x,desired.y,lower,upper);
            if(resizing)
                fit=HangarLayout.Dock(area.width,area.height,h,preferred,dragRight,dragTop-h*fit.Scale/2,lower,upper);
            actualScale=fit.Scale;
            root.localScale=Vector3.one*actualScale;
            offset=new Vector2(fit.X,fit.Y);
            if(resizing)desired=offset;
            int shown=Mathf.RoundToInt(actualScale*100);
            scaleText.text=shown+"%";
            smaller.interactable=shown>PanelSizing.Minimum;
            larger.interactable=preferred<PanelSizing.Maximum && actualScale+.001f>=preferred/100f;
            // The aircraft menu can be inset. Anchor to the actual canvas edge.
            var canvasRect=(RectTransform)canvas.transform;
            var edgePoint=canvasRect.TransformPoint(new Vector3(area.xMax-14+offset.x,area.center.y+offset.y,0));
            var local=root.parent.InverseTransformPoint(edgePoint);
            root.localPosition=new Vector3(local.x,local.y,0);
        }
    }
}
#endif