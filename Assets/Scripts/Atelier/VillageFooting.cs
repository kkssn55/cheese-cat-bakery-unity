using UnityEngine;
using static CheeseCat.VillageSquare;

namespace CheeseCat.Atelier
{
    // The curve of the bridge carries the hips. Under the paws there are
    // individual boards with gaps. Only the swinging foot changes boards.
    static class VillageFooting
    {
        public const float Size=1.64f, FootZ=.025f;

        public static float Height(float[] landings,float phase,bool right)
        {
            float cycle=phase+(right ? .5f : 0);
            int stride=Mathf.FloorToInt(cycle);
            int index=2*stride-(right ? 1 : 0);
            float At(int i) => (uint)i<landings.Length ? landings[i] : 0;
            return Mathf.SmoothStep(At(index),At(index+2),2*(cycle-stride)-1);
        }

#if UNITY_EDITOR
        // Work in the same space as Landmark and Prop. Do this once in the
        // editor. The player reads just 56 heights for the entire round trip.
        static Vector3[] Standing(Mesh mesh,float size)
        {
            var bounds=mesh.bounds;
            var foot=bounds.center-Vector3.up*bounds.extents.y;
            float scale=size/Mathf.Max(bounds.size.x,bounds.size.y,bounds.size.z);
            var points=mesh.vertices;
            for (int i=0;i<points.Length;i++) points[i]=(points[i]-foot)*scale;
            return points;
        }

        public static float[] Bake(GameObject cat,Mesh deck)
        {
            var points=Standing(cat.GetComponentInChildren<MeshFilter>(true).sharedMesh,Size);
            var feet=System.Array.FindAll(points,p=>p.y<=.075f);
            var boards=Standing(deck,BridgeLength);
            int[] index=deck.triangles;
            var heights=new float[4*CrossingStrides];
            for (int i=0;i<heights.Length;i++)
            {
                bool right=(i&1)!=0, back=i>=2*CrossingStrides;
                int direction=back ? -1 : 1;
                float start=CrossingStart-Stream+(back ? CrossingStride*CrossingStrides : 0);
                // The moving hip passes the planted paw one quarter of a stride in.
                float z=start+direction*CrossingStride*(.25f+(i%(2*CrossingStrides))*.5f);
                if (Mathf.Abs(z)>BridgeLength*.5f+.25f) continue;
                for (int k=0;k<index.Length;k+=3)
                {
                    Vector3 a=boards[index[k]], b=boards[index[k+1]], c=boards[index[k+2]];
                    if (a.z<z-.25f && b.z<z-.25f && c.z<z-.25f ||
                        a.z>z+.25f && b.z>z+.25f && c.z>z+.25f) continue;
                    if (a.y+BridgeFoot<=heights[i] && b.y+BridgeFoot<=heights[i] &&
                        c.y+BridgeFoot<=heights[i]) continue;
                    // Intersect vertical lines through the sole with the triangle.
                    Vector3 u=b-a,v=c-a;
                    float det=u.x*v.z-u.z*v.x;
                    if (Mathf.Abs(det)<1e-8f) continue;
                    foreach (var p in feet)
                    {
                        if ((p.x>0)!=right) continue;
                        float x=direction*p.x-a.x, depth=z+direction*p.z-a.z;
                        float t=(v.z*x-v.x*depth)/det, s=(u.x*depth-u.z*x)/det;
                        if (t<0 || s<0 || t+s>1) continue;
                        heights[i]=Mathf.Max(heights[i],a.y+u.y*t+v.y*s+BridgeFoot-p.y);
                    }
                }
            }
            return heights;
        }
#endif
    }
}
