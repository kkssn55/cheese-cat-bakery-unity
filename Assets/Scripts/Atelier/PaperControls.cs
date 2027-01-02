using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using static CheeseCat.Atelier.Pigment;

namespace CheeseCat.Atelier
{
    public sealed partial class ShopHud
    {
        BakeryTheme Theme => art.theme;
        readonly PaperStock stock;
        public Color32 Ink => Theme[Cocoa900];
        public float Touch { get; private set; }
        internal float FingerRadius => Touch*scale*.5f;
        public float Gap => Theme.KeyGap;
        float ActionHeight => Mathf.Max(Touch,Theme.actionHeight);
        float IconSize => Mathf.Max(Touch,Theme.iconSize);
        float Unit { get; set; }=1;
        float U(float px) => px*Unit;
        bool Compact => Touch>100;
        int Type(int px) => Mathf.CeilToInt(U(px));
        internal static string Count(long n) => n.ToString("N0",CultureInfo.InvariantCulture);
        static bool LongTotal(int amount) => amount>=100000;

        // TextGenerator measures proportional glyphs. Leave enough width
        // for nine tabular digits and both thousands separators as well.
        void FitTotal(Text label,float left,bool large)
        {
            var rect=label.rectTransform;
            rect.anchorMin=new Vector2(left,rect.anchorMin.y);
            label.resizeTextMaxSize=Mathf.Max(label.resizeTextMinSize,Type(large ? Theme.caption : Theme.body));
        }

        static PaperSurface Surface(Component target) => target.GetComponent<PaperSurface>();
        static RectTransform Face(Component target) => Surface(target).Face;

        static void Position(Transform target,float x,float y,float w,float h) =>
            Place(target,.5f,.5f,x,y,w,h);

        static RectTransform Relative(Transform parent,string name,float x0,float y0,float x1,float y1)
        {
            var box=Box(parent,name);
            box.anchorMin=new Vector2(x0,y0);
            box.anchorMax=new Vector2(x1,y1);
            box.offsetMin=box.offsetMax=Vector2.zero;
            return box;
        }

        Image Sheet(Transform parent,string name,PaperRole kind,float w,float h,bool overlay=false)
        {
            var image=stock.Make(parent,name,kind,false);
            Position(image.transform,0,0,w,h);
            // A value, explanation or caption cannot be pressed. Reserve elevation
            // and a dark seam for things the player can actually interact with.
            bool reading=kind==PaperRole.Card || kind==PaperRole.Chip;
            if (reading) Surface(image).edge=Surface(image).fill;
            if (overlay || reading) Surface(image).Style(atEdge:overlay,noShadow:reading);
            return image;
        }

        Image Picture(Transform parent,string name,Sprite sprite)
        {
            var image=Box(parent,name).gameObject.AddComponent<Image>();
            image.sprite=sprite;
            image.preserveAspect=true;
            image.raycastTarget=false;
            image.material=sprite==art.Tool("coin") ? stock.Print(2,Cheese400) :
                stock.Print(3,picture:Array.IndexOf(art.coats,sprite)>=0 ||
                sprite==art.Tool("crew_cookie") || sprite==art.Tool("crew_pepper") || sprite==art.Tool("calico") ?
                Illustration.Portrait : Illustration.Food);
            return image;
        }

        Image Draw(Transform parent,Sprite sprite,float x,float y,float w,float h,string name=null)
        {
            var picture=Picture(parent,name ?? sprite.name,sprite);
            Position(picture.transform,x,y,w,h);
            return picture;
        }

        Image Symbol(Transform parent,Sprite sprite,float x,float y,float size,Pigment accent=Cheese600)
        {
            var image=Draw(parent,sprite,x,y,size,size);
            // The yellow lock in the paper pin otherwise disappears under
            // the brown outline on small screens. Use the same die everywhere.
            image.material=stock.Print(2,sprite==Theme.padlock ? Cheese400 : accent);
            return image;
        }

