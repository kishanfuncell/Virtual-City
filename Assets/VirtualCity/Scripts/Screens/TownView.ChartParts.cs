using UnityEngine;
using UnityEngine.UI;

namespace VirtualCity
{
    // Shapes the mission map draws over its picture. All of them measure in the picture's own
    // units, from its top left corner, y down.
    [RequireComponent(typeof(CanvasRenderer))]
    abstract class OnChart:MaskableGraphic
    {
        internal float[] path=System.Array.Empty<float>();
        internal Texture art;
        public override Texture mainTexture=>art?art:s_WhiteTexture;
        protected Vector2 At(int i){var r=rectTransform.rect;return new Vector2(r.xMin+path[i*2],r.yMax-path[i*2+1]);}
        protected int Points=>path.Length/2;
    }
    // One district, in a colour of its own but with the light and the shadows of the picture.
    sealed class District:OnChart
    {
        internal int[] cut;
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();var r=rectTransform.rect;
            for(int i=0;i<Points;i++)vh.AddVert(At(i),color,new Vector2(path[i*2]/r.width,1-path[i*2+1]/r.height));
            for(int i=0;i<cut.Length;i+=3)vh.AddTriangle(cut[i],cut[i+1],cut[i+2]);
        }
    }
    // A line with round corners and soft edges. Shown is how much of it is drawn, 0 to 1.
    sealed class Ribbon:OnChart
    {
        internal float width=8,feather=1.2f;
        internal bool closed;
        float shown=1;
        internal float Shown{get=>shown;set{shown=value;SetVerticesDirty();}}
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();int n=Points;if(n<2||shown<=0)return;
            int count=closed?n+1:n;float all=0;
            for(int i=1;i<count;i++)all+=(At(i%n)-At(i-1)).magnitude;
            float left=all*shown;Color32 full=color,none=new Color(color.r,color.g,color.b,0);
            for(int i=0,rows=0;i<count;i++){
                var p=At(i%n);bool last=false;
                if(i>0){
                    var before=At(i-1);float d=(p-before).magnitude;
                    if(d>=left){p=before+(p-before)*(left/Mathf.Max(d,.001f));last=true;}
                    left-=d;
                }
                Vector2 a=i>0?At(i-1):closed?At(n-1):p,b=i<count-1?At((i+1)%n):closed?At(1):p;
                var u=(At(i%n)-a).normalized;var v=(b-At(i%n)).normalized;
                if(u==Vector2.zero)u=v;if(v==Vector2.zero)v=u;
                var along=(u+v).normalized;var side=new Vector2(-along.y,along.x);
                // Keep the width through a bend.
                side*=Mathf.Min(1.8f,1/Mathf.Max(.3f,Vector2.Dot(side,new Vector2(-u.y,u.x))));
                float half=width/2,edge=half+feather;
                vh.AddVert(p+side*edge,none,Vector2.zero);vh.AddVert(p+side*half,full,Vector2.zero);
                vh.AddVert(p-side*half,full,Vector2.zero);vh.AddVert(p-side*edge,none,Vector2.zero);
                if(rows++>0){
                    int k=(rows-1)*4;
                    for(int s=0;s<3;s++){vh.AddTriangle(k-4+s,k-3+s,k+1+s);vh.AddTriangle(k-4+s,k+1+s,k+s);}
                }
                if(last)break;
            }
        }
    }
    // Dots along a line: a way that is still closed.
    sealed class Beads:OnChart
    {
        internal float size=9,gap=17;
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();float left=gap*.5f;int n=0;
            for(int i=1;i<Points;i++){
                Vector2 a=At(i-1),b=At(i);float d=(b-a).magnitude;
                for(;left<d;left+=gap){
                    var p=a+(b-a)*(left/d);float h=size/2;
                    vh.AddVert(p+new Vector2(-h,-h),color,Vector2.zero);vh.AddVert(p+new Vector2(-h,h),color,Vector2.up);
                    vh.AddVert(p+new Vector2(h,h),color,Vector2.one);vh.AddVert(p+new Vector2(h,-h),color,Vector2.right);
                    vh.AddTriangle(n,n+1,n+2);vh.AddTriangle(n,n+2,n+3);n+=4;
                }
                left-=d;
            }
        }
    }
    // The game's gold lettering: pale at the top, deep at the bottom of the line.
    sealed class Gilt:BaseMeshEffect
    {
        static readonly Color32 top=new(255,236,178,255),low=new(222,154,54,255);
        public override void ModifyMesh(VertexHelper vh)
        {
            if(!IsActive()||vh.currentVertCount==0)return;
            var v=new UIVertex();float min=float.MaxValue,max=float.MinValue;
            for(int i=0;i<vh.currentVertCount;i++){vh.PopulateUIVertex(ref v,i);min=Mathf.Min(min,v.position.y);max=Mathf.Max(max,v.position.y);}
            for(int i=0;i<vh.currentVertCount;i++){
                vh.PopulateUIVertex(ref v,i);
                v.color=Color32.Lerp(low,top,Mathf.InverseLerp(min,max,v.position.y));vh.SetUIVertex(v,i);
            }
        }
    }
}
