using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace CheeseCat.Atelier
{
    // What every management page is made of: one kind of bar, one kind of row and the
    // cat-ear tabs under the sheet. All of it is cut from the reviewed paper artwork.
    public sealed partial class ShopHud
    {
        static readonly Color BarLeaf = new Color32(99,158,135,255);
        static readonly Color BarRose = new Color32(206,92,110,255);
        static readonly Color BarHoney = new Color32(186,131,114,255);
        static readonly Color Faded = new Color(1,1,1,.42f);
        const int DockHeight = 350, LongPaper = 350;

        Sprite tabPaper, tabChosen, longPaper, totalPaper, rail;
        readonly List<Sprite> cuttings = new List<Sprite>();

        Sprite Cut(Sprite source,Rect part,Vector4 border,string name)
        {
            var r=source.rect;
            var cut=Sprite.Create(source.texture,new Rect(r.x+part.x,r.y+part.y,part.width,part.height),
                Vector2.one*.5f,100,0,SpriteMeshType.FullRect,border);
            cut.name=name;
            cuttings.Add(cut);
            return cut;
        }
        Sprite Cut(Sprite source,Vector4 border,string name) =>
            Cut(source,new Rect(0,0,source.rect.width,source.rect.height),border,name);

        void BindSheets()
        {
            // Borders are left, bottom, right, top in pixels of the picture.
            tabPaper=Cut(art.Tool("tab"),new Vector4(66,40,66,66),"Tab paper");
            tabChosen=Cut(art.Tool("tab_on"),new Vector4(66,40,66,66),"Chosen tab");
            longPaper=Cut(art.Tool("album"),new Vector4(0,300,0,70),"Long album");
            totalPaper=Cut(art.Tool("rank_row"),new Vector4(80,40,80,62),"Total strip");
            // The right end of the oven track. Mirrored, it is the left end as well.
            rail=Cut(art.bar,new Rect(200,art.bar.rect.height-121,150,83),new Vector4(10,0,70,0),"Rail");
        }

        void ReleaseSheets()
        {
            foreach (var cut in cuttings) ReleaseSprite(cut);
            cuttings.Clear();
            foreach (var seal in seals.Values) ReleaseSprite(seal);
            seals.Clear();
        }

        // Eight badges and two paw stamps share two picture sheets.
        readonly Dictionary<string,Sprite> seals = new Dictionary<string,Sprite>();
        Sprite Seal(string name)
        {
            if (seals.TryGetValue(name,out var known)) return known;
            Rect r;
            bool stamp=false;
            switch (name)
            {
                case "trophy": r=new Rect(13,324,151,148); break;
                case "star": r=new Rect(167,324,150,148); break;
                case "crown": r=new Rect(321,324,151,148); break;
                case "heart": r=new Rect(13,170,151,147); break;
                case "coins": r=new Rect(167,170,150,147); break;
                case "ribbon": r=new Rect(321,170,151,147); break;
                case "medal": r=new Rect(475,170,152,147); break;
                case "flower": r=new Rect(13,13,151,150); break;
                case "closed": r=new Rect(20,330,147,135); stamp=true; break;
                default: r=new Rect(174,323,141,129); stamp=true; break;
            }
            var sheetArt=art.Tool(stamp ? "sheet_stamps" : "sheet_badges");
            var s=Sprite.Create(sheetArt.texture,new Rect(r.x+3,r.y+3,r.width-6,r.height-6),Vector2.one*.5f,
                100,0,SpriteMeshType.FullRect);
            s.name="Seal "+name;
            return seals[name]=s;
        }

        Image Slice(Transform parent,string name,Sprite s,float x,float y,float w,float h,float unit,Color tint)
        {
            var face=Picture(parent,name,s);
            Place(face.transform,.5f,.5f,x,y,w,h);
            face.type=Image.Type.Sliced;
            face.pixelsPerUnitMultiplier=s.rect.height/unit;
            face.color=tint;
            return face;
        }

        // One bar for everything that fills up. The amount is always printed beside it.
        // Returns the filling: a live bar only changes its width (Pour).
        Image Meter(Transform parent,float x,float y,float w,float h,float value,Color tint)
        {
            for(int side=-1;side<=1;side+=2)
                Slice(parent,"Meter",rail,x+side*w*.25f,y,w*.5f,h,h,Color.white)
                    .transform.localScale=new Vector3(side,1,1);
            var fill=Picture(parent,"Meter fill",shopStripes);
            fill.type=Image.Type.Tiled;
            fill.pixelsPerUnitMultiplier=shopStripes.rect.height/(.62f*h);
            Place(fill.transform,.5f,.5f,x-w*.5f+.31f*h,y,0,.62f*h);
            fill.rectTransform.pivot=new Vector2(0,.5f);
            Pour(fill,w-.62f*h,value,tint);
            return fill;
        }
        static void Pour(Image fill,float room,float value,Color tint)
        {
            fill.rectTransform.sizeDelta=new Vector2(room*Mathf.Clamp01(value),fill.rectTransform.sizeDelta.y);
            fill.color=tint;
        }
        static float Part(long have,long need) => need<=0 ? 1 : have<=0 ? 0 : (float)have/need;

        // A label at the left end and its value at the right end of one line.
        Text Row(string label,string value,float left,float right,float y,int font,Color tint,int labelFont=0)
        {
            if (labelFont==0) labelFont=font-1;
            float middle=(left+right)*.5f;
            InkAt(Leaf,label,labelFont,middle,y,right-left,labelFont+5,TextAnchor.MiddleLeft);
            var amount=InkAt(Leaf,value,font,middle,y,right-left,font+5,TextAnchor.MiddleRight);
            amount.color=tint;
            return amount;
        }

        // A small heading over a number.
        void Stat(string label,string value,float x,float y,float w,int font,Color tint)
        {
            InkAt(Leaf,label,14,x,y,w,18);
            InkAt(Leaf,value,font,x,y-(font+2),w,font+6).color=tint;
        }

        static Color Money(long n) => n<0 ? RoseInk : LeafInk;
        static string Count(long value) => value<0 ? "-"+Count(-value) : value<10000 ? value.ToString() :
            value>=100000000 ? (value/100000000f).ToString("0.#")+"억" :
            (value/10000f).ToString(value>=100000 ? "0" : "0.#")+"만";
        static string Gain(long n) => n>0 ? "+"+Count(n) : Count(n);

        // Pages with tabs below them. A page about one order, one tray or one bowl has none.
        bool HasDock
        {
            get
            {
                if (Safe.sizeDelta.y<DockHeight) return false;
                bool closed=Store.Hours==ShopHours.Closed;
                switch (page)
                {
                    case Page.Desk: case Page.Ledger: case Page.Price: case Page.People: case Page.Patrons:
                    case Page.Decor: case Page.Calendar: case Page.Replenish: case Page.Equipment:
                        return !closed && !buyingForMix;
                    case Page.Market: return !buyingForMix;
                    case Page.Books: return closed;
                    case Page.Supplies: case Page.StockLot: case Page.Shifts: case Page.Progress: case Page.Season:
                        return true;
                    default: return false;
                }
            }
        }

        // A tab that is already up leads back to its first page from the pages behind it.
        bool TabRoot => page==Page.Desk || page==Page.Ledger || page==Page.Supplies || page==Page.People || page==Page.Decor ||
            page==Page.Shifts || page==Page.Progress || page==Page.Books || page==Page.Season && Store.Hours==ShopHours.Closed;

        string DockTab
        {
            get
            {
                bool closed=Store.Hours==ShopHours.Closed;
                switch (page)
                {
                    case Page.Ledger: case Page.Price: return "Owners menu";
                    case Page.Market: case Page.Replenish: return "Supplies";
                    case Page.Supplies: case Page.StockLot: return closed ? "Waste log" : "Supplies";
                    case Page.People: case Page.Patrons: return "Visitors";
                    case Page.Decor: case Page.Equipment: return "Furnish";
                    case Page.Shifts: return closed ? "Payroll" : "Team";
                    case Page.Progress: return closed ? "Purse" : "Milestones";
                    case Page.Season: return closed ? "Season book" : "Morning desk";
                    case Page.Books: return "Day book";
                    default: return "Morning desk";
                }
            }
        }

        void Dock()
        {
            string chosen=DockTab;
            bool closed=Store.Hours==ShopHours.Closed;
            int count=closed ? Store.Seasoned ? 5 : 4 : 7, at=0;
            float width=closed ? 92 : 66, step=closed ? 96.5f : 68.6f;
            void Tab(string id,string icon,string label,UnityAction show)
            {
                bool on=id==chosen;
                float x=(at++-(count-1)*.5f)*step;
                var tab=Paper(Leaf,id,tabPaper,() => { if (!on || !TabRoot) show(); },x,on ? -173 : -176,width,on ? 56 : 50);
                tab.image.sprite=on ? tabChosen : tabPaper;
                tab.image.type=Image.Type.Sliced;
                tab.image.pixelsPerUnitMultiplier=tabPaper.rect.height/50;
                tab.image.color=Color.white;
                Art(tab.transform,icon=="coin" ? art.coin : art.Tool(icon),0,7,26,23);
                InkAt(tab.transform,label,14,0,-14,width-10,18).color=on ? LeafInk : Ink;
                if (id=="Supplies" && Store.Expiring>0) Art(tab.transform,art.Tool("bell"),22,12,17,17);
            }
            if (closed)
            {
                Tab("Day book","coin","장부",()=>ShowPage(Page.Books));
                Tab("Waste log","storage_boxes","재고",OpenSupplies);
                Tab("Payroll","chef_cat_orange","근무",()=>{ worker=0; ShowPage(Page.Shifts); });
                Tab("Purse","gift","보상",OpenProgress);
                if (Store.Seasoned) Tab("Season book","home","시즌",()=>ShowPage(Page.Season));
                return;
            }
            // The numbers are the whole tutorial of the morning: today, prices, supplies, door.
            bool prep=Store.Hours==ShopHours.Preparing;
            Tab("Morning desk","calendar",prep ? "1 오늘" : "오늘",()=>ShowPage(Page.Desk));
            Tab("Owners menu","coin",prep ? "2 가격" : "가격",OpenPrices);
            Tab("Supplies","storage_boxes",prep ? "3 재료" : "재료",OpenSupplies);
            Tab("Visitors","tabby_cat_grey","손님",OpenVisitors);
            Tab("Furnish","park_bench","가게",()=>OpenDecor(0));
            Tab("Team","chef_cat_orange","직원",()=>{ worker=0; ShowPage(Page.Shifts); });
            Tab("Milestones","gift","목표",OpenProgress);
        }

        void OpenPrices() { offset=0; ShowPage(Page.Ledger); }
        void OpenVisitors() { guest=Store.Wanted!=Bread.None ? Store.Completed : 0; ShowPage(Page.People); }
    }
}
