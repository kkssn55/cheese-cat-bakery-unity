using UnityEngine;

namespace CheeseCat.Atelier
{
    // The one overlap rule of the paper checks (Acceptance.Overlap), for boxes measured in pixels.
    // The player check and the EditMode paper tests both ask it, so they measure the same thing.
    public static class PaperBox
    {
        public static bool Overlap(Rect a, Rect b) =>
            Acceptance.Overlap(a.xMin, a.yMin, a.xMax, a.yMax, b.xMin, b.yMin, b.xMax, b.yMax);
    }
}