        int PointSize(int points,float smallest=1)
        {
            float pixels=Mathf.Max(Theme.minimum*scale,points*pixelsPerPoint);
            int minPixels=Mathf.CeilToInt(pixels/smallest-.0001f);
            // TextGenerator truncates the product, including 48 × 0.3333333
            // at 640 × 360. Preserve the minimum in the final pixel raster.
            int floor=Mathf.Max(Mathf.CeilToInt(minPixels/scale),Type(Theme.minimum));
            if (floor*scale<minPixels) floor++;
            return floor;
        }

        BakeryText Caption(Transform parent,string words,int size,float x0,float y0,float x1,float y1,
            TextAnchor align=TextAnchor.MiddleCenter,bool bold=false,bool matchButton=false)
        {
            var text=Relative(parent,"Ink",x0,y0,x1,y1).gameObject.AddComponent<BakeryText>();
            text.font=Theme.typeface;
            // At phone scale a second synthetic stroke closes Jua's counters.
            // Keep the same face, size and tracking; only embolden above 22 px.
            text.fontStyle=bold && size>=Theme.title && size*Unit*scale>=Theme.smallButton ? FontStyle.Bold : FontStyle.Normal;
            text.Tracking=bold && size>=Theme.title ? Theme.tracking : 0;
            // Size for the most compressed frame of a press. UIKit points are
            // converted once here, never by checking a particular phone model.
            float smallest=matchButton || parent.GetComponentInParent<PaperButton>(true) ? Theme.pressScale : 1;
            int points=size>=Theme.title ? BakeryTheme.TitlePoints :
                size>=Theme.body ? BakeryTheme.BodyPoints : BakeryTheme.LabelPoints;
            text.MinimumPoints=points;
            int floor=PointSize(points,smallest);
            var actual=Mathf.Max(floor,Type(size));
            text.fontSize=actual;
            text.resizeTextForBestFit=true;
            text.resizeTextMinSize=floor;
            text.resizeTextMaxSize=actual;
            text.supportRichText=false;
            text.lineSpacing=Theme.leading;
            text.alignment=align;
            text.raycastTarget=false;
            text.color=Ink;
            text.text=words;
            return text;
        }

        Text Label(Transform parent,string words,int size,float x,float y,float w,float h,
            TextAnchor align=TextAnchor.MiddleCenter,bool bold=false,bool matchButton=false)
        {
            var label=Caption(parent,words,size,0,0,1,1,align,bold,matchButton);
            Position(label.transform,x,y,w,h);
            return label;
        }

        T ButtonOn<T>(Transform parent,string name,PaperRole role,UnityAction call,bool hud=false)
            where T : PaperButton
        {
            var image=stock.Make(parent,name,role,true);
            if (hud) Surface(image).Style(atEdge:true);
            var hit=image.gameObject.AddComponent<T>();
            hit.targetGraphic=image;
            hit.Contact=contact;
            hit.PressSound=ClickSound;
            hit.navigation=new Navigation {mode=Navigation.Mode.None};
            hit.transition=Selectable.Transition.None;
            var colours=hit.colors;
            colours.fadeDuration=0;
            hit.colors=colours;
            hit.onClick.AddListener(call);
            return hit;
        }

        PaperButton Key(Transform parent,string id,UnityAction click,float x,float y,float w,float h,
            string words=null,PaperRole role=PaperRole.Secondary,bool hud=false)
        {
            var hit=ButtonOn<PaperButton>(parent,id,role,click,hud);
            Position(hit.transform,x,y,Mathf.Max(w,Touch),Mathf.Max(h,Touch));
            if (words!=null) Caption(Face(hit),words,role==PaperRole.Tab || h<Theme.actionHeight ?
                Theme.smallButton : Theme.button,.06f,.07f,.94f,.93f,TextAnchor.MiddleCenter,role==PaperRole.Primary);
            return hit;
        }

