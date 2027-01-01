#if !UNITY_EDITOR && (UNITY_STANDALONE_LINUX || (UNITY_IOS && BAKERY_SIMULATOR_REVIEW))
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace CheeseCat.Atelier
{
    // Only in the Linux QA player and a dedicated simulator export. Take lossless,
    // whole-window prints along the actual input path, paired with the same scene
    // without letters. Both sizes must cover the same named states, in the same order.
    public sealed partial class WorkshopEntry
    {
        bool uiReview,storePaper;

        // Give the two displays the same instant. ReadPixels, PNG encoding,
        // paper measurements and time waiting for the GPU are not play time.
        // Ordinary launches and real-time recordings still use Unity's clock.
        double reviewTime;
        partial void ConfigureNoticeClock(ref Func<double> read)
        {
            read=()=>uiReview ? reviewTime : Time.unscaledTimeAsDouble;
        }

        partial void AdvanceReviewTime(float dt)
        {
            if (uiReview) reviewTime+=dt;
        }
        string measure,metrics;
        int skipped;

        const string LiveFloor="direct-floor",SecondFloor="hud-floor";
        const string LiveMenu="live-menu-check", CachedMenu="cached-menu-check";
        Color32[] renderedRoom;
        void CompareMenu(string label)
        {
            // Both reads happen at the end of the frame. Detect a flipped,
            // missing or incorrectly gamma-corrected backdrop on the actual GPU.
            if (label==LiveMenu || label==LiveFloor)
            {
                renderedRoom=frame.GetPixels32();
                return;
            }
            var cached=frame.GetPixels32();
            int drift=0;
            for (int i=0;i<cached.Length;i++)
            {
                var x=renderedRoom[i];
                var y=cached[i];
                if (Math.Abs(x.r-y.r)>5 || Math.Abs(x.g-y.g)>5 || Math.Abs(x.b-y.b)>5) drift++;
            }
            string key=label==CachedMenu ? "menu" : "shift";
            bool matches=drift<cached.Length/100;
            Debug.Log($"Bakery {key} {Screen.width} changed={drift}/{cached.Length} "+
                $"api={SystemInfo.graphicsDeviceType} live={kitchenView!=null} menu={still!=null}");
            if (!matches)
            {
                // Keep both ends of the comparison on failure. No real saves
                // or physical-device builds enter this isolated capture path.
                File.WriteAllBytes(Path.Combine(captures,key+"-actual.png"),frame.EncodeToPNG());
                frame.SetPixels32(renderedRoom);
                frame.Apply(false);
                File.WriteAllBytes(Path.Combine(captures,key+"-baseline.png"),frame.EncodeToPNG());
            }
            renderedRoom=null;
            Need(matches,key+" changed the kitchen");
        }
        readonly HashSet<string> gallery=new HashSet<string>();
        const string Header="file\tpage\twidth\theight\tsafeLeft\tsafeBottom\tsafeRight\tsafeTop\tscale\tdensity\tcontrols\tminTouchPt\tgap\tminText\tprimaries\tlabels\tpanels\tdialogues\tcards\tselected\tsurfaces\tart\tclose\tcontacts\tskins\tcontrast\tweakest\n";
        string Proof => Path.Combine(captures,"screens.tsv");

        // Skip *rendering* only intermediate simulation steps in the high-resolution
        // gallery. Every input, clock tick, motion check and order still runs.
        bool NeedRenderedStep()
        {
            if (inStoreCheck || sharing || lessonRun && lessons.Step>=Lesson.Pot || day.Settling || ++skipped%25==0) return true;
            // ForceUpdateCanvases cannot supply a sorting depth to a newly
            // enabled graphic. Render it once before offering it to the raycaster.
            if (hud.Safe.GetComponentsInChildren<Selectable>().Any(b=>b.targetGraphic && b.targetGraphic.depth<0))
                return true;
            if (queueRun || lessonRun || investRun || bubbleRun) return false;
            if (First && (!fanCaptured && day.CanFan && day.Elapsed>=day.BakeMs/2 ||
                !warningChecked && day.Phase==Service.Baking && day.RemainingMs<=500)) return true;
            return !burntChecked && day.Phase==Service.Baking && day.Heat==BakeGrade.Burnt ||
                day.Phase==Service.Serving && day.Elapsed>=820 && !handed.Contains(day.Ticket.Id);
        }

        void SaveFrame(string folder,string label,bool paired=false)
        {
            if (uiReview)
            {
                Need(measure==null,"Unfinished frame "+measure);
                string prefix=folder==captures ? "" : Path.GetFileName(folder)+"/";
                measure=prefix+label+".png";
                storePaper=paired;
                Need(gallery.Add(measure),"Repeated screen "+measure);
                CheckVisibleHud(hud.PixelDensity);
                metrics=MeasureLayout();
            }
            File.WriteAllBytes(Path.Combine(folder,label+".png"),frame.EncodeToPNG());
        }

        readonly HashSet<char> checkedLetters=new HashSet<char>();
        static bool IsSymbol(char c) => char.IsSurrogate(c) || c=='\ufe0f' || c=='\u20e3' ||
            c>='\u2600' && c<='\u27bf' || c>='\u2b00' && c<='\u2bff';

        // Verify the rendered nine-slice. A correct role on a prefab does not
        // detect a swapped sprite or a wrong pixels-per-unit override.
        void CheckPaper(PaperSurface paper)
        {
            var theme=art.theme;
            var size=((RectTransform)paper.transform).rect.size;
            float limit=.5f*Mathf.Min(size.x,size.y);
            bool panel=paper.role==PaperRole.Panel || paper.role==PaperRole.Dialogue;
            bool card=paper.role==PaperRole.Card;
            bool capsule=paper.role==PaperRole.Tab || paper.role==PaperRole.Chip || paper.role==PaperRole.Gauge;
            float radius=capsule ? limit : hud.PaperScale*(panel ? theme.panelRadius : card ? theme.cardRadius : theme.buttonRadius);
            float stroke=paper.role==PaperRole.Toast || paper.role==PaperRole.Gauge ? 0 :
                hud.PaperScale*(paper.Chosen ? theme.chosenEdge : panel ? theme.panelEdge : theme.cardEdge);
            void Slice(Image layer,float inset)
            {
                Need(layer.enabled && layer.sprite && layer.type==Image.Type.Sliced && layer.hasBorder &&
                    layer.sprite.texture==theme.capsule.texture && layer.sprite.border.x==layer.sprite.border.w &&
                    Mathf.Approximately(layer.sprite.border.x/layer.pixelsPerUnitMultiplier,
                        Mathf.Max(.5f,Mathf.Min(radius,limit)-inset)), "Wrong corner on "+paper.name);
            }
            Need(Mathf.Approximately(paper.Radius,radius) && Mathf.Approximately(paper.Thickness,stroke),"Style on "+paper.name);
            // Check the text quads while the button is down as well as at rest.
            if (paper.role==PaperRole.Chip && paper.Face.Find("Toggle") is RectTransform track)
            {
                bool village=paper.name=="Mute music";
                int outlet=paper.name=="Auto ship 0" ? 0 : paper.name=="Auto ship 1" ? 1 : -1;
                Need(outlet>=0 || village || paper.name=="Switch sound","Unexpected switch "+paper.name);
                bool on=outlet>=0 ? owner.Store.AutoShip(outlet) : village ? !music.Mix.Muted : audible;
                bool waiting=outlet>=0 && on && (!owner.Store.Automatic || owner.Store.Goal(owner.Store.Contract(outlet).Bread)==0);
                string text=outlet<0 ? on ? "켜짐" : "꺼짐" : waiting ? "자동 대기" : on ? "자동 켜짐" : "자동 꺼짐";
                var state=paper.Face.Find("State").GetComponent<Text>();
                var knob=(RectTransform)track.Find("Knob");
                float travel=(theme.toggleWidth-theme.toggleHeight)*.5f*hud.PaperScale;
                Need(state.isActiveAndEnabled && state.text==text &&
                    (outlet>=0 || paper.Face.GetComponentsInChildren<Text>().Any(t=>t.text==(village ? "마을 음악" : "전체 소리"))) &&
                    Mathf.Abs(knob.anchoredPosition.x-(on ? travel : -travel))<.01f &&
                    ((Color32)track.GetComponent<PaperSurface>().Ground.color).Equals(theme[on ? Pigment.Mint500 : Pigment.Cocoa300]) &&
                    ((Color32)knob.GetComponent<PaperSurface>().Ground.color).Equals(theme[Pigment.Cream50]),
                    "Switch text, thumb or ink disagrees with saved setting on "+measure+" "+paper.name);
                var bounds=BoundsOf(paper.Face);
                float gutter=theme.gap*paper.Face.lossyScale.x;
                var rail=BoundsOf(track);
                Need(rail.xMax<=bounds.xMax-gutter+.1f && rail.xMin>=bounds.xMin+gutter-.1f &&
                    rail.yMin>bounds.yMin && rail.yMax<bounds.yMax,"Switch touches edge on "+measure+" "+paper.name);
                foreach (var label in paper.Face.GetComponentsInChildren<Text>())
                    foreach (var glyph in PrintedQuads(label))
                        if (glyph.width>0 && glyph.height>0)
                            Need(glyph.xMin>=bounds.xMin+gutter*.5f && !glyph.Overlaps(rail),
                                "Switch covers text or touches edge on "+measure+" "+paper.name);
            }
            // A switch has a stationary, transparent hit target. Its track
            // and grip are both visible nine-slices, checked separately.
            if (!paper.Ground.enabled)
            {
                Need(!paper.Pressed && paper.role==PaperRole.Chip && !paper.Rim.enabled &&
                    paper.Face.Find("Toggle/Knob") && paper.Face.Find("Toggle").GetComponent<PaperSurface>(),
                    "Invisible surface on "+paper.name);
                return;
            }
            if (stroke>0) Slice(paper.Rim,0);
            Slice(paper.Ground,stroke);
            bool covered=(panel || card) && paper.Ground.color.a==1 && limit>=radius &&
                stroke+paper.Drop<radius;
            Need(paper.Ground.fillCenter && paper.Rim.fillCenter!=covered &&
                paper.Shadow.fillCenter!=covered,"Wrong paper coverage on "+measure+" "+paper.name);
            if (paper.Chosen)
                Need(((Color32)paper.Rim.color).Equals(theme.Tint(Pigment.Cheese600,paper.Rim.color.a)),
                    "Selection border on "+paper.name);
            if (panel)
                Need(paper.fill==Pigment.Cream50 && paper.edge==Pigment.Cocoa300,"Panel ink on "+paper.name);
            if (paper.name=="Price -1" || paper.name=="Price 0" || paper.name=="Price 1")
                Need(card && paper.fill==Pigment.Cream100,"Quick prices use the same paper as the recipe cards");
            // A link must not acquire the appearance of a selected option
            // when a narrow screen reserves more room for the finger.
            if (paper.role==PaperRole.Tab)
                Need(paper.name=="Order target" ||
                    paper.name.StartsWith("Duty ",StringComparison.Ordinal) ||
                    paper.name.StartsWith("Slot ",StringComparison.Ordinal),
                    "Navigation or action rendered as a choice on "+measure+" / "+paper.name);
            if (paper.name=="Post menu" || paper.name=="Post goals")
                Need(paper.role==(paper.Inactive ? PaperRole.Secondary : PaperRole.Primary),
                    "Menu confirmation is missing its action style on "+measure);
            if (paper.Inactive && !paper.Chosen && (paper.role==PaperRole.Primary || paper.role==PaperRole.Secondary))
                Need(!paper.Shadow.enabled && ((Color32)paper.Rim.color).Equals(theme.Tint(Pigment.Cocoa300,paper.Rim.color.a)),
                    "Inactive action has a raised or highlighted edge on "+measure+" "+paper.name);
            if (paper.name is "Confirm growth" or "Invest now" or "Buy equipment" or "Learn" or "Apply style")
            {
                var seal=paper.Face.GetComponentsInChildren<Image>().SingleOrDefault(i=>i.sprite==theme.padlock);
                Need(paper.Inactive==(bool)seal && (!paper.Inactive ||
                    paper.role==PaperRole.Secondary && !string.IsNullOrEmpty(paper.Hint)),
                    "Blocked payment must have a lock and a reason on "+measure+" "+paper.name);
                if (seal)
                    foreach (var label in paper.Face.GetComponentsInChildren<Text>())
                        foreach (var glyph in PrintedQuads(label))
                            if (glyph.width>0 && glyph.height>0)
                                Need(!glyph.Overlaps(BoundsOf(seal)),"Payment lock covers "+label.text+" on "+measure);
            }
            if (paper.name.StartsWith("Quantity ",StringComparison.Ordinal))
            {
                var labels=paper.Face.GetComponentsInChildren<Text>();
                var cost=labels.SingleOrDefault(t=>t.text.EndsWith("골드",StringComparison.Ordinal) || t.text=="무료");
                var padlock=paper.Face.GetComponentsInChildren<Image>().SingleOrDefault(i=>i.sprite==theme.padlock);
                Need(card && paper.Inactive==(bool)padlock && (paper.Inactive || cost) &&
                    labels.Any(t=>t.text==paper.name.Substring("Quantity ".Length)+"개"),
                    "Size, total or lock missing on "+measure+" "+paper.name);
                if (padlock)
                    foreach (var label in labels)
                        foreach (var glyph in PrintedQuads(label))
                            if (glyph.width>0 && glyph.height>0)
                                Need(!glyph.Overlaps(BoundsOf(padlock)),"Lock covers "+label.text+" on "+measure);
            }
            bool choice=paper.role==PaperRole.Tab && paper.name.StartsWith("Duty ",StringComparison.Ordinal);
            if (choice && !paper.Inactive)
                Need(paper.fill==(paper.Chosen ? Pigment.Cheese400 : Pigment.Cream200),"Selection colour on "+paper.name);
            bool trial=paper.name=="Try prior" || paper.name=="Try demand" ||
                paper.name=="Try budget" || paper.name=="Try order" ||
                paper.name=="Try menu price" || paper.name=="Compare bread" || paper.name=="Try dispatch goal";
            if (paper.name=="Try dispatch goal")
            {
                var labels=paper.Face.GetComponentsInChildren<Text>();
                Need(!paper.Chosen && labels.Length==1 &&
                    (labels[0].text=="되돌리기" || labels[0].text.EndsWith("개 보기",StringComparison.Ordinal)),
                    "A dispatch preview must remain an action on "+measure);
            }
            if (trial) Need(!paper.Chosen && paper.role==PaperRole.Secondary && paper.fill==Pigment.Cream100,
                "Wrong preview key on "+measure+" "+paper.name);
            if (card || choice || trial)
            {
                var check=paper.Face.Find("Chosen");
                Need(paper.Chosen==(check && check.gameObject.activeInHierarchy) && (!paper.Chosen ||
                    check.GetComponent<PaperSurface>().fill==Pigment.Mint500 &&
                    check.GetComponentsInChildren<Image>().Any(i=>i.sprite==art.Tool("check"))),
                    "Selection badge on "+paper.name);
                if (paper.Chosen)
                {
                    // The check sprite is smaller than its mint backing. Measure
                    // the full backing against the rendered text, even mid-press.
                    var badge=BoundsOf(check);
                    var bounds=BoundsOf(paper.Face);
                    float inset=BakeryTheme.Tight*hud.PaperScale*paper.Face.lossyScale.x;
                    Need(Mathf.Min(bounds.xMax-badge.xMax,bounds.yMax-badge.yMax)+.1f>=inset,
                        "Selection crowds the rim on "+measure+" "+paper.name);
                    foreach (var label in paper.GetComponentsInChildren<Text>())
                        if (label.isActiveAndEnabled)
                            foreach (var glyph in PrintedQuads(label))
                                if (glyph.width>0 && glyph.height>0)
                                    Need(!glyph.Overlaps(badge),"Selection covers "+label.text+" on "+measure);
                    var portrait=paper.Face.Find("Portrait");
                    if (portrait)
                        Need(!BoundsOf(portrait).Overlaps(badge),"Selection covers "+paper.name+" on "+measure);
                }
            }
            if (paper.Pressed)
            {
                Need(paper.Ground.enabled && Mathf.Approximately(paper.Ground.color.a,1) &&
                    Mathf.Approximately(paper.Face.localScale.x,theme.pressScale) &&
                    Mathf.Approximately(paper.Face.localScale.y,theme.pressScale) &&
                    (!paper.Shadow.enabled || Mathf.Approximately(paper.Drop,theme.pressedDrop)),
                    "Pressed paper on "+measure+" "+paper.name);
                Need(Relative(paper.Ground.color)<Relative(theme[paper.Inactive ? Pigment.Cream200 : paper.fill]),
                    "No darker ink on "+paper.name);
            }
            if (paper.Shadow.enabled)
                Need(paper.Drop>0 && paper.Shadow.rectTransform.anchoredPosition.y<0 && !paper.Inactive,
                    "Unexpected shadow on "+paper.name);
        }

        // Check a shop with deliveries against both contracts, and a sale
        // against the receipt rather than the tag currently on the shelf.
        void CheckLedger(PaperSurface[] surfaces)
        {
            var store=owner.Store;
            var menu=ShopMenu.All.Where(r=>store.Known(r.Id)).ToArray();
            var cards=surfaces.Where(p=>p.role==PaperRole.Card).OrderBy(p=>BoundsOf(p).center.x).ToArray();
            Need(cards.Length>0 && cards.Length<=3,"Missing ledger cards on "+measure);
            int first=Array.FindIndex(menu,r=>"Details "+r.Id==cards[0].name);
            Need(first>=0 && first%3==0 && cards.Length==Math.Min(3,menu.Length-first),
                "Skipped loaf on "+measure);
            var sheet=BoundsOf(cards[0].transform.parent);
            Need(Mathf.Abs((BoundsOf(cards[0]).xMin+BoundsOf(cards[cards.Length-1]).xMax)*.5f-
                sheet.center.x)<1,"Off-centre ledger on "+measure);
            for (int n=0;n<cards.Length;n++)
            {
                var card=cards[n];
                var recipe=menu[first+n];
                var id=recipe.Id;
                int shipped=store.OutletCount(id);
                int sold=store.Sold(id)-shipped;
                var labels=card.Face.GetComponentsInChildren<Text>();
                string quantity=shipped==0 ? $"판매 {sold}개" : $"매장 {sold}   납품 {shipped}";
                string detail=store.Completed==store.Guests ?
                    $"매출 {ShopHud.Count(store.Revenue(id))}" : $"남은 주문 {store.Demand(id)}";
                Need(card.name=="Details "+id && card.Chosen==(id==store.Featured.Id) &&
                    labels.Length==4 && labels[0].text==recipe.Name &&
                    labels[1].text==ShopHud.Count(store.Price(id)) && labels[2].text==quantity &&
                    labels[3].text==$"진열 {store.Stock(id)}   {detail}","Ledger columns on "+measure+" / "+id);
                var drawings=card.Face.GetComponentsInChildren<Image>();
                var loaf=BoundsOf(drawings.Single(i=>i.sprite==art.RecipePicture(id)));
                var coin=BoundsOf(drawings.Single(i=>i.sprite==art.Tool("coin")));
                var name=BoundsOf(labels[0]);
                Need(loaf.width>=BakeryTheme.KeyArtPoints*hud.PixelDensity && loaf.xMax<name.xMin &&
                    coin.xMin>loaf.xMax && coin.xMax<BoundsOf(labels[1]).xMin &&
                    Mathf.Abs((loaf.xMin+name.xMax)*.5f-BoundsOf(card).center.x)<1 &&
                    BoundsOf(labels[2]).yMax<loaf.yMin,"Misaligned ledger head on "+measure+" / "+id);
            }
            if (store.Transfer.active)
                Need(Says($"이전 매출 {ShopHud.Count(store.Transfer.sales)} 포함   ·   빵별 기록은 이관 후부터예요."),
                    "Previous sales need a separate scope");
        }

        void CheckPreviewControls(Selectable[] buttons,bool price)
        {
            // Use actual hit rectangles, including the two disabled states.
            // The heading may offer a trial, but must not shift either row.
            Selectable Find(string id) => buttons.Single(b=>b.name==id);
            var track=(PaperTrack)Find(price ? "Selling price" : "Target stock");
            var less=Find(price ? "Cheaper" : "Fewer loaves");
            var more=Find(price ? "Dearer" : "More loaves");
            var cancel=Find(price ? "Undo price" : "Keep target");
            var apply=Find(price ? "Apply price" : "Set target");
            var rail=BoundsOf(track);
            var left=BoundsOf(less);
            var right=BoundsOf(more);
            var back=BoundsOf(cancel);
            var save=BoundsOf(apply);
            bool Close(float a,float b) => Mathf.Abs(a-b)<.5f;
            Need(Close(left.center.y,rail.center.y) && Close(right.center.y,rail.center.y) &&
                Close(left.width,right.width) && Close(rail.xMin-left.xMax,right.xMin-rail.xMax) &&
                Close(back.xMin,left.xMin) && Close(save.xMax,right.xMax) &&
                Close(back.width,save.width) && Close(back.center.y,save.center.y) &&
                Close(rail.center.x,.5f*(back.xMax+save.xMin)),"Drifting preview grid on "+measure);
            Need(less.IsInteractable()==(track.value>track.minValue) &&
                more.IsInteractable()==(track.value<track.maxValue),"Step past the stop on "+measure);
            bool pending=apply.IsInteractable();
            var action=apply.GetComponentInChildren<Text>().text;
            Need(cancel.IsInteractable() && cancel.GetComponentInChildren<Text>().text==(pending ? "취소" : "돌아가기") &&
                (pending ? action.Contains(price ? "골드" : Mathf.RoundToInt(track.value)+"개") :
                    action=="변경 없음"),"Action disagrees with preview on "+measure);
        }

        void CheckReview(PaperSurface[] surfaces)
        {
            var r=owner.Store.Yesterday;
            var price=surfaces.SingleOrDefault(p=>p.name=="Review price");
            var goal=surfaces.SingleOrDefault(p=>p.name=="Review stock");
            var cards=surfaces.Where(p=>p.role==PaperRole.Card).OrderBy(p=>BoundsOf(p).center.x).ToArray();
            if (surfaces.Any(p=>p.name=="Back to orders"))
            {
                Need(!price && !goal && cards.Length==2 && cards[0].name=="Day income" &&
                    cards[1].name=="Day expense","Mixed order controls into the statement on "+measure);
                foreach (var entry in cards)
                {
                    var emblem=entry.GetComponentsInChildren<Image>().Single(i=>i.name=="Statement heading");
                    var heading=entry.GetComponentsInChildren<Text>()[0];
                    var icon=BoundsOf(emblem);
                    Need(icon.xMax<BoundsOf(heading).xMin &&
                        Mathf.Abs((icon.xMin+BoundsOf(heading).xMax)*.5f-BoundsOf(entry).center.x)<1,
                        "Statement label drift on "+measure);
                }
                var basket=hud.Safe.GetComponentsInChildren<Image>().Single(i=>i.name=="Opening basket");
                var count=hud.Safe.GetComponentsInChildren<Text>().Single(t=>t.text.StartsWith("오늘로 넘긴 빵"));
                Need(BoundsOf(basket).xMax<BoundsOf(count).xMin &&
                    BoundsOf(count).yMin>BoundsOf(surfaces.Single(p=>p.name=="Back to orders")).yMax &&
                    count.color==(Color)art.theme[Pigment.Cocoa900],"Lost opening stock on "+measure);
                return;
            }
            Need((price!=null)==(r.priceMiss!=Bread.None) && (goal!=null)==(r.stockMiss!=Bread.None),
                "Missing or invented ticket in the report on "+measure);
            Need(cards.Length==(price && goal ? 2 : 1),"Repeated an empty cause on "+measure);
            foreach (var card in cards)
            {
                var key=card.name=="예산 초과" ? price : card.name=="품절" ? goal :
                    surfaces.Single(p=>p.name=="Back to policy");
                Need(key && Mathf.Abs(BoundsOf(card).center.x-BoundsOf(key).center.x)<1 &&
                    BoundsOf(card).yMin>BoundsOf(key).yMax,"Review action under the wrong ticket on "+measure);
                if (cards.Length!=1) continue;
                var labels=card.GetComponentsInChildren<Text>();
                var picture=card.GetComponentsInChildren<Image>().Single(i=>i.name=="Review picture");
                var icon=BoundsOf(picture);
                Need(labels.Length==3 && icon.width>=BakeryTheme.KeyArtPoints*hud.PixelDensity &&
                    labels.All(t=>BoundsOf(t).xMin>icon.xMax &&
                        Mathf.Abs((icon.xMin+BoundsOf(t).xMax)*.5f-BoundsOf(card).center.x)<1),
                    "Review left the loaf behind on "+measure);
            }
        }

        void CheckVisitGoals(PaperSurface[] surfaces)
        {
            var goals=surfaces.Where(p=>p.role==PaperRole.Card && p.transform.Find("Goal"))
                .OrderBy(p=>BoundsOf(p).center.x).ToArray();
            Need(goals.Length==3,"Missing daily card on "+measure);
            var names=new[]{"진열한 빵","판매한 빵","매출"};
            var store=owner.Store;
            var v=store.Visits;
            var progress=new[]{$"{v.displayed} / {VisitBook.Trays}개",$"{v.sold} / {VisitBook.Orders}개",
                $"{v.revenue} / {VisitBook.Earnings}골드"};
            var pictures=new[]{art.Tool("basket"),art.RecipePicture(store.Featured.Id),art.Tool("coin")};
            var text=hud.Safe.GetComponentsInChildren<Text>().Single(t=>t.name=="Day reward");
            var receipt=PrintedQuads(text).Where(q=>q.width>0 && q.height>0).ToArray();
            var cardWeek=surfaces.Single(p=>p.name=="Market day");
            var market=BoundsOf(cardWeek);
            var loaf=cardWeek.GetComponentsInChildren<Image>().Single(p=>p.name=="Market loaf");
            var food=BoundsOf(loaf);
            var weekly=cardWeek.GetComponentsInChildren<Text>()
                .SelectMany(t=>PrintedQuads(t)).Where(q=>q.width>0 && q.height>0).ToArray();
            float lead=weekly.Min(r=>r.xMin)-food.xMax;
            float shift=(food.xMin+weekly.Max(r=>r.xMax))*.5f-market.center.x;
            Need(loaf.sprite==art.RecipePicture(v.Request) && !loaf.raycastTarget && lead>0 &&
                lead<food.width*.8f && Mathf.Abs(shift)<food.width*.3f,
                $"Weekly order detached on {measure} ({lead:F1} gap, {shift:F1} offset)");
            Need(receipt.Length>0 && receipt.Min(r=>r.yMin)>market.yMax,
                "Daily reward touches weekly orders on "+measure);
            for (int i=0;i<goals.Length;i++)
            {
                var card=goals[i];
                var picture=card.GetComponentsInChildren<Image>().SingleOrDefault(x=>x.name=="Choice");
                Need(picture && picture.isActiveAndEnabled && picture.color.a>0 && !picture.raycastTarget &&
                    picture.sprite==pictures[i],"Missing daily picture on "+measure+" / "+names[i]);
                var labels=card.GetComponentsInChildren<Text>();
                Need(labels.Length==2 && labels[0].text==names[i] && labels[1].text==progress[i],
                    "Daily label or amount is detached on "+measure);
                var bar=BoundsOf(card.transform.Find("Goal"));
                Need(bar.yMin-receipt.Max(r=>r.yMax)>=bar.height*.5f,
                    "Daily progress touches the reward on "+measure+" / "+names[i]);
                foreach (var mark in PrintedQuads(labels[1]))
                    if (mark.width>0 && mark.height>0)
                        Need(mark.yMin>bar.yMax,"Daily amount touches the progress bar on "+measure+" / "+names[i]);
            }
        }

        // A clipped or missing price can leave the same number of labels
        // on the card. Check what each visible recipe actually tells the player.
        void CheckRecipes(PaperSurface[] surfaces)
        {
            string page=hud.ActivePage;
            if (page!="Book" && page!="Menu" && page!="Prepare" && page!="PickBread" && page!="Supply") return;
            var store=owner.Store;
            var cards=surfaces.Where(p=>p.role==PaperRole.Card).ToArray();
            Need(cards.Length>0,"No recipe cards on "+measure);
            if (page=="Supply" && cards.Length==1)
                Need(Says("첫 재료비") && Says("최대 판매") && Says("다 팔면 이익") &&
                    Says("목표 0개") && Says("목표 1개"),"Missing refill columns on "+measure);
            foreach (var card in cards)
            {
                string prefix=page=="PickBread" ? "Choose " : "Recipe ";
                var r=ShopMenu.All.Single(recipe=>card.name==prefix+recipe.Id);
                var artOnCard=card.Face.GetComponentsInChildren<Image>();
                var labels=card.Face.GetComponentsInChildren<Text>();
                var coin=artOnCard.SingleOrDefault(i=>i.sprite==art.Tool("coin"));
                bool hidden=r.Hidden && !store.Known(r.Id);
                Need(labels.Length==2 && labels[0].text==(hidden ? "숨은 레시피" : r.Name),
                    "Wrong recipe on "+card.name);
                string words=labels[1].text;
                if (hidden)
                {
                    Need(!coin && words==(r.Id==Bread.Pudding ? "우유 힌트" : "밀가루 힌트") &&
                        artOnCard.Any(i=>i.sprite==art.Tool("star")),
                        "Disclosed a hidden recipe on "+measure);
                    continue;
                }
                if (page=="Prepare" && owner.CanPrepare && store.Known(r.Id) && store.Space==0)
                {
                    int display=store.Stock(r.Id);
                    Need(!coin && !card.Chosen && !card.GetComponent<Button>().interactable &&
                        words==(display>0 ? $"진열 중 {display}개" : "진열 없음"),
                        "Full case offered a tray on "+card.name);
                    continue;
                }
                if (!store.Available(r.Id))
                {
                    var seal=artOnCard.SingleOrDefault(i=>i.sprite==art.theme.padlock);
                    Need(!coin && seal && seal.isActiveAndEnabled && seal.color.a>0 &&
                        words=="수업 "+ShopHud.Count(r.UnlockCost)+"골드" &&
                        BoundsOf(seal).xMax<=BoundsOf(labels[1]).xMin+.1f &&
                        Mathf.Abs(BoundsOf(seal).center.y-BoundsOf(labels[1]).center.y)<1,
                        "Unlock price or lock separated from price on "+card.name);
                    continue;
                }
                Need(coin && coin.isActiveAndEnabled && coin.color.a>0 &&
                    BoundsOf(coin).xMax<=BoundsOf(labels[1]).xMin+.1f,"Missing or covered coin on "+card.name);
                if (page=="Prepare" && owner.CanPrepare)
                {
                    var offered=owner.BatchOffer;
                    if (offered.MissingGold>0)
                    {
                        var counter=owner.Alternative(offered);
                        var manual=owner.Alternative(offered,true);
                        if (r.Id==counter.Id) offered=counter;
                        else if (r.Id==manual.Id) offered=manual;
                    }
                    var tray=owner.PreviewTray(r.Id,r.Id,offered);
                    int cost=tray.Sample ? 0 : store.BatchCost(r,tray.Count);
                    int gap=cost-store.Cash;
                    string expected=gap>0 ? $"{gap}골드 부족" : tray.Sample ? $"무료 · 1개 · {store.Seconds(r)}초" :
                        owner.BatchOffer.MissingGold>0 && tray.Count==1 ? $"재료비 {cost}골드" :
                        $"{cost}골드  {tray.Count}개  {store.Seconds(r)}초";
                    Need(words==expected && card.GetComponent<Button>().interactable==(gap<=0) &&
                        (gap<=0 && owner.BatchOffer.MissingGold==0 || !card.Chosen),
                        "Wrong tray on "+card.name+" / "+words+" vs "+expected);
                }
                else if (page=="PickBread")
                    Need(words.Contains("개 ") && words.EndsWith("골드"),"Missing batch price on "+card.name);
                else
                {
                    string detail=page=="Prepare" ? store.Seconds(r)+"초" :
                        page=="Supply" ? (card.Chosen ? "목표 1개" : "목표 0개") : "목표 "+store.Goal(r.Id)+"개";
                    int tag=store.Price(r.Id);
                    if (surfaces.Any(p=>p.name=="Try menu price") && Says("되돌리기") &&
                        store.InspectMenuItem(1<<(int)r.Id,out var quote) && quote.CanCompare) tag=quote.Price;
                    Need(words.StartsWith(ShopHud.Count(tag)+" · ") && words.EndsWith(detail),
                        "Missing price or goal on "+card.name+" at "+measure);
                }
            }
        }

        // Look at rendered glyphs, including tabular amounts and two-line sales.
        // A narrow order slip or a folded delivery places both lines
        // under the bread. Both tray captions stay beside the loaf.
        void CheckLoafCaption(Selectable button,bool stacked)
        {
            var face=button.GetComponent<PaperSurface>().Face;
            var picture=face.GetComponentsInChildren<Image>().Single(i=>i.enabled && i.color.a>0 &&
                i.material.GetFloat("_Mode")==3);
            var area=BoundsOf(picture);
            Need(area.width>0 && area.height>0,"Missing bread on "+measure);
            foreach (var label in face.GetComponentsInChildren<Text>())
            {
                if (!label.isActiveAndEnabled || string.IsNullOrEmpty(label.text)) continue;
                foreach (var glyph in PrintedQuads(label))
                    if (glyph.width>0 && glyph.height>0)
                        Need(label.name!="Order note" && (stacked || label.name=="Order detail") ?
                                glyph.yMax<=area.yMin : glyph.xMin>=area.xMax,
                            "Bread under "+label.text+" on "+measure);
            }
        }

        static readonly string[] Inks={"_Ink","_Mid","_Light","_Toast","_Dough","_Crumb","_Herb","_Sky"};

        int CheckArt()
        {
            var theme=art.theme;
            int pictures=0;
            var coin=art.Tool("coin");
            var allowed=new HashSet<Vector4>();
            var verified=new HashSet<Material>();
            Vector4 Colour(Pigment pigment)
            {
                Color ink=theme[pigment];
                return QualitySettings.activeColorSpace==ColorSpace.Linear ? ink.linear : ink;
            }
            for (int i=0;i<theme.Colours;i++) allowed.Add(Colour((Pigment)i));
            void CheckMaterial(Material material)
            {
                if (!verified.Add(material)) return;
                Need(material.shader==theme.print && material.GetTexture("_Fibre")==theme.fibre,
                    "Mixed stationery on "+measure);
                // The illustration shader replaces RGB. Checking only the
                // Image tint would miss a foreign ink on a portrait or icon.
                foreach (var ink in Inks)
                    Need(allowed.Contains(material.GetVector(ink)),"Unlisted "+ink+" on "+material.name);
            }
            foreach (var raw in hud.Safe.parent.GetComponentsInChildren<RawImage>())
            {
                if (!raw.isActiveAndEnabled || raw.color.a==0) continue;
                // The rendered room and the player's saved photograph are
                // scene captures. Only the hand-lettered title is printed UI.
                if (raw==livePaper || raw==backdrop || (hud.PhotoPrint && raw.texture==hud.PhotoPrint)) continue;
                Need(raw.texture==art.lettering && raw.material.GetFloat("_Mode")==3 &&
                    raw.material.GetFloat("_Illustration")==(float)Illustration.Title,
                    "Unexpected raw image "+raw.name+" on "+measure);
                CheckMaterial(raw.material);
            }
            foreach (var image in hud.Safe.parent.GetComponentsInChildren<Image>())
            {
                if (!image.isActiveAndEnabled || image.color.a==0) continue;
                Need(image.sprite,"Missing sprite "+image.name);
                CheckMaterial(image.material);
                float pass=image.material.GetFloat("_Mode");
                if (image.sprite==coin)
                    Need(pass==2 && image.material.GetVector("_Mid")==Colour(Pigment.Cheese400),
                        "Wrong coin colour on "+measure);
                if (pass>=1.5f && pass<3.5f)
                {
                    pictures++;
                    continue;
                }
                Color32 c=image.color;
                c.a=255;
                bool known=false;
                for (int n=0;n<theme.Colours;n++) known|=theme[(Pigment)n].Equals(c);
                Need(known,"Unlisted colour on "+image.name);
            }
            return pictures;
        }

        // A correctly sized RectTransform may still be covered by another image.
        // Query Unity's frontmost receiver one pixel inside the four corners, on
        // each edge and at the centre. Never click, switch pages or alter a save.
        string HitMap(Selectable[] controls)
        {
            var probe=new PointerEventData(EventSystem.current);
            var hits=new List<RaycastResult>();
            var records=new List<string>();
            foreach (var control in controls)
            {
                Rect r=BoundsOf(control);
                Vector2 extent=r.size*.5f-Vector2.one;
                bool passive=managing && !owner.Store.Continuous && control.name=="Calendar";
                Need(control.targetGraphic && control.targetGraphic.raycastTarget!=passive,
                    "Unexpected input state "+control.name+" on "+measure);
                var skin=control.GetComponent<PaperSurface>();
                if (control is Button && (!control.IsInteractable() ||
                    !control.GetComponentsInChildren<Text>().Any(t=>t.isActiveAndEnabled && !string.IsNullOrWhiteSpace(t.text))))
                    Need(skin && !string.IsNullOrWhiteSpace(skin.Hint),"Missing hint on "+control.name+" in "+measure);
                int received=0;
                for (int x=-1;x<=1;x++)
                for (int y=-1;y<=1;y++)
                {
                    probe.position=r.center+new Vector2(x*extent.x,y*extent.y);
                    EventSystem.current.RaycastAll(probe,hits);
                    var first=hits.Count==0 ? null : hits[0].gameObject;
                    if (passive) Need(!first,"The legacy date must pass touches through to the room");
                    else if (first==control.gameObject) received++;
                    else throw new InvalidOperationException($"{measure} {control.name} at {probe.position} blocked by {first}");
                }
                string state=passive ? "pass" : control.IsInteractable() ? "on" : "off";
                // Only static control IDs and geometry. Never record the player name or other input.
                records.Add(FormattableString.Invariant(
                    $"{control.name}:{state}:{received}:{r.xMin:F3}:{r.yMin:F3}:{r.width:F3}:{r.height:F3}"));
            }
            return string.Join("|",records);
        }

        // Pixel positions and wrapping are responsive. The role, inks and
        // actual selection of each named control must be identical, even
        // if two devices report the same total number of selected cards.
        string SkinMap(Selectable[] buttons,PaperSurface[] surfaces)
        {
            var records=new List<string>();
            void Add(string key,PaperSurface paper)
            {
                Need(paper,"Missing control surface "+key+" on "+measure);
                records.Add($"{key}:{paper.role}:{(paper.Chosen ? 1 : 0)}:{paper.fill}:{paper.edge}");
            }
            foreach (var button in buttons)
                Add(button.name,button is PaperTrack track ? track.Knob : button.GetComponent<PaperSurface>());
            foreach (var paper in surfaces)
                if (paper.name=="Balance" || paper.name=="Task" || paper.name=="Baking" || paper.name=="Current offer")
                    Add(paper.name,paper);
            records.Sort(StringComparer.Ordinal);
            return string.Join("|",records);
        }

        // An ink rectangle can fit the text box but spill over a rounded corner.
        // Measure against the actual face, including its scale while held.
        void CheckRoundedInk(PaperSurface paper,Text label,Rect[] marks)
        {
            var bounds=BoundsOf(paper.Face);
            float zoom=paper.Face.lossyScale.x;
            float radius=Mathf.Min(Mathf.Min(bounds.width,bounds.height)*.5f,paper.Radius*zoom);
            float inset=paper.Thickness*zoom;
            foreach (var glyph in marks)
            {
                if (glyph.width<=0 || glyph.height<=0) continue;
                float x=Mathf.Min(glyph.xMin-bounds.xMin,bounds.xMax-glyph.xMax);
                float y=Mathf.Min(glyph.yMin-bounds.yMin,bounds.yMax-glyph.yMax);
                float dx=Mathf.Max(0,radius-x),dy=Mathf.Max(0,radius-y);
                float clear=radius-Mathf.Sqrt(dx*dx+dy*dy)-inset;
                if (clear<.5f)
                    throw new InvalidOperationException($"Ink on rounded edge on {measure}: {paper.name} / {label.text} ({clear:F2}px)");
            }
        }

        // A left-pinned image may not overlap anything, yet look detached
        // from its heading. Check the combined width in drawn pixels.
        void CheckChoice(Image image)
        {
            var card=image.transform.parent;
            var title=card.Find("Choice label").GetComponent<Text>();
            var paper=card.GetComponent<PaperSurface>();
            bool now=title.text.StartsWith("지금 · ",StringComparison.Ordinal);
            Need(paper && paper.Chosen==now && (paper.name=="Current offer")==now,
                "Wrong active comparison on "+measure);
            var picture=BoundsOf(image);
            if (now)
                Need(!paper.GetComponent<Selectable>() && !paper.GetComponent<Image>().raycastTarget &&
                    paper.Drop==0 && !picture.Overlaps(BoundsOf(paper.Face.Find("Chosen"))),
                    "Active comparison masks the action on "+measure);
            var marks=PrintedQuads(title).Where(q=>q.width>0 && q.height>0).ToArray();
            float start=marks.Min(q=>q.xMin),end=marks.Max(q=>q.xMax);
            float gap=start-picture.xMax;
            float shift=(picture.xMin+end)*.5f-BoundsOf(card).center.x;
            Need(gap>0 && gap<=picture.width*.8f && Mathf.Abs(shift)<=picture.width*.3f,
                $"Separated choice on {measure} / {title.text} ({gap:F1} gap, {shift:F1} offset)");
        }

        void CheckPrintSpacing(Text[] labels)
        {
            // Use actual letter quads. The empty padding of a text block may
            // intentionally overlap the next one. Compare only distinct labels.
            var words=labels.Select(t=>(label:t,area:BoundsOf(t),marks:PrintedQuads(t))).ToArray();
            foreach (var word in words)
            {
                var paper=word.label.GetComponentInParent<PaperSurface>();
                if (paper && paper.Ground.enabled)
                    CheckRoundedInk(paper,word.label,word.marks);
            }
            for (int i=1;i<words.Length;i++)
            for (int j=0;j<i;j++)
            {
                if (!words[i].area.Overlaps(words[j].area)) continue;
                foreach (var a in words[i].marks)
                foreach (var b in words[j].marks)
                    if (a.width>0 && a.height>0 && b.width>0 && b.height>0 && a.Overlaps(b))
                        throw new InvalidOperationException($"Touching labels {words[i].label.text} / {words[j].label.text} on {measure}");
            }
            // Room markers and the coin flying behind the HUD are below the paper.
            // Inspect the illustrations inside cards, buttons, panels and dialogues.
            foreach (var image in hud.Safe.GetComponentsInChildren<Image>())
            {
                if (!image.isActiveAndEnabled || image.color.a==0) continue;
                float pass=image.material.GetFloat("_Mode");
                if (pass<1.5f || pass>=3.5f || !image.GetComponentInParent<PaperSurface>()) continue;
                if (image.name=="Choice") CheckChoice(image);
                var area=BoundsOf(image);
                if (image.preserveAspect)
                {
                    var sprite=image.sprite.rect.size;
                    var size=sprite*Mathf.Min(area.width/sprite.x,area.height/sprite.y);
                    area=new Rect(area.center-.5f*size,size);
                }
                foreach (var word in words)
                {
                    if (!word.area.Overlaps(area)) continue;
                    foreach (var glyph in word.marks)
                        if (glyph.width>0 && glyph.height>0 && glyph.Overlaps(area))
                            throw new InvalidOperationException($"Picture {image.name} touches {word.label.text} on {measure}");
                }
            }
        }

        string MeasureLayout()
        {
            var theme=art.theme;
            var buttons=hud.Safe.GetComponentsInChildren<Selectable>();
            var surfaces=hud.Safe.GetComponentsInChildren<PaperSurface>();
            var ink=hud.Safe.GetComponentsInChildren<Text>().Where(t=>t.isActiveAndEnabled && t.text.Length>0).ToArray();
            if (managing && hud.ActivePage=="Floor")
            {
                var addition=hud.Safe.Find("Storefront/Next addition");
                if (addition && addition.gameObject.activeInHierarchy)
                {
                    var picture=BoundsOf(addition);
                    Need(picture.xMin>=Safe.xMin && picture.yMin>=Safe.yMin &&
                        picture.xMax<=Safe.xMax && picture.yMax<=Safe.yMax,"Project picture outside the shop");
                    foreach (var control in buttons)
                        Need(!picture.Overlaps(BoundsOf(control)),"Project picture hides "+control.name+" on "+measure);
                }
            }
            int primary=surfaces.Count(s=>s.role==PaperRole.Primary);
            Need(primary<=1,"Multiple primary buttons on "+measure);
            // A selected value or a reservation must not look like a
            // second call to action. Sliders may also use the yellow grip.
            Need(buttons.OfType<PaperButton>().Count(b=>
                b.TryGetComponent<PaperSurface>(out var skin) && skin.fill==Pigment.Cheese400)<=1,
                "Conflicting action fills on "+measure);
            foreach (var paper in surfaces) CheckPaper(paper);
            if (managing && hud.ActivePage=="Options") CheckSoundControls(buttons);
            if (managing && hud.ActivePage=="Daily") CheckVisitGoals(surfaces);
            if (managing && hud.ActivePage=="Ledger") CheckLedger(surfaces);
            if (managing && hud.ActivePage=="Review") CheckReview(surfaces);
            if (managing && (hud.ActivePage=="Tags" || hud.ActivePage=="Target" ||
                hud.ActivePage=="CompareGoal" || hud.ActivePage=="TicketGoal" || hud.ActivePage=="ShelfGoal"))
                CheckPreviewControls(buttons,hud.ActivePage=="Tags");
            if (managing) CheckRecipes(surfaces);
            int pictures=CheckArt();
            CheckPrintSpacing(ink);
            int panels=surfaces.Count(s=>s.role==PaperRole.Panel);
            int dialogues=surfaces.Count(s=>s.role==PaperRole.Dialogue);
            int cards=surfaces.Count(s=>s.role==PaperRole.Card);
            int chosen=surfaces.Count(s=>s.role==PaperRole.Card && s.Chosen);
            int close=0;
            foreach (var button in buttons)
            {
                if (button is Button) Need(button is PaperButton,"Unstyled button "+button.name);
                if (managing && hud.ActivePage=="Floor" && (button.name=="Recipes" || button.name=="Order"))
                {
                    bool folded=button.name=="Order" && owner.Store.Continuous &&
                        BoundsOf(button).width<BakeryTheme.Navigation*hud.PixelDensity;
                    bool narrow=BoundsOf(button).width<BakeryTheme.SectionArt*hud.PixelDensity;
                    CheckLoafCaption(button,folded && (narrow || owner.Store.CheckoutBranch>=0));
                }
                if (managing && hud.ActivePage=="Offers" && button.name.StartsWith("Offer ",StringComparison.Ordinal))
                    CheckLoafCaption(button,true);
                if (managing && hud.ActivePage=="Compare" && button.name=="Test refill")
                {
                    var above=surfaces.Where(p=>p.role==PaperRole.Card).ToArray();
                    Need(above.Length==2 && above.All(p=>BoundsOf(p).yMin-BoundsOf(button).yMax+.1f>=
                        theme.gap*hud.Safe.lossyScale.x),"Refill touches the comparison cards on "+measure);
                    var trial=BoundsOf(button);
                    var left=above.Min(p=>BoundsOf(p).xMin);
                    var right=above.Max(p=>BoundsOf(p).xMax);
                    Need(Mathf.Abs(trial.center.x-(left+right)*.5f)<1 &&
                        trial.width>(right-left)*.5f,"Refill belongs to only one column on "+measure);
                    CheckLoafCaption(button,false);
                }
                if (button.name!="Close page" && button.name!="Close invest") continue;
                var r=(RectTransform)button.transform;
                Need(r.anchorMin==Vector2.one && r.anchorMax==Vector2.one &&
                    r.offsetMax.x<=.01f && r.offsetMax.x>=-theme.padding-.01f &&
                    r.offsetMax.y<=.01f && r.offsetMax.y>=-theme.padding-.01f &&
                    button.GetComponentsInChildren<Image>().Any(i=>i.sprite==art.Tool("close")),
                    "Exit position on "+measure);
                close++;
            }
            Need(close<=1,"Duplicate close button on "+measure);
            foreach (var paper in surfaces)
                if (paper.role==PaperRole.Toast)
                    Need(ink.Any(t=>t.transform.IsChildOf(paper.transform)),"Empty notice on "+measure);
            foreach (var label in ink)
            {
                Need(label.font==theme.typeface && label is BakeryText && !label.supportRichText,"Mixed fonts on "+measure);
                Need(!label.text.Any(IsSymbol),"Unexpected pictogram on "+measure);
                foreach (char c in label.text)
                    if (!char.IsWhiteSpace(c) && !checkedLetters.Contains(c))
                    {
                        Need(theme.typeface.HasCharacter(c),"Missing letter "+c+" on "+measure);
                        checkedLetters.Add(c);
                    }
                var colour=(Color32)label.color;
                Need(colour.Equals(theme[Pigment.Cocoa900]) || colour.Equals(theme[Pigment.Cocoa600]) ||
                    colour.Equals(theme[Pigment.Cream50]),"Unapproved ink "+label.text);
            }
            float scale=hud.Safe.lossyScale.x;
            float target=float.PositiveInfinity,gap=float.PositiveInfinity;
            for (int i=0;i<buttons.Length;i++)
            {
                var r=BoundsOf(buttons[i]);
                target=Mathf.Min(target,r.width,r.height);
                for (int j=0;j<i;j++)
                {
                    var b=BoundsOf(buttons[j]);
                    gap=Mathf.Min(gap,Mathf.Max(r.xMin-b.xMax,b.xMin-r.xMax,r.yMin-b.yMax,b.yMin-r.yMax));
                }
            }
            // A label can pass at rest yet drop below 18 on the next touch.
            float min=float.PositiveInfinity;
            foreach (var label in ink)
            {
                float raster=label.cachedTextGenerator.fontSizeUsedForBestFit/scale;
                float visible=raster*(label.transform.lossyScale.y/scale);
                min=Mathf.Min(min,visible);
                if (label.GetComponentInParent<PaperButton>())
                {
                    Need(raster*theme.pressScale+.0001f>=theme.minimum,"Small pressed label on "+measure+" "+label.text);
                    if (label is BakeryText caption)
                        Need(raster*scale*theme.pressScale+.0001f>=caption.MinimumPoints*hud.PixelDensity,
                            "Small pressed type on "+measure+" "+label.text);
                }
            }
            string F(float v) => float.IsInfinity(v) ? "-" : v.ToString("0.000",CultureInfo.InvariantCulture);
            return string.Join("\t",measure,managing ? hud.ActivePage : "Rush",Screen.width,Screen.height,
                F(Safe.xMin),F(Safe.yMin),F(Screen.width-Safe.xMax),F(Screen.height-Safe.yMax),
                F(scale),F(hud.PixelDensity),buttons.Length,F(target/hud.PixelDensity),F(gap/scale),F(min),primary,ink.Length,
                panels,dialogues,cards,chosen,surfaces.Length,pictures,close,HitMap(buttons),SkinMap(buttons,surfaces));
        }

        void HideLetters()
        {
            printed=frame.GetPixels32();
            letters=LiftInk(hud.Safe);
        }

        void MeasurePaper(Color32[] desk)
        {
            double ratio=TextContrast(letters,printed,desk,measure,out string at);
            printed=null;
            FinishMeasurement(ratio,at);
        }

        void FinishMeasurement(double ratio,string at)
        {
            Need(ratio>=art.theme.minContrast,"Low contrast on "+measure);
            if (gallery.Count==1) File.WriteAllText(Proof,Header);
            var row=metrics+"\t"+ratio.ToString("0.000",CultureInfo.InvariantCulture)+"\t"+
                at.Replace('\n',' ').Replace('\r',' ').Replace('\t',' ');
            File.AppendAllText(Proof,row+"\n");
            Debug.Log("Bakery interface "+row);
            measure=null;
        }

        IEnumerable<string> InspectPress(string id,string label,bool enabled)
        {
            var button=hud.Safe.GetComponentsInChildren<PaperButton>().Single(b=>b.name==id);
            Need(enabled==button.IsInteractable(),"Wrong button state "+id);
            var tap=new PointerEventData(EventSystem.current) { position=BoundsOf(button).center };
            ExecuteEvents.Execute(button.gameObject,tap,ExecuteEvents.pointerDownHandler);
            yield return label;
            // Cancel the touch, same as dragging off the button before release.
            ExecuteEvents.Execute(button.gameObject,tap,ExecuteEvents.pointerExitHandler);
            ExecuteEvents.Execute(button.gameObject,tap,ExecuteEvents.pointerUpHandler);
            Need(!button.GetComponent<PaperSurface>().Pressed,"Did not cancel press on "+id);
        }

        void CheckSoundControls(Selectable[] buttons)
        {
            var mix=music.Mix;
            Selectable Control(string name) => buttons.Single(b=>b.name==name);
            var slider=(Slider)Control("Music volume");
            Need(mix.Percent==10*Mathf.RoundToInt(slider.value) && Says(mix.Percent+"%") &&
                Control("Music up").IsInteractable()==(mix.Percent<100) &&
                Control("Music down").IsInteractable()==(mix.Percent>0),
                "Volume rail, level and limits disagree on "+measure);
            var listen=Control("Preview music");
            bool requested=hud.MusicWanted;
            bool ready=audible && mix.Audible;
            var text=requested ? ready ? "듣기 중지" : "듣기 취소" : "미리 듣기";
            var fill=requested ? ready ? Pigment.Mint500 : Pigment.Cream100 : Pigment.Cheese400;
            Need(listen.GetComponentInChildren<Text>().text==text && listen.IsInteractable()==(ready || requested) &&
                listen.GetComponent<PaperSurface>().fill==fill,"Wrong preview state on "+measure);
            foreach (var name in new[] { "Mute music","Switch sound" })
            {
                var row=Control(name).GetComponent<PaperSurface>();
                Need(row && row.role==PaperRole.Chip && row.Face.Find("Toggle/Knob"),
                    "Missing music switch on "+measure+" "+name);
            }
        }

        IEnumerable<string> InspectOptions()
        {
            foreach (var v in InspectPress("Rush","ui-pressed",true)) yield return v;
            // Read-only hints can replace each other even though a second
            // finger can never confirm or change an active edit.
            var down=hud.Safe.GetComponentsInChildren<PaperButton>().Single(b=>b.name=="Music down");
            var up=hud.Safe.GetComponentsInChildren<PaperButton>().Single(b=>b.name=="Music up");
            var a=new PointerEventData(EventSystem.current) { pointerId=16 };
            var b=new PointerEventData(EventSystem.current) { pointerId=17 };
            down.interactable=up.interactable=false;
            down.OnPointerDown(a);
            up.OnPointerDown(b);
            down.OnPointerUp(a);
            Need(Says("음악 10% 키우기"),"An old hint hid the new one");
            hud.Notify("첫 판매");
            up.OnPointerUp(b);
            Need(Says("첫 판매"),"An old hint hid the sale");
            down.OnPointerDown(a);
            down.OnPointerUp(a);
            Need(!Says("첫 판매") && Says("음악 10% 줄이기"),"Missing reason after blocked tap");
            ShopClick("Switch sound");
            Need(!Says("음악 10% 줄이기"),"A completed change still explains the previous volume key");
            var knob=hud.Safe.GetComponentInChildren<Slider>();
            var area=BoundsOf(knob);
            // Use the rendered track, so a bad hit area, wrong direction or
            // disconnected listener fails even when a direct value assignment works.
            foreach (int end in new[] { 0,100 })
            {
                var point=new Vector2(end==0 ? area.xMin+1 : area.xMax-1,area.center.y);
                var press=new PointerEventData(EventSystem.current) { position=point };
                var results=new List<RaycastResult>();
                EventSystem.current.RaycastAll(press,results);
                Need(results.Count>0 && results[0].gameObject==knob.gameObject,"Covered volume track");
                ExecuteEvents.Execute(knob.gameObject,press,ExecuteEvents.pointerDownHandler);
                OtherFinger(end==0 ? "Music up" : "Music down");
                ExecuteEvents.Execute(knob.gameObject,press,ExecuteEvents.pointerUpHandler);
                Need(music.Mix.Percent==end,"Volume slider did not reach "+end);
                yield return "ui-volume-"+end;
            }
            knob.value=VillageMix.DefaultPercent/10;
            ShopClick("Preview music");
            yield return "ui-preview";
            ShopClick("Preview music");
            ShopClick("Switch sound");
            // Stop is a real 650 ms fade. Advance the audio envelope only,
            // keeping both the business clock and the player preferences untouched.
            for (int i=0;i<8;i++) music.Tick(hud.MusicWanted,audible,.1f);
            Need(!music.Voice.isPlaying,"Preview did not fade out");
        }

        void CheckFailed(Exception e)
        {
            string error="Bakery check failed "+measure+" "+e;
            Debug.LogError(error);
            if (uiReview) File.WriteAllText(Path.Combine(captures,"error.txt"),error);
#if UNITY_STANDALONE_LINUX
            Application.Quit(1);
#endif
        }

        void CheckDone()
        {
            ReportPresses();
            Need(tradeOnly || shopOnly || shotCount==Acceptance.ViewsPerSize,"Incomplete round");
            if (uiReview)
            {
                Need(measure==null && gallery.Count>=(tradeOnly ? DecisionViews : 154+DecisionViews),"Incomplete UI gallery");
                WriteTaps();
                File.WriteAllText(Path.Combine(captures,"complete.txt"),gallery.Count.ToString(CultureInfo.InvariantCulture));
            }
#if UNITY_STANDALONE_LINUX
            Application.Quit(0);
#endif
        }
    }
}
#endif
