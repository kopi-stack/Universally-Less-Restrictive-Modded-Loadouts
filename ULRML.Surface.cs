#if !OFFLINE
using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;

namespace ULRML
{
    internal sealed class PointerHint : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        internal Action Enter, Exit;
        public void OnPointerEnter(PointerEventData e){ if(Enter!=null)Enter(); }
        public void OnPointerExit(PointerEventData e){ if(Exit!=null)Exit(); }
    }
    internal sealed class Surface
    {
        internal static readonly Color Ink=new Color32(12,23,33,249), Plate=new Color32(29,46,60,255),
            Pick=new Color32(22,87,95,255), White=new Color32(235,242,246,255),
            Grey=new Color32(167,190,203,255), Aqua=new Color32(104,231,215,255), Gold=new Color32(255,199,102,255);
        internal RectTransform Root;
        readonly TMP_FontAsset face;
        internal Surface(string name,TMP_FontAsset font,int order)
        {
            face=font;
            var canvasObject=new GameObject(name,typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
            try
            {
                var c=canvasObject.GetComponent<Canvas>();
                c.renderMode=RenderMode.ScreenSpaceOverlay;
                c.sortingOrder=order;
                var scale=canvasObject.GetComponent<CanvasScaler>();
                scale.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scale.referenceResolution=new Vector2(1600,900);
                scale.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
                Root=Box(c.transform,"Safe frame",0,0,1600,900);
                Root.anchorMin=Root.anchorMax=Root.pivot=new Vector2(.5f,.5f);
                Root.anchoredPosition=Vector2.zero;
            }
            catch{ UnityEngine.Object.Destroy(canvasObject);throw; }
        }
        internal void Dispose()
        {
            if(!Root)return;
            var g=Root.parent.gameObject;
            g.SetActive(false);
            UnityEngine.Object.Destroy(g);
        }
        internal static RectTransform Box(Transform parent,string name,float x,float y,float width,float height)
        {
            var r=(RectTransform)new GameObject(name,typeof(RectTransform)).transform;
            r.SetParent(parent,false);
            r.anchorMin=r.anchorMax=r.pivot=new Vector2(0,1);
            r.anchoredPosition=new Vector2(x,-y);
            r.sizeDelta=new Vector2(width,height);
            return r;
        }
        internal static RectTransform Panel(Transform parent,float x,float y,float w,float h,Color color)
        {
            var r=Box(parent,"Panel",x,y,w,h);
            r.gameObject.AddComponent<Image>().color=color;
            return r;
        }
        internal TMP_Text Text(Transform p,string value,float x,float y,float w,float h,int size,Color color,bool wrap=false)
        {
            var t=Box(p,"Label",x,y,w,h).gameObject.AddComponent<TextMeshProUGUI>();
            if(face)t.font=face;
            t.text=value;
            t.fontSize=size;
            t.richText=false;
            t.raycastTarget=false;
            t.color=color;
            t.alignment=TextAlignmentOptions.MidlineLeft;
            t.textWrappingMode=wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            t.overflowMode=TextOverflowModes.Ellipsis;
            return t;
        }
        internal Button Button(Transform p,string label,float x,float y,float w,float h,Action click,bool selected=false)
        {
            var r=Panel(p,x,y,w,h,selected ? Pick : Plate);
            var b=r.gameObject.AddComponent<Button>();
            b.targetGraphic=r.GetComponent<Image>();
            b.navigation=new Navigation{mode=Navigation.Mode.None};
            var colors=b.colors;
            colors.highlightedColor=new Color(1.45f,1.45f,1.45f);
            colors.selectedColor=Color.white;
            colors.pressedColor=new Color(.7f,.9f,.9f);
            colors.fadeDuration=.07f;
            b.colors=colors;
            if(label!=null) Text(r,label,6,0,w-12,h,16,selected ? Aqua : White).alignment=TextAlignmentOptions.Center;
            if(click!=null)b.onClick.AddListener(delegate{click();});
            else b.interactable=false;
            return b;
        }
        internal void Hint(Component button,Action enter,Action leave)
        {
            var h=button.gameObject.AddComponent<PointerHint>();
            h.Enter=enter;h.Exit=leave;
        }
        internal void Icon(Transform parent,Sprite sprite,float x,float y,float w,float h)
        {
            if(!sprite)return;
            var img=Box(parent,"Silhouette",x,y,w,h).gameObject.AddComponent<Image>();
            img.sprite=sprite;img.preserveAspect=true;img.raycastTarget=false;img.color=White;
        }
        internal static void Remove(Component widget)
        {
            if(!widget)return;
            widget.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(widget.gameObject);
        }
    }
}
#endif
