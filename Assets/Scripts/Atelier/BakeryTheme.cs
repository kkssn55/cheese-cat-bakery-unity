using UnityEngine;

namespace CheeseCat.Atelier
{
    // The order is also the palette index used by the two-ink illustration material.
    public enum Pigment
    {
        Cream50, Cream100, Cream200, Cheese400, Cheese500, Cheese600,
        Cocoa900, Cocoa600, Cocoa300, Berry500, Mint500, Sky400, Danger500
    }

    public enum PaperRole { Primary, Secondary, Icon, Card, Tab, Panel, Toast, Chip, Gauge, Dialogue }

    // All lengths in the asset are 1920 x 1080 canvas units, before the phone touch floor.
    public sealed class BakeryTheme : ScriptableObject
    {
        [SerializeField] Color[] palette;
        public Font typeface;
        public Shader print;
        public Texture2D fibre;
        public Sprite capsule, calendar, letter, padlock, gift;
        public GameObject[] templates;
        public Vector2 reference;
        public float match, inset, gap, touch, minContrast;
        public int heading, title, body, button, caption, smallButton, minimum;
        public float leading, tracking;
        public int panelRadius, cardRadius, buttonRadius, panelEdge, cardEdge, chosenEdge;
        public Vector3 panelShadow, cardShadow; // drop, blur, opacity
        public float keyDrop, pressedDrop, pressScale, hudOpacity, dimOpacity;
        public int actionHeight, iconSize, cardWidth, cardGap, padding, popupWidth;
        public int rowHeight, tabHeight, chipHeight, gaugeHeight, thumb, toggleWidth, toggleHeight;
        public int dialogueHeight, portrait, charactersPerSecond;

        // Spacing and optical sizes. All layout sizes are in reference units.
        // UIKit points are applied only at the last step, after CanvasScaler.
        public const int Grid = 4, Tight = 2*Grid, Related = 3*Grid;
        public const int Line = 9*Grid, KeyArt = 8*Grid, HeadingArt = 14*Grid;
        public const int SectionArt = 20*Grid, FeatureArt = 28*Grid;
        public const int SmallCheck = 6*Grid, Check = 8*Grid;
        public const int Navigation = 36*Grid, ReadingInset = 4*Grid;
        public const int CardMeasure = 72*Grid, DialogMeasure = 152*Grid;
        public const int Loaf = 12*Grid;
        public const int StandaloneLabel = 24*Grid;
        public const int BodyPoints = 16, LabelPoints = 12, TitlePoints = 20;
        public const int KeyArtPoints = 5*Grid, LockPoints = 7*Grid;
        public const int SoloAction = 80*Grid, LessonAction = 104*Grid;
        public const float TurnSeconds = .20f;
        public const float CompactTracking = -.055f;
        public const int TurnDistance = 4*Grid;
        public const int ButtonText = 26, BodyText = 24, CaptionText = 20;

        // Keep a physical gap when two canvas edges land between device pixels.
        public float KeyGap => gap+1;

        public Color32 this[Pigment ink] => palette[(int)ink];
        public int Colours => palette.Length;

        public Color32 Tint(Pigment ink,float opacity)
        {
            var c=this[ink];
            c.a=(byte)Mathf.RoundToInt(255*Mathf.Clamp01(opacity));
            return c;
        }

        public GameObject For(PaperRole role) => templates[(int)role];
    }
}
