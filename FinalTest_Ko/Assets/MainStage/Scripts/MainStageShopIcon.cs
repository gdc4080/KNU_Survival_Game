using UnityEngine;
using UnityEngine.UI;
using Item = MainStage.MainStageTurretInventory.Item;

namespace MainStage
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class MainStageShopIcon : MaskableGraphic
    {
        Item item;
        internal void Configure(Item value,Color tint)
        {
            item=value;
            color=tint;
            raycastTarget=false;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var ivory=new Color(.97f,.96f,.88f);
            var dark=new Color(.105f,.135f,.14f);
            void Tri(Vector2 a,Vector2 b,Vector2 c,Color tint)
            {
                int n=mesh.currentVertCount;
                mesh.AddVert(a,tint,Vector2.zero);
                mesh.AddVert(b,tint,Vector2.zero);
                mesh.AddVert(c,tint,Vector2.zero);
                mesh.AddTriangle(n,n+1,n+2);
            }
            void Bar(float x,float y,float w,float h,Color tint)
            {
                Tri(new(x,y),new(x,y+h),new(x+w,y+h),tint);
                Tri(new(x,y),new(x+w,y+h),new(x+w,y),tint);
            }
            void Line(Vector2 a,Vector2 b,float w,Color tint)
            {
                var d=Vector2.Perpendicular(b-a).normalized*w*.5f;
                Tri(a-d,a+d,b+d,tint);
                Tri(a-d,b+d,b-d,tint);
            }
            Vector2 Rad(float degrees,float r) => new Vector2(Mathf.Cos(degrees*Mathf.Deg2Rad),Mathf.Sin(degrees*Mathf.Deg2Rad))*r;
            void Cross(float x,float y)
            {
                Bar(x-12,y-4,24,8,ivory);
                Bar(x-4,y-12,8,24,ivory);
            }
            void Sentry(float x,float y,float s)
            {
                Vector2 P(float u,float v)=>new Vector2(x+u*s,y+v*s);
                for(int i=-1;i<=1;i++)
                {
                    Line(P(-5,-6),P(-5+29*i,-31),6*s,color);
                    Bar(x+(-11+29*i)*s,y-34*s,13*s,5*s,ivory);
                }
                Bar(x-18*s,y-10*s,27*s,12*s,color);
                Bar(x-34*s,y+3*s,54*s,25*s,color);
                Bar(x+20*s,y+12*s,29*s,8*s,ivory);
                Bar(x+44*s,y+10*s,9*s,12*s,color);
                Bar(x-17*s,y+28*s,16*s,6*s,ivory);
                for(int i=0;i<3;i++)Bar(x+(-28+7*i)*s,y+9*s,4*s,13*s,dark);
                Bar(x+6*s,y+12*s,8*s,7*s,ivory);
            }
            switch(item)
            {
                case Item.Reload:
                    // Twin circular arrows around a clock face.
                    for (int turn=0;turn<360;turn+=180)
                    {
                        for(int i=25;i<165;i+=5)
                            Line(Rad(i+turn,31),Rad(i+turn+5,31),6,color);
                        var end = Rad(turn+25,31);
                        var across = Rad(turn+25,11);
                        Tri(end-across,end+across,end+Rad(turn-65,15),color);
                    }
                    Line(new(0,-2),new(0,18),5,ivory);
                    Line(new(-1,0),new(14,-8),5,ivory);
                    break;
                case Item.Vitality:
                    Vector2[] outline={new(0,21),new(11,31),new(26,31),new(37,20),new(37,5),new(30,-6),new(0,-34),new(-30,-6),new(-37,5),new(-37,20),new(-26,31),new(-11,31)};
                    for(int i=0;i<outline.Length;i++)Tri(Vector2.zero,outline[i],outline[(i+1)%outline.Length],color);
                    Vector2[] pulse={new(-30,4),new(-15,4),new(-8,14),new(1,-11),new(9,7),new(14,2),new(28,2)};
                    for(int i=1;i<pulse.Length;i++)Line(pulse[i-1],pulse[i],4,dark);
                    Cross(36,-18);
                    break;
                case Item.Armor:
                    Vector2[] shield={new(0,36),new(32,25),new(29,-9),new(19,-24),new(0,-36),new(-19,-24),new(-29,-9),new(-32,25)};
                    for(int i=0;i<shield.Length;i++)Line(shield[i],shield[(i+1)%shield.Length],5,color);
                    Sentry(-3,1,.49f);
                    Cross(43,-16);
                    break;
            }
        }
    }
}
