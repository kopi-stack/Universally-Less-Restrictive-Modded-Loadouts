using System;

namespace ULRML
{
    internal static class HangarLayout
    {
        // Use a second line only for long or cramped lists. Keep the last row centred.
        internal static int Columns(int visible,float span)
        {
            if(visible<4 || span<=0 || (visible<6 && span/visible>=170))return visible;
            return (visible+1)/2;
        }
        internal static float Left(int slot,int count,int columns,float width,float gap)
        {
            int row=slot/columns, inRow=Math.Min(columns,count-row*columns);
            return (slot%columns+(columns-inRow)*.5f)*(width+gap);
        }

        // Keep the desired scale whenever the window fits between the occupied strips.
        // Offsets are relative to the original middle-right anchor.
        internal static PanelSizing.Layout Dock(float width,float height,float h,int percent,float x,float y,
            float bottom,float top)
        {
            bottom=Math.Max(0,bottom);
            top=Math.Max(0,top);
            if(height-bottom-top<Math.Min(160,h+16)){bottom=0;top=0;}
            float shift=(bottom-top)*.5f;
            var result=PanelSizing.Fit(width,height-bottom-top,h,percent,x,y-shift);
            result.Y+=shift;
            return result;
        }
    }
}
