using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CheeseCat.Atelier
{
    enum Illustration { Food, Portrait, Title }

    // One set of masks and materials per canvas. Share the original art with the shop,
    // keeping its import settings, menu IDs and every painted mark intact.
    sealed class PaperStock : IDisposable
    {
        public readonly BakeryTheme Theme;
        readonly Sprite corner, cap;
        readonly Dictionary<(int,Pigment,Illustration),Material> sheets=new Dictionary<(int,Pigment,Illustration),Material>();
        readonly float cornerPixels;
        public readonly Action<PaperSurface,string> ShowHint;

        public PaperStock(WorkshopArt art,Action<PaperSurface,string> showHint)
        {
            Theme=art.theme;
            ShowHint=showHint;
            // BakeryKeys/ivory has a 76-pixel brush turn after trimming its transparent
            // margin. Unity may import the source at half size on a phone.
            var key=art.Tool("ivory");
            float k=key.rect.width/872;
            cornerPixels=76*k;
            corner=Cut(key,new Vector4(12,10,11,12)*k,cornerPixels);
            cap=Cut(Theme.capsule,new Vector4(2,3,3,3),47.9f);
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
            Ink("_Crumb",Pigment.Cocoa300);
            Ink("_Herb",Pigment.Mint500);
            Ink("_Sky",Pigment.Sky400);
            sheets.Add(key,m);
            return m;
        }

        public void Slice(Image image,float radius,bool rounded)
        {
            image.sprite=rounded ? cap : corner;
            image.type=Image.Type.Sliced;
            image.pixelsPerUnitMultiplier=(rounded ? cap.border.x : cornerPixels)/Mathf.Max(.5f,radius);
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
            void Discard(UnityEngine.Object value)
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(value);
                else UnityEngine.Object.DestroyImmediate(value);
            }
            foreach (var m in sheets.Values) Discard(m);
            sheets.Clear();
            Discard(corner);
            Discard(cap);
        }
    }
}
