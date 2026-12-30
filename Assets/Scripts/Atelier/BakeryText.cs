using UnityEngine;
using UnityEngine.UI;

namespace CheeseCat.Atelier
{
    // Jua uses a narrower '1'. Align changing quantities without a second numeric
    // font or changing the actual text used for copy, input, and accessibility.
    public sealed class BakeryText : Text
    {
        public int MinimumPoints { get; internal set; }
        public float Tracking { get; set; }
        public bool Tabular { get; set; } = true;

        internal static float DigitWidth(float emPixels) => Mathf.Ceil(emPixels*.64f);

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            base.OnPopulateMesh(mesh);
            if (mesh.currentVertCount==0 || !Tabular && Tracking==0) return;
            var letters=cachedTextGenerator.characters;
            var rows=cachedTextGenerator.lines;
            var value=text;
            float unit=1f/pixelsPerUnit;
            float em=cachedTextGenerator.fontSizeUsedForBestFit*unit;
            if (em<=0) em=fontSize;
            float tracking=Tracking*em;
            float align=GetTextAnchorPivot(alignment).x;
            float advance=DigitWidth(em/unit)*unit;
            float Extra(int i) => Tabular && value[i]>='0' && value[i]<='9' ?
                advance-letters[i].charWidth*unit : 0;
            var v=UIVertex.simpleVert;
            int length=Mathf.Min(letters.Count,Mathf.Min(value.Length,mesh.currentVertCount/4));
            for (int r=0;r<rows.Count;r++)
            {
                int start=rows[r].startCharIdx;
                int end=r+1<rows.Count ? Mathf.Min(length,rows[r+1].startCharIdx) : length;
                float extra=0;
                for (int j=start;j<end;j++) extra+=Extra(j);
                float dx=-align*(extra+tracking*(end-start-1));
                for (int j=start;j<end;j++)
                {
                    float more=Extra(j);
                    // Jua is rasterised at device size. A fractional shift
                    // for tracking or a tabular digit would blur a whole syllable.
                    // Round the offset, not the advance or the four glyph corners.
                    float shift=Mathf.Round((dx+more*.5f)/unit)*unit;
                    for (int k=4*j;k<4*j+4;k++)
                    {
                        mesh.PopulateUIVertex(ref v,k);
                        v.position.x+=shift;
                        mesh.SetUIVertex(v,k);
                    }
                    dx+=tracking+more;
                }
            }
        }
    }
}
