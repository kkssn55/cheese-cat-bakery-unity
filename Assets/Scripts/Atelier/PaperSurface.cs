using UnityEngine;
using UnityEngine.UI;

namespace CheeseCat.Atelier
{
    // A single nine-sliced cut of BakeryKeys, or the end caps of the painted switch.
    // All buttons, including those with a long-press action, keep a stable hit area.
    [DisallowMultipleComponent, RequireComponent(typeof(Image))]
    public sealed class PaperSurface : MonoBehaviour
    {
        public PaperRole role;
        public Pigment fill, edge;
    }
}