        // Keep ink and the printed symbol on the moving face. When a finger target
        // is taller than the normal button, use that height for the icon.
        void WithSymbol(Button key,Sprite icon)
        {
            var face=Face(key);
            var label=face.GetComponentInChildren<Text>();
            if (!label) return;
            var size=((RectTransform)key.transform).sizeDelta;
            // Price and verb stay on one baseline, whether the quote is
            // blocked or ready. The ink matches the lock on a recipe card.
            if (icon==Theme.padlock)
            {
                float seal=Mathf.Max(U(BakeryTheme.Loaf),BakeryTheme.LockPoints*pixelsPerPoint/scale);
                float spaceForInk=size.x-U(BakeryTheme.ReadingInset)-seal-U(BakeryTheme.Tight);
                float words=Mathf.Min(spaceForInk,label.preferredWidth+U(BakeryTheme.Grid));
                Symbol(face,icon,-(words+U(BakeryTheme.Tight))*.5f,0,seal,Pigment.Cocoa600);
                Position(label.transform,(seal+U(BakeryTheme.Tight))*.5f,0,words,size.y*.86f);
                return;
            }
            // The 32-unit drawing otherwise shrinks to 14pt on a short phone,
            // less than the word it identifies. Preserve its silhouette and
            // leave the full text line free when the key is stacked.
            float d=Mathf.Max(U(BakeryTheme.KeyArt),BakeryTheme.KeyArtPoints*pixelsPerPoint/scale);
            float space=U(BakeryTheme.Related);
            bool standing=size.y>=U(BakeryTheme.SectionArt) && size.x<size.y*3;
            if (standing)
            {
                float top=size.y*.205f;
                Draw(face,icon,0,top,d,d,"Action picture");
                Position(label.transform,0,-top,size.x-U(BakeryTheme.ReadingInset),size.y*.38f);
            }
            else
            {
                float w=Mathf.Min(size.x-U(24)-d-space,label.preferredWidth+U(8));
                if (w<label.preferredWidth*.77f) return;
                Draw(face,icon,-(w+space)*.5f,0,d,d,"Action picture");
                Position(label.transform,(d+space)*.5f,0,w,size.y*.86f);
            }
        }

        Button Close(Transform parent,string name,UnityAction dismiss)
        {
            float s=Touch;
            var x=Key(parent,name,dismiss,0,0,s,s,null,PaperRole.Icon);
            Place(x.transform,1,1,-s/2-Theme.padding,-s/2-Theme.padding,s,s);
            Surface(x).Hint="닫기";
            Symbol(Face(x),art.Tool("close"),0,0,U(32),Cocoa600);
            return x;
        }

        void Selected(Component button,bool on,bool smallBadge=false)
        {
            bool tab=Surface(button).role==PaperRole.Tab;
            var fill=tab ? on ? Cheese400 : Cream200 : Cream100;
            Surface(button).Paint(fill,on);
            var face=Face(button);
            var current=face.Find("Chosen");
            if (current)
            {
                current.gameObject.SetActive(on);
                return;
            }
            if (!on) return;
            float d=U(smallBadge ? BakeryTheme.SmallCheck : BakeryTheme.Check);
            var badge=Sheet(face,"Chosen",PaperRole.Gauge,d,d);
            Surface(badge).Paint(Mint500);
            Surface(badge).Style(noShadow:true);
            // A full grid step of paper separates the mint backing from
            // the selection stroke, including on the smallest recipe card.
            float inset=d*.5f+U(BakeryTheme.Tight);
            if (tab)
            {
                // On a rounded end the top right corner is outside the
                // printed area. Keep the whole check within the capsule.
                float h=((RectTransform)button.transform).sizeDelta.y;
                float radius=h*.5f;
                inset=Mathf.Max(inset,radius-(radius-inset)/Mathf.Sqrt(2));
            }
            Place(badge.transform,1,1,-inset,-inset,d,d);
            Symbol(badge.transform,art.Tool("check"),0,0,.65f*d,Cocoa900);
        }

        void Disabled(Button button,string why)
        {
            Surface(button).Hint=why;
            button.interactable=false;
        }

        Image Gauge(Transform parent,string name,float x,float y,float w,float h,Pigment ink)
        {
            var gauge=Sheet(parent,name,PaperRole.Gauge,w,h);
            Surface(gauge).Paint(ink);
            Surface(gauge).Style(noShadow:true);
            Position(gauge.transform,x,y,w,h);
            return gauge;
        }

