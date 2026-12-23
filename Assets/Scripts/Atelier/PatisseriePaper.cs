using UnityEngine;
using UnityEngine.UI;

namespace CheeseCat.Atelier
{
    public sealed partial class ShopHud
    {
        // Retain the actual stitches, rounded corners, wheat and gingham of the
        // painted linen. A nine-slice keeps the ornament size independent of width.
        Sprite linen, shopStripes;
        static readonly Color Butter = new Color32(255,227,164,255);
        static readonly Color Sage = new Color32(205,235,216,255);
        static readonly Color Biscuit = new Color32(255,241,222,255);
        static readonly Color Teal = new Color32(39,94,86,255);
        static readonly Color Ivory = new Color32(255,251,235,255);
        static readonly Color LeafInk = new Color32(37,86,67,255);
        static readonly Color RoseInk = new Color32(130,38,31,255);

        void BindPapers()
        {
            var tray=art.Tool("tray");
            var r=tray.rect;
            linen=Sprite.Create(tray.texture,r,Vector2.one*.5f,100,0,SpriteMeshType.FullRect,
                new Vector4(.106f*r.width,.54f*r.height,.106f*r.width,.32f*r.height));
            linen.name="Wheat linen";
            var t=art.fill.texture;
            shopStripes=Sprite.Create(t,new Rect(.38f*t.width,.24f*t.height,.5f*t.width,.34f*t.height),
                Vector2.one*.5f,100,0,SpriteMeshType.FullRect);
            shade.color=new Color(1f,.93f,.85f,.51f);
            BindSheets();
        }

        void ReleasePapers()
        {
            ReleaseSprite(linen);
            ReleaseSprite(shopStripes);
            linen=shopStripes=null;
            ReleaseSheets();
        }

        void Cloth(Image face,Color tint,float height=36)
        {
            if (face.sprite!=linen || face.type!=Image.Type.Sliced)
            {
                face.sprite=linen;
                face.type=Image.Type.Sliced;
                face.pixelsPerUnitMultiplier=linen.rect.height/height;
            }
            face.color=tint;
        }

        static void Instant(Button button)
        {
            var palette=button.colors;
            palette.fadeDuration=0;
            palette.pressedColor=new Color(.87f,.83f,.77f,1);
            palette.disabledColor=new Color(.89f,.89f,.88f,1);
            button.colors=palette;
        }

        void Dress(Button button,Sprite source)
        {
            Instant(button);
            if (source==art.Tool("close") || source==art.Tool("tab") || source==art.Tool("tab_on") || source==tabPaper) return;
            switch (button.name)
            {
                case "Buy packs": case "Buy equipment": case "Bake both": case "Tomorrow":
                case "Learn": case "Match budget": case "Make order": case "Pin recipe":
                case "Try recipe": case "Goal back": case "Resume": case "Start mix":
                case "Receive": case "Acknowledge": case "Place furniture": case "Top up":
                case "Buy ingredient": case "Work here": case "Look around":
                case "Serve table": case "Start batch": case "Serve tea":
                case "Next step": case "Go market": case "Season finale":
                    Cloth(button.image,Teal);
                    button.GetComponentInChildren<Text>().color=Ivory;
                    return;
            }
            Cloth(button.image,source==art.mint ? Sage : source==art.honey ? Butter : Biscuit);
        }
    }
}
