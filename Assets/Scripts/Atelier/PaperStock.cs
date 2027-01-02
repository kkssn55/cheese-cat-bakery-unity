using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CheeseCat.Atelier
{
    enum Illustration { Food, Portrait, Title, Awning }

    // One set of masks and materials per canvas. Share the original art with the shop,
    // keeping its import settings, menu IDs and every painted mark intact.
    sealed class PaperStock : IDisposable
    {
        public readonly BakeryTheme Theme;
        public float Units { get; set; }=1;
        public bool Disposed { get; private set; }
        readonly Sprite cap;
        public readonly Sprite Awning;
        readonly Dictionary<(int,Pigment,Illustration),Material> sheets=new Dictionary<(int,Pigment,Illustration),Material>();
        public readonly Action<PaperSurface,string,bool> ShowHint;

        public PaperStock(WorkshopArt art,Action<PaperSurface,string,bool> showHint)
        {
            Theme=art.theme;
            ShowHint=showHint;
            // The painted pill has circular ends. Its same corner quadrants
            // are nine-sliced to the panel, card and button radii.
            cap=Cut(Theme.capsule,new Vector4(2,3,3,3),47.9f);

            // The painted awning is reserved for the shop sign.
            // Cut in source coordinates so import size overrides keep the same marks.
            var shop=art.Tool("frame_cream");
            Awning=Cut(shop,new Vector4(0,372,0,0)*(shop.rect.width/473),0);
        }

        static Sprite Cut(Sprite source,Vector4 trim,float border)
        {
            var r=source.rect;
            r=Rect.MinMaxRect(r.xMin+trim.x,r.yMin+trim.y,r.xMax-trim.z,r.yMax-trim.w);
            var cut=Sprite.Create(source.texture,r,new Vector2(.5f,.5f),100,0,
                SpriteMeshType.FullRect,Vector4.one*border);
            cut.name=source.name+" paper";
            return cut;
        }

        // Modes select the silhouette, fibre, icon, full illustration and drop shadow respectively.
        public Material Print(int mode,Pigment accent=Pigment.Cheese600,Illustration picture=Illustration.Food)
        {
            var key=(mode,accent,picture);
            if (sheets.TryGetValue(key,out var existing)) return existing;
            var m=new Material(Theme.print) { name="Paper "+mode+" "+accent };
            m.SetFloat("_Mode",mode);
            m.SetFloat("_Illustration",(float)picture);
            m.SetTexture("_Fibre",Theme.fibre);
            void Ink(string property,Pigment pigment)
            {
                Color c=Theme[pigment];
                if (QualitySettings.activeColorSpace==ColorSpace.Linear) c=c.linear;
                m.SetVector(property,(Vector4)c);
            }
            Ink("_Ink",Pigment.Cocoa900);
            Ink("_Mid",accent);
            // Pale icing stays visible against the order card. Portraits use lighter fur.
            Ink("_Light",mode==3 && picture==Illustration.Food ? Pigment.Cream200 : Pigment.Cream50);
            Ink("_Toast",Pigment.Cocoa600);
            Ink("_Dough",picture==Illustration.Portrait ? Pigment.Cheese500 : Pigment.Cheese400);
            Ink("_Crumb",mode==1 ? Pigment.Cream100 : Pigment.Cocoa300);
            Ink("_Herb",Pigment.Mint500);
            Ink("_Sky",Pigment.Sky400);
            sheets.Add(key,m);
            return m;
        }

        public void Slice(Image image,float radius)
        {
            if (image.sprite!=cap) image.sprite=cap;
            if (image.type!=Image.Type.Sliced) image.type=Image.Type.Sliced;
            // Unity marks the mesh dirty even for an identical multiplier.
            // A colour change or press does not change the painted radius.
            float units=cap.border.x/Mathf.Max(.5f,radius);
            if (image.pixelsPerUnitMultiplier!=units) image.pixelsPerUnitMultiplier=units;
        }

        public Image Make(Transform parent,string name,PaperRole role,bool hit)
        {
            var obj=UnityEngine.Object.Instantiate(Theme.For(role),parent,false);
            obj.name=name;
            var image=obj.GetComponent<Image>();
            image.raycastTarget=hit;
            obj.GetComponent<PaperSurface>().Bind(this,image);
            return image;
        }

        public void Dispose()
        {
            // In EditMode the shared sprites are destroyed immediately, before
            // the owner's child buttons receive their final OnDisable.
            if (Disposed) return;
            Disposed=true;
            void Discard(UnityEngine.Object value)
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(value);
                else UnityEngine.Object.DestroyImmediate(value);
            }
            foreach (var m in sheets.Values) Discard(m);
            sheets.Clear();
            Discard(cap);
            Discard(Awning);
        }
    }
}