        static void Level(Image bar,float n,float width,float height)
        {
            n=Mathf.Clamp01(n);
            if (bar.gameObject.activeSelf!=(n>0)) bar.gameObject.SetActive(n>0);
            Place(bar.transform,0,.5f,n*width*.5f,0,n*width,height);
        }

        Image message;
        Text messageText, titleLine, hintLine, hiddenLabel, blockedNote;
        string previousNote;
        RectTransform receiptCoin;
        double spentAt;
        bool spending;

        // The card quotes and the wallet must agree even on the first frame.
        // Animate only the stamped coin, never a spendable intermediate total.
        void Budget(string note)
        {
            bool split=note.Length>0;
            float h=U(BakeryTheme.HeadingArt), y=FirstY-h*.5f;
            float d=U(BakeryTheme.KeyArt), gap=U(BakeryTheme.Tight);
            var wallet=Sheet(Leaf,"Available gold",PaperRole.Chip,1,h);
            var text=Label(wallet.transform,"보유 "+Count(Store.Cash)+"골드",Theme.body,0,0,Inner,TextRow);
            float pad=U(Theme.padding);
            // Jua's narrow '1' would otherwise shift a long total into the coin.
            int places=Count(Store.Cash).Length;
            float slots=places*BakeryText.DigitWidth(text.fontSize*scale)/scale;
            float amount=Mathf.Max(text.preferredWidth,slots+text.fontSize*4)+U(BakeryTheme.ReadingInset);
            float width=2*pad+d+gap+amount;
            Position(wallet.transform,split ? (width-Inner)*.5f : 0,y,width,h);
            Position(text.transform,(d+gap)*.5f,0,amount,TextRow);
            receiptCoin=Symbol(wallet.transform,art.Tool("coin"),(d-width)*.5f+pad,0,d,Cheese400).rectTransform;
            if (split)
                Label(Leaf,note,LongTotal(Store.Cash) ? Theme.caption : Theme.body,
                    (width+Gap)*.5f,y,Inner-width-Gap,TextRow,TextAnchor.MiddleRight);
        }

        void PurchaseNotice(string what,int price)
        {
            if (receiptCoin)
            {
                spentAt=noticeTime();
                spending=true;
                FinishDebit();
            }
            SetBalance(Store.Cash);
            Toast(what+"  -"+Count(price)+"골드");
        }

        void FinishDebit()
        {
            if (!spending || !receiptCoin) return;
            float t=Mathf.Clamp01((float)(noticeTime()-spentAt)/.28f);
            var p=receiptCoin.anchoredPosition;
            // Follow the token grid inside the capsule. Never move the label.
            p.y=Mathf.SmoothStep(U(BakeryTheme.Grid),-U(BakeryTheme.Grid),Mathf.Min(1,2*t))+
                Mathf.SmoothStep(0,U(BakeryTheme.Grid),Mathf.Max(0,2*t-1));
            receiptCoin.anchoredPosition=p;
            if (t>=1) spending=false;
        }

        readonly Func<double> noticeTime;
        const double NoticeSeconds=2, SettleSeconds=.16;
        CanvasGroup ghost;
        PaperSurface hintOwner, releasedHint;
        double expires;
        float noticeY;

        void ShowHint(PaperSurface owner,string words,bool keep)
        {
            // Another finger or a sale may already have replaced this hint.
            if (words!=null)
            {
                Toast(words,owner);
                if (ReadingQuote(owner)) SetBalance(Store.Cash);
            }
            else if (ReferenceEquals(hintOwner,owner))
            {
                if (!keep) { HideNotice(); return; }
                // A blocked tap or a hold at the threshold may be shorter
                // than one painted frame. Let the player read it on release.
                hintOwner=null;
                releasedHint=owner;
                expires=noticeTime()+NoticeSeconds;
            }
        }

        RectTransform raisedHeading;
        Vector2 headingPosition, headingSize;

