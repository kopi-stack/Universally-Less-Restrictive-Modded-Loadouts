using System;

namespace ULRML
{
    // Canvas units. The preferred percentage survives temporary display limits.
    internal static class PanelSizing
    {
        internal const int Width=350, Minimum=70, Maximum=160, Default=100;
        internal static int Limit(int percent)
        {
            return Math.Max(Minimum,Math.Min(Maximum,percent));
        }
        internal static int Drag(float start,float left,float down,float height)
        {
            // Project pointer motion onto the top-right to bottom-left diagonal.
            float change=(left*Width+down*height)/(Width*Width+height*height);
            return Limit((int)Math.Round(100*(start+change)));
        }
        internal struct Layout
        {
            internal float Scale,X,Y;
        }
        internal static Layout Fit(float width,float height,float panelHeight,int percent,float x,float y)
        {
            float margin=Math.Min(8,Math.Min(width,height)/4);
            float scale=Math.Min(Limit(percent)/100f,Math.Min((width-2*margin)/Width,(height-2*margin)/panelHeight));
            float edge=Math.Max(0,(height-panelHeight*scale)/2-margin);
            return new Layout {
                Scale=scale,
                X=Math.Min(14-margin,Math.Max(14+margin+Width*scale-width,x)),
                Y=Math.Max(-edge,Math.Min(edge,y))
            };
        }
    }
}
