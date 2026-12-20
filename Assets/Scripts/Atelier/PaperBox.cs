using UnityEngine;
using UnityEngine.UI;

namespace CheeseCat.Atelier
{
    // The one overlap rule of the paper checks (Acceptance.Overlap), for boxes measured in pixels.
    // The player check and the EditMode paper tests both ask it, so they measure the same thing.
    public static class PaperBox
    {
        public static bool Overlap(Rect a, Rect b) =>
            Acceptance.Overlap(a.xMin, a.yMin, a.xMax, a.yMax, b.xMin, b.yMin, b.xMax, b.yMax);

        // The part of a paper's own picture that is drawn under a box, both as shares (0..1) from the
        // bottom left: of the paper's rectangle going in, of its picture coming out. A plain paper is
        // stretched evenly. A sliced one keeps its ends at their own size (Acceptance.SlicedColumn).
        public static Rect Under(Image paper, Rect share)
        {
            if (paper.type != Image.Type.Sliced || !paper.hasBorder) return share;
            var sprite = paper.sprite;
            var size = paper.rectTransform.rect.size;
            var edge = sprite.border;
            float perUnit = paper.pixelsPerUnit * paper.pixelsPerUnitMultiplier;
            float X(float at) => Acceptance.SlicedColumn(at*size.x,size.x,sprite.rect.width,edge.x,edge.z,perUnit)/sprite.rect.width;
            float Y(float at) => Acceptance.SlicedColumn(at*size.y,size.y,sprite.rect.height,edge.y,edge.w,perUnit)/sprite.rect.height;
            return Rect.MinMaxRect(X(share.xMin),Y(share.yMin),X(share.xMax),Y(share.yMax));
        }

        // The box an image draws its picture in, inside the box of its rectangle: a picture that keeps
        // its proportions is fitted inside and centred.
        public static Rect Drawn(Image image, Rect box)
        {
            if (!image.preserveAspect || image.sprite == null || image.type != Image.Type.Simple) return box;
            var size = image.sprite.rect.size;
            var drawn = size * Mathf.Min(box.width/size.x,box.height/size.y);
            var pivot = image.rectTransform.pivot;
            return new Rect(box.xMin + (box.width-drawn.x)*pivot.x, box.yMin + (box.height-drawn.y)*pivot.y, drawn.x, drawn.y);
        }
    }
}