        // Fit the message under a leading title if it cannot sit by its
        // side. The links and close button stay put during both messages.
        bool SplitHeading(ref float x,ref float y,ref float w,ref float h)
        {
            if (hintLine || !titleLine || titleLine.alignment!=TextAnchor.MiddleLeft ||
                titleLine.rectTransform.parent!=Leaf) return false;
            var box=titleLine.rectTransform;
            float note=U(BakeryTheme.Loaf);
            float upper=box.rect.height-note-U(BakeryTheme.Tight);
            if (upper<titleLine.preferredHeight) return false;
            // A long receipt may also use the space underneath the raised
            // section picture. Keep the whole title and the right-side keys.
            float extra=Mathf.Min(headingIndent,Mathf.Max(0,w-box.rect.width));
            float available=box.rect.width+extra;
            if (w>available)
            {
                float printable=available*(messageText.rectTransform.anchorMax.x-
                    messageText.rectTransform.anchorMin.x);
                if (printable<messageText.preferredWidth+U(BakeryTheme.Tight)) return false;
                w=available;
            }
            // Keep the gap to the first content row larger than the gap
            // within this title / notice pair. Never squeeze the title.
            float inset=Mathf.Min(U(BakeryTheme.Tight),upper-titleLine.preferredHeight);
            upper-=inset;
            raisedHeading=box;
            headingPosition=box.anchoredPosition;
            headingSize=box.sizeDelta;
            float shift=(box.rect.height-upper)*.5f;
            float bottom=headingPosition.y-box.rect.height*.5f;
            box.sizeDelta=new Vector2(headingSize.x,upper);
            box.anchoredPosition=headingPosition+Vector2.up*shift;
            x=headingPosition.x-(box.rect.width-w)*.5f-extra;
            y=Safe.sizeDelta.y*.5f+bottom+inset+note*.5f;
            h=note;
            return true;
        }

