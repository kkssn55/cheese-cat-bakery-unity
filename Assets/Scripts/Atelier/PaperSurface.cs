using UnityEngine;
using UnityEngine.UI;

namespace CheeseCat.Atelier
{
    // The hit image never moves. The visible nine-slices and button contents move together.
    [ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(Image))]
    public sealed class PaperSurface : MonoBehaviour
    {
        public PaperRole role;
        public Pigment fill, edge;
        public RectTransform Face { get; private set; }
        public Image Ground { get; private set; }
        public Image Rim { get; private set; }
        public Image Shadow { get; private set; }
        public bool Chosen { get; private set; }
        public bool Pressed { get; private set; }
        public bool Inactive { get; private set; }
        public float Radius { get; private set; }
        public float Thickness { get; private set; }
        public float Drop { get; private set; }
        public string Hint { get; set; }

        PaperStock stock;
        BakeryTheme Theme => stock.Theme;
        bool hud, flat, hovered, pressOnly;
        float opacity=1;
        internal void HintText(string words,bool keep=false)
        {
            if (stock!=null && !stock.Disposed) stock.ShowHint(this,words,keep);
        }

        internal void Bind(PaperStock paper,Image hit)
        {
            stock=paper;
            hit.color=Theme.Tint(fill,0);
            hit.material=stock.Print(0);
            Face=Layer((RectTransform)transform,"Paper");
            Shadow=Picture("Under");
            Rim=Picture("Edge");
            Ground=Picture("Face");
            Refresh();
        }

        static RectTransform Layer(RectTransform parent,string label)
        {
            var r=new GameObject(label,typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(parent,false);
            r.anchorMin=Vector2.zero;
            r.anchorMax=Vector2.one;
            r.sizeDelta=Vector2.zero;
            return r;
        }

        Image Picture(string label)
        {
            var picture=Layer(Face,label).gameObject.AddComponent<Image>();
            picture.raycastTarget=false;
            return picture;
        }

        public void Paint(Pigment colour,bool selected=false)
        {
            if (fill==colour && Chosen==selected) return;
            fill=colour;
            Chosen=selected;
            Refresh();
        }

        internal void Style(bool atEdge=false,bool noShadow=false,float alpha=1,bool pressOnly=false)
        {
            hud=atEdge;
            flat=noShadow;
            opacity=alpha;
            this.pressOnly=pressOnly;
            Refresh();
        }

        internal void State(bool down,bool disabled,bool over)
        {
            if (Pressed==down && Inactive==disabled && hovered==over) return;
            Pressed=down;
            Inactive=disabled;
            hovered=over;
            Refresh();
        }

        void OnRectTransformDimensionsChange()
        {
            if (Ground) Refresh();
        }

        static Pigment PressInk(Pigment paper) => paper switch
        {
            Pigment.Cream200 or Pigment.Cheese400 => Pigment.Cheese500,
            Pigment.Cheese500 or Pigment.Mint500 => Pigment.Cheese600,
            _ => Pigment.Cream200
        };

        internal void Reprint() => Refresh();

        void Refresh()
        {
            // A late release or resize still clears state, but must not
            // recreate materials or slice the disposed canvas's sprite.
            if (!Ground || stock==null || stock.Disposed) return;
            var t=Theme;
            bool key=role==PaperRole.Primary || role==PaperRole.Secondary || role==PaperRole.Icon;
            bool panel=role==PaperRole.Panel || role==PaperRole.Dialogue;
            bool pill=role==PaperRole.Chip || role==PaperRole.Tab || role==PaperRole.Gauge;
            bool toast=role==PaperRole.Toast;
            var size=((RectTransform)transform).rect.size;
            float limit=.5f*Mathf.Min(size.x,size.y);
            Radius=pill ? limit : stock.Units*(panel ? t.panelRadius : role==PaperRole.Card ? t.cardRadius : t.buttonRadius);
            Thickness=toast || role==PaperRole.Gauge ? 0 :
                stock.Units*(Chosen ? t.chosenEdge : panel ? t.panelEdge : t.cardEdge);
            float alpha=opacity*(hud ? t.hudOpacity : 1);
            bool accent=Pressed || !Inactive && hovered && role==PaperRole.Primary;
            if (pressOnly && !accent) alpha=0;
            // A secondary caption in cocoa-600 needs the full cream backdrop.
            // Tabs already start at cream-200, so use the darker cheese ink.
            if (accent) alpha=1;
            // A blocked action responds without acquiring a raised edge.
            var ink=Inactive ? Pressed ? Pigment.Cocoa300 : Pigment.Cream200 :
                accent ? PressInk(fill) : fill;
            var line=Chosen ? Pigment.Cheese600 : Inactive && key ? Pigment.Cocoa300 : edge;
            var softness=panel ? t.panelShadow : t.cardShadow;
            Drop=Inactive || flat || toast ? 0 : Pressed ? t.pressedDrop : key ? t.keyDrop : softness.x;
            Face.localScale=Vector3.one*(Pressed ? t.pressScale : 1);
            Face.anchoredPosition=Pressed ? Vector2.down*(t.keyDrop-t.pressedDrop) : Vector2.zero;

            void LayerStyle(Image image,Pigment tint,int mode,float inset,float offset,float strength)
            {
                image.enabled=strength>0;
                if (!image.enabled && image.sprite) return;
                var r=image.rectTransform;
                // Move the shadow once. Setting the two corners in sequence
                // also resizes the tile twice before returning to this size.
                r.sizeDelta=Vector2.one*(-2*inset);
                r.anchoredPosition=new Vector2(0,-offset);
                image.material=stock.Print(mode);
                image.color=t.Tint(tint,strength);
                stock.Slice(image,Mathf.Min(Radius,limit)-inset);
            }
            float spread=key ? 0 : softness.y*.17f;
            LayerStyle(Shadow,key ? line : Pigment.Cocoa900,key ? 0 : 4,-spread,Drop,
                Drop<=0 ? 0 : key ? alpha : softness.z);
            LayerStyle(Rim,line,0,0,0,Thickness>0 ? alpha : 0);
            LayerStyle(Ground,ink,0,Thickness,0,alpha);

            // The opaque sheet covers the middle tile of both slices. Keep
            // all eight painted edges, including the offset bottom shadow.
            // A translucent HUD, a small layout in progress or a button
            // still needs the original layers underneath its face.
            bool covered=(panel || role==PaperRole.Card) && alpha>=1 &&
                limit>=Radius && Thickness+Drop<Radius;
            Shadow.fillCenter=Rim.fillCenter=!covered;
        }
    }
}
