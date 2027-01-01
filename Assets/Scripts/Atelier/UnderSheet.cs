using UnityEngine;
using UnityEngine.UI;

namespace CheeseCat.Atelier
{
    // Crop the existing full-screen print around a settled, opaque sheet.
    // No mask texture, extra render target, new graphic or input surface.
    [DisallowMultipleComponent]
    public sealed class UnderSheet : BaseMeshEffect
    {
        Rect hidden;

        internal void Omit(Rect area)
        {
            if (hidden==area) return;
            hidden=area;
            graphic.SetVerticesDirty();
        }

        public override void ModifyMesh(VertexHelper mesh)
        {
            // RawImage and the simple dimming Image use the same winding.
            // Leave tiled, packed or otherwise unexpected geometry intact.
            if (!IsActive() || hidden.width<=0 || hidden.height<=0 ||
                mesh.currentVertCount!=4 || mesh.currentIndexCount!=6) return;
            UIVertex a=default,b=default,c=default,d=default;
            mesh.PopulateUIVertex(ref a,0);
            mesh.PopulateUIVertex(ref b,1);
            mesh.PopulateUIVertex(ref c,2);
            mesh.PopulateUIVertex(ref d,3);
            Vector2 lo=a.position, hi=c.position;
            if (a.position.x!=b.position.x || a.position.y!=d.position.y ||
                c.position.x!=d.position.x || c.position.y!=b.position.y ||
                hidden.xMin<=lo.x || hidden.yMin<=lo.y ||
                hidden.xMax>=hi.x || hidden.yMax>=hi.y) return;

            UIVertex Sample(float x,float y)
            {
                var v=a;
                v.position=new Vector3(x,y,a.position.z);
                float t=(x-lo.x)/(hi.x-lo.x);
                v.uv0=Vector4.Lerp(Vector4.Lerp(a.uv0,d.uv0,t),Vector4.Lerp(b.uv0,c.uv0,t),
                    (y-lo.y)/(hi.y-lo.y));
                return v;
            }
            void Keep(float left,float bottom,float right,float top)
            {
                int i=mesh.currentVertCount;
                mesh.AddVert(Sample(left,bottom));
                mesh.AddVert(Sample(left,top));
                mesh.AddVert(Sample(right,top));
                mesh.AddVert(Sample(right,bottom));
                mesh.AddTriangle(i,i+1,i+2);
                mesh.AddTriangle(i+2,i+3,i);
            }
            mesh.Clear();
            Keep(lo.x,lo.y,hi.x,hidden.yMin);
            Keep(lo.x,hidden.yMax,hi.x,hi.y);
            Keep(lo.x,hidden.yMin,hidden.xMin,hidden.yMax);
            Keep(hidden.xMax,hidden.yMin,hi.x,hidden.yMax);
        }
    }
}