        void Toast(string words,PaperSurface owner=null)
        {
            HideNotice();
            hintOwner=owner;
            if (guestLine)
            {
                guestLine.Explain(owner,words);
                expires=noticeTime()+NoticeSeconds;
                return;
            }
            // Explain a blocked action or a held price choice in the existing
            // decision row. Closing the hint restores the comparison.
            if (owner && blockedNote && (owner.Inactive || page==Page.Deal && owner.role!=PaperRole.Icon))
            {
                previousNote=blockedNote.text;
                blockedNote.text=words;
                return;
            }
            if (!message)
            {
                message=Sheet(Safe,"Notice",PaperRole.Toast,0,0);
                Surface(message).Style(noShadow:true,alpha:.9f);
                messageText=Caption(message.transform,"",Theme.smallButton,.05f,.06f,.95f,.94f);
                messageText.color=Theme[Cream50];
                ghost=message.gameObject.AddComponent<CanvasGroup>();
                ghost.blocksRaycasts=false;
            }
            message.gameObject.SetActive(true);
            message.transform.SetAsLastSibling();
            messageText.enabled=true;
            messageText.text=words;
            float w=Mathf.Min(Safe.sizeDelta.x-2*Theme.padding,
                Mathf.Max(U(2*BakeryTheme.StandaloneLabel),messageText.preferredWidth*1.14f+2*Theme.padding));
            float h=U(Theme.touch);
            // The toast never sits across prices or buttons. If there is no
            // free row below a sheet, temporarily borrow its hint or heading.
            float x=0,y=ActionHeight+Gap+h*.5f+(Posing ? Theme.padding : 0);
            if (StreetOpen) y=h*.5f;
            if (sheet && !StreetOpen && !Posing)
            {
                float space=(Safe.sizeDelta.y-PanelH)*.5f;
                y=h*.5f;
                var slot=hintLine ? hintLine : titleLine;
                // Prefer the unused end of a leading title. The title's rect
                // already excludes every header key, even before a canvas pass.
                // Repeat-tap feedback belongs beside the open bill. Keep it in
                // the hint row even when a tablet has room under the panel.
                bool byBill=(page==Page.Deal || page==Page.Plan) && hintLine;
                if (!byBill && space<h+Gap && titleLine && titleLine.alignment==TextAnchor.MiddleLeft &&
                    titleLine.rectTransform.parent==Leaf &&
                    titleLine.preferredWidth+U(BakeryTheme.ReadingInset)+w<=titleLine.rectTransform.rect.width)
                {
                    var box=titleLine.rectTransform;
                    x=box.anchoredPosition.x+(box.rect.width-w)*.5f;
                    y=Safe.sizeDelta.y*.5f+box.anchoredPosition.y;
                    h=Mathf.Min(U(BakeryTheme.Loaf),box.rect.height);
                }
                else if (slot && (byBill || space<h+Gap && !SplitHeading(ref x,ref y,ref w,ref h)))
                {
                    hiddenLabel=slot;
                    var box=slot.rectTransform;
                    x=box.anchoredPosition.x;
                    y=Safe.sizeDelta.y*.5f+box.anchoredPosition.y;
                    float available=box.rect.width;
                    if (slot==titleLine && w>available)
                    {
                        // A centred, short title may have much less room than
                        // the purchase reminder. Reclaim only vacant header
                        // space; never draw over a tab or a close control.
                        float left=-Inner*.5f,right=Inner*.5f;
                        foreach (var key in sheet.GetComponentsInChildren<Selectable>())
                        {
                            var rect=(RectTransform)key.transform;
                            // Close is anchored to the top right. Compare in panel
                            // coordinates even before the next Canvas rebuild.
                            if (rect.parent!=Leaf) continue;
                            var center=(Vector2)rect.localPosition+rect.rect.center;
                            if (Mathf.Abs(center.y-box.anchoredPosition.y)>(rect.rect.height+box.rect.height)*.5f) continue;
                            float edge=rect.rect.width*.5f+Gap;
                            if (center.x<x) left=Mathf.Max(left,center.x+edge);
                            else right=Mathf.Min(right,center.x-edge);
                        }
                        if (right-left>available)
                        {
                            available=right-left;
                            float half=Mathf.Min(available,w)*.5f;
                            x=Mathf.Clamp(x,left+half,right-half);
                        }
                    }
                    w=Mathf.Min(available,w);
                    h=Mathf.Min(U(BakeryTheme.Loaf),box.rect.height+Gap*.6f);
                    slot.gameObject.SetActive(false);
                }
            }
            // An order or investment hold may start after DrawBakery.
            // Reserve both guest pictures, even with the clock paused.
            bool quote=ReadingQuote(owner) && Store.Continuous && !sheet;
            if (quote) w=Mathf.Min(w,QueueStart-Gap-ToolLane);
            Place(message.transform,.5f,0,x,y,w,h);
            if (quote) DrawCards(null);
            ghost.alpha=1;
            noticeY=y;
            expires=noticeTime()+NoticeSeconds;
        }

        void HideNotice()
        {
            investmentReceipt=null;
            if (guestLine) guestLine.Restore();
            if (previousNote!=null && blockedNote) blockedNote.text=previousNote;
            previousNote=null;
            if (message) message.gameObject.SetActive(false);
            if (raisedHeading)
            {
                raisedHeading.anchoredPosition=headingPosition;
                raisedHeading.sizeDelta=headingSize;
            }
            raisedHeading=null;
            if (hiddenLabel) hiddenLabel.gameObject.SetActive(true);
            hiddenLabel=null;
            hintOwner=null;
            releasedHint=null;
        }

        void UpdateNotice()
        {
            FinishDebit();
            if (hintOwner) return;
            if (previousNote!=null || guestLine && guestLine.Reading)
            {
                if (noticeTime()>=expires) HideNotice();
                return;
            }
            if (!message || !message.gameObject.activeSelf) return;
            double elapsed=noticeTime()-expires;
            if (elapsed<0) return;
            if (elapsed>=SettleSeconds) { HideNotice(); return; }

            // Keep ink and paper together. With 90% cocoa on a white scene a
            // full alpha fade would cross 4.5:1. Finish with a short lift and
            // remove both in one frame, leaving a borrowed heading in place.
            float t=Mathf.SmoothStep(0,1,(float)(elapsed/SettleSeconds));
            ghost.alpha=1-.02f*t;
            if (!sheet)
            {
                var box=message.rectTransform;
                box.anchoredPosition=new Vector2(box.anchoredPosition.x,noticeY+U(8)*t);
            }
        }
    }
}
