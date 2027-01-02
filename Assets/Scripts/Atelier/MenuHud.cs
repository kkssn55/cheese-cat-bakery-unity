using UnityEngine;

namespace CheeseCat.Atelier
{
    public sealed partial class ShopHud
    {
        int proposed, topUp;

        void CompareOrder()
        {
            if (batchQuote.Match==0 || !batchQuote.Matches(run.BatchOffer)) { savedStep=-1; return; }
            chosenBread=batchQuote.Id;
            ShowPage(Page.Tags);
        }

        bool preferHand;

        void OpenAlternative(bool byHand=false)
        {
            preferHand=byHand;
            choiceOrigin=page;
            ShowPage(Page.Alternative);
        }

        void AlternativePage()
        {
            var order=batchQuote;
            var best=run.Alternative(order);
            var manualChoice=run.Alternative(order,true);
            var other=preferHand ? manualChoice : best;
            if (other.Count!=1 || !otherLoaf.Matches(best)) { ShowPage(Page.Floor); return; }
            Panel(MenuW,U(296));
            var bowl=Store.Bowl;
            var need=ShopMenu.Get(other.Id).Ingredients;
            int extra=0, missing=0;
            string returns=null, more=null;
            for (var item=Ingredient.Flour;item<=Ingredient.Egg;item++)
            {
                int left=ShopRun.Measure(bowl,item)-ShopRun.Measure(need,item);
                if (left>0)
                {
                    returns=extra==0 ? IngredientName(item) : "재료";
                    extra+=left;
                }
                if (left<0)
                {
                    more=missing==0 ? IngredientName(item) : "재료";
                    missing-=left;
                }
            }
            bool pair=manualChoice.Count>0 && manualChoice.Id!=best.Id;
            float h=3*TextRow+4*U(BakeryTheme.Tight);
            float row=FirstY-TextRow-Gap-h*.5f;
            int byHand=run.OfferSeconds(other.Id);
            int withCheese=run.OfferSeconds(other.Id,true);
            bool enough=byHand<=run.OrderTimeLeft;
            string handling=extra>0 && missing>0 ? $"{returns} {extra}개 빼고 {more} {missing}개 더" :
                extra>0 ? $"{returns} {extra}개 돌려놓기" : missing==0 ? "담은 재료 그대로" :
                Store.InBowl>0 ? $"{more} {missing}개만 더 담기" : $"빵 한 개 이익 {other.UnitPrice-other.Cost}골드";
            if (pair)
            {
                Title("대신 권할 빵");
                float end=Inner*.5f-headerReserve;
                float side=U(BakeryTheme.Loaf), gap=U(BakeryTheme.Related);
                var left=Label(Leaf,$"남은 {run.OrderTimeLeft}초",Theme.body,0,HeadingY,Inner,TextRow,
                    TextAnchor.MiddleRight);
                float span=left.preferredWidth+gap;
                Position(left.transform,end-span*.5f,HeadingY,span,TextRow);
                Symbol(Leaf,art.Tool("clock"),end-span-gap-side*.5f,HeadingY,side);
                headerReserve+=span+gap+side+Gap;
                Line($"{Name(order.Id)} 재료비 {order.MissingGold}골드 부족   ·   보유 {Store.Cash}골드",
                    FirstY-U(20)).color=Theme[Pigment.Cocoa600];
                // Keep both drawings in place when the owner changes their mind.
                // The raised card changes the selection. Only a footer starts work.
                void Compare(OpeningQuote loaf,bool faster)
                {
                    float w=(Inner-Gap)*.5f;
                    float x=(faster ? 1 : -1)*(w+Gap)*.5f;
                    Transform face;
                    if (loaf.Id==other.Id)
                    {
                        var card=Note("Current offer",x,row,w,h);
                        Selected(card,true,smallBadge:true);
                        face=card.transform;
                    }
                    else
                    {
                        var pick=Key(Leaf,"Compare loaf",()=>
                        {
                            preferHand=faster;
                            ShowPage(Page.Alternative);
                        },x,row,w,h,null,PaperRole.Card);
                        face=Face(pick);
                    }
                    ReviewPicture(face,art.RecipePicture(loaf.Id),h,Name(loaf.Id),
                        $"직접 약 {run.OfferSeconds(loaf.Id)}초",$"이익 {loaf.UnitPrice-loaf.Cost}골드",compare:true);
                }
                Compare(best,false);
                Compare(manualChoice,true);
                Line($"{Name(other.Id)}   ·   재료비 {other.Cost}골드   ·   판매가 {other.UnitPrice}골드",FirstY-U(224));
                string finish=Store.InBowl>0 ? handling : "진열 뒤 직접 권해요";
                Line($"반죽 후 잔액 {Store.Cash-other.Cost}골드  ·  {finish}",FirstY-U(268)).color=Theme[Pigment.Cocoa600];
            }
            else
            {
                Title(Store.InBowl==0 ? "다른 빵 권하기" : "그릇에 담은 재료 쓰기");
                Line($"보유 {Store.Cash}골드   ·   손님 예산 {order.Limit}골드",FirstY-U(20));
                void Option(int side,OpeningQuote loaf,string detail)
                {
                    float w=(Inner-Theme.cardGap)/2;
                    var card=Note(Name(loaf.Id),side*(w+Theme.cardGap)/2,row,w,h).transform;
                    ReviewPicture(card,art.RecipePicture(loaf.Id),h,Name(loaf.Id),$"재료비 {loaf.Cost}골드",detail);
                }
                Option(-1,order,$"{order.MissingGold}골드 부족");
                Option(1,other,$"판매가 {other.UnitPrice}골드");
                Line($"반죽 후 잔액 {Store.Cash-other.Cost}골드 · {handling}",FirstY-U(224));
                Line($"{Name(other.Id)} 한 개 · 남은 {run.OrderTimeLeft}초 안에 손님에게 권해요",FirstY-U(268));
            }
            void Choose(bool once)
            {
                if (!(once ? run.BakeAlternative(order,other) : run.PrepareAlternative(order,other)))
                {
                    ShowPage(Page.Floor);
                    Notify("주문과 재료비를 다시 확인해요");
                    return;
                }
                if (!once && missing!=0) { FinishRecipe(other.Id,other.Id); return; }
                ShowPage(Page.Floor);
                Post();
                if (once) Notify(Name(other.Id)+" 한 개 · 진열까지 맡겼어요");
            }
            var manual=Footer("Gather other",null,()=>Choose(false),-1,false);
            string start=missing==0 ? "바로 반죽" : "재료 담기";
            Caption(Face(manual),"직접 준비",Theme.button,.06f,.50f,.94f,.90f);
            Caption(Face(manual),$"약 {byHand}초 · "+(enough ? start : "시간 부족"),Theme.body,.06f,.10f,.94f,.50f);
            if (!enough) Disabled(manual,"손님이 떠나기 전에 끝내기 어려워요");
            var onceKey=Footer("Bake once",null,()=>Choose(true),1);
            Caption(Face(onceKey),"치즈에게 맡기기",Theme.button,.06f,.50f,.94f,.90f);
            Caption(Face(onceKey),$"약 {withCheese}초 · 진열까지",Theme.body,.06f,.10f,.94f,.50f);
        }

        void Introduce()
        {
            choiceOrigin=page;
            ShowPage(Page.Introduce);
        }

        void IntroductionPage()
        {
            var id=Store.Stranded;
            if (id==Bread.None) { BackPage(); return; }
            Panel(MenuW,U(280));
            Title("다음 손님에게 소개");
            Draw(Leaf,art.RecipePicture(id),0,FirstY-U(40),U(76),U(76));
            Line($"{Name(id)} {Store.Stock(id)}개 남음   ·   판매가 {Store.Price(id)}골드",FirstY-U(100));
            int cap=Store.NextBudget(id);
            Ribbon(Store.PickInBudget(id) ?
                $"다음 손님 예산 {cap}골드 · 결제할 때 매출로 잡혀요." :
                $"다음 손님 예산 {cap}골드 · 비싸면 그냥 가실 수 있어요.",FirstY-U(148));
            Line("지금 손님의 "+Name(Store.Wanted)+" 주문은 놓쳐요.",FirstY-U(204));
            Line("한 분에게만 소개해요. 메뉴판과 가격표는 그대로예요.",FirstY-U(244),Theme.body);
            Footer("Keep guest","기다리기",BackPage,-1,false);
            Footer("Send and introduce","보내고 소개하기",()=>
            {
                if (!Store.ShowNext(id)) { BackPage(); return; }
                Post(Foley.Page);
                ShowPage(Page.Floor);
                Notify("다음 손님 · "+Name(id)+" 한 개");
            },1);
        }

        Page menuFrom=Page.Advice;
        BoardPrice? plannedPrice;
        MenuAlternative? differentBread;

        bool Replacement(out MenuAlternative choice,BoardPrice quote)
        {
            if (differentBread.HasValue)
            {
                choice=differentBread.Value;
                return true;
            }
            choice=default;
            return quote.Blocked(plannedPrice.HasValue) && run.TryAlternative(quote,out choice);
        }

        void ReplacementKey(MenuAlternative choice)
        {
            bool on=differentBread.HasValue;
            var item=choice.Replacement;
            string name=Name(item.Id);
            string source=choice.OnShelf>0 ? $"진열 {choice.OnShelf}개" :
                choice.Paid ? "준비 중" : choice.Mill ? "무료 반죽" : $"원가 {choice.FirstBill}";
            string before=Name(choice.Original.Id);
            var preview=TrialKey("Compare bread",source,name,before,
                name+" 메뉴를 비교해요",before+" 메뉴로 돌아가요",()=>
                {
                    proposed=on ? choice.Original.Selection : item.Selection;
                    differentBread=on ? (MenuAlternative?)null : choice;
                    plannedPrice=on && choice.Original.CanCompare ? choice.Original : (BoardPrice?)null;
                    topUp=0;
                    ShowPage(Page.Menu);
                });
            preview(on);
        }

        string ReplacementHint(MenuAlternative choice)
        {
            var item=choice.Replacement;
            string when=item.Tomorrow ? "내일 " : "";
            string title=when+Name(item.Id)+" 메뉴";
            if (choice.Mill) return $"{title} · 무료 반죽 1개 시작";
            if (item.Selection==Store.MenuSelection) title="현재 "+title;
            if (choice.Paid)
            {
                string stock=choice.OnShelf>0 ? $"진열 {choice.OnShelf}개" : $"준비 중 {item.Supply.Ready}개";
                return $"{title} · {stock} · 수요 {item.Current.Buyers}명";
            }
            string action=Store.Automatic ? $"수요 {item.Current.Buyers}명" : "직접 굽기";
            return $"{title} · 한 개 원가 {choice.FirstBill}골드 · {action}";
        }

        int BoardTag(Bread id) => (page==Page.Menu || page==Page.Supply) &&
            plannedPrice.HasValue && plannedPrice.Value.Id==id ? plannedPrice.Value.Price : Store.Price(id);

        bool PriceComparison(out BoardPrice quote)
        {
            bool found=Store.InspectMenuItem(proposed,out quote) && quote.CanCompare;
            if (!found || !quote.Equals(plannedPrice)) plannedPrice=null;
            return found;
        }

        void PriceKey(BoardPrice quote)
        {
            bool trying=plannedPrice.HasValue;
            int posted=Store.Price(quote.Id);
            var preview=PriceTrial("Try menu price",quote.Match,quote.Price,posted,$"수요 {quote.Plan.Buyers}명",
                "손님 예산에 맞춘 가격을 비교해요",()=>
                {
                    plannedPrice=trying ? (BoardPrice?)null : quote;
                    ShowPage(page);
                });
            preview(trying ? quote.Match : quote.Original);
        }

        string BoardHint(BoardPrice quote,string fallback)
        {
            bool preview=plannedPrice.HasValue;
            if (!quote.CanCompare && !quote.Blocked(false)) return fallback;
            string when=quote.Tomorrow ? "내일 " : "";
            int original=Store.Price(quote.Id);
            if (quote.CanCompare && !preview)
                return $"{when}{Name(quote.Id)} 예산 초과 · {original}골드 수요 0명";
            var supply=quote.Supply;
            int missing=quote.ToPrepare(preview);
            string people=preview ? $"{when}{original}→{quote.Price}골드 · 수요 {quote.Plan.Buyers}명" :
                $"{when}{Name(quote.Id)} 수요 {quote.Current.Buyers}명";
            if (quote.Blocked(preview))
            {
                if (supply.FreeSpace==0) return $"{people} · 진열 공간 필요";
                if (supply.FreeSample) return $"{people} · 무료 반죽으로 시작";
                return $"{people} · 재료비 {supply.MissingGold}골드 부족";
            }
            if (missing>0 && !supply.Automatic) return $"{people} · 직접 {missing}개 굽기";
            if (missing>0 && supply.Target==0) return people+" · 목표 0개";
            return $"{people} · 판매 이익 {Signed(quote.Plan.Margin)}";
        }

        void PostBoard(int selections)
        {
            var price=plannedPrice;
            var change=differentBread;
            bool posted=change.HasValue ? run.ApplyMenuChoice(change.Value,selections) :
                price.HasValue ? Store.PostMenuPrice(price.Value,selections) : Store.PostMenu(proposed,selections);
            if (!posted)
            {
                if (change.HasValue) proposed=change.Value.Original.Selection;
                differentBread=null;
                plannedPrice=null;
                ShowPage(Page.Menu);
                Toast("메뉴 조건이 바뀌었어요. 다시 확인해 주세요.");
                return;
            }
            Post(1.28f);
            if (change.HasValue && change.Value.Mill)
            {
                ShowPage(Page.Floor);
                Notify("치즈빵 메뉴 · 무료 반죽 1개");
                return;
            }
            ShowPage(menuFrom);
            Toast(change.HasValue ? $"{Name(change.Value.Replacement.Id)} 메뉴 · 목표 {Store.Goal(change.Value.Replacement.Id)}개" :
                price.HasValue ? $"{Name(price.Value.Id)} {price.Value.Price}골드 · 목표 {Store.Goal(price.Value.Id)}개" :
                selections!=0 ? $"{BakeryBusiness.MenuCount(selections)}종 · 목표 1개씩" :
                proposed==0 ? "기본 메뉴를 걸었어요" :
                $"다음 손님부터 {BakeryBusiness.MenuCount(proposed)}종");
        }

        // The other two recipe columns compare the whole menu on the
        // same tickets. Only the loaf is selectable, not either number.
        void SupplyReading(RefillChoice quote,bool on)
        {
            float step=Mathf.Min(TextRow+U(BakeryTheme.Tight),(recipeHeight-TextRow)/3);
            float start=StepX*.5f;
            float width=2*CardW+Theme.cardGap-2*U(BakeryTheme.Related);
            float number=width/3;
            void Reading(int i,string label,string without,string with)
            {
                float y=recipeTop+(1.5f-i)*step;
                int font=i==0 ? Theme.caption : Theme.body;
                Label(Leaf,label,Theme.caption,start-number,y,number,TextRow,TextAnchor.MiddleLeft).color=Theme[Pigment.Cocoa600];
                Label(Leaf,without,font,start,y,number,TextRow,TextAnchor.MiddleRight,!on && i==0)
                    .color=Theme[on ? Pigment.Cocoa600 : Pigment.Cocoa900];
                Label(Leaf,with,font,start+number,y,number,TextRow,TextAnchor.MiddleRight,on && i==0)
                    .color=Theme[on ? Pigment.Cocoa900 : Pigment.Cocoa600];
            }
            var first=quote.First;
            string bill=first.Paid>0 ? "준비됨" : quote.Sample ? "무료" : Count(quote.FirstCost)+"골드";
            Reading(0,quote.Tomorrow ? "내일 기준" : "오늘 기준","목표 0개","목표 1개");
            Reading(1,"첫 재료비","0골드",bill);
            Reading(2,"최대 판매",quote.Manual.Covered+"명",quote.Blocked ? "보류" : quote.Refilled.Covered+"명");
            Reading(3,"다 팔면 이익",Count(quote.Manual.CoveredMargin)+"골드",
                quote.Blocked ? "보류" : Count(quote.Refilled.CoveredMargin)+"골드");
        }

        string SupplyHint(RefillChoice quote,bool on,bool compare)
        {
            var first=quote.First;
            string tag=plannedPrice.HasValue ? $"{Store.Price(quote.Id)}→{plannedPrice.Value.Price}골드 · " : "";
            if (quote.Blocked)
            {
                if (first.FreeSpace==0) return tag+"진열대를 한 칸 비워야 구울 수 있어요";
                if (quote.Sample) return tag+"첫 치즈빵은 무료 반죽으로 직접 구워요";
                return tag+$"첫 반죽에 {first.MissingGold}골드 더 필요해요";
            }
            if (!plannedPrice.HasValue && compare)
            {
                int posted=Store.Price(quote.Id);
                if (on && first.Paid==0 && quote.FirstCost>0)
                    return $"{posted}골드에 살 손님 0명 · 구우면 {quote.FirstCost}골드가 들어요";
                return $"{posted}골드에 살 손님이 없어요 · 가격을 비교해요";
            }
            if (!on) return tag+"빵을 누르면 1개씩 자동으로 채워요";
            if (first.SpaceAtTargets<0) return tag+$"모두 채우려면 진열 {-first.SpaceAtTargets}칸이 더 필요해요";
            if (quote.Manual.Covered==quote.Refilled.Covered) return tag+"보충해도 남은 주문의 판매량은 같아요";
            return tag+"팔릴 때마다 1개씩 다시 구워요";
        }

        void SupplyPage()
        {
            int choices=Store.ManualItems(proposed);
            int count=BakeryBusiness.MenuCount(choices), selected=BakeryBusiness.MenuCount(topUp);
            int space=Store.TargetSpace(proposed,topUp);
            string capacity=space<0 ? $"진열 {-space}칸 부족" :
                space==0 ? "진열대가 꽉 차요" : $"진열 여유 {space}칸";
            bool compare=PriceComparison(out var quote);
            bool single=Store.CompareRefillChoice(proposed,plannedPrice,out var choice);
            string hint;
            if (single) hint=SupplyHint(choice,selected>0,compare);
            else
            {
                var plain=Store.EstimateBoard(proposed);
                var plan=topUp==0 ? plain : Store.EstimateBoard(proposed,refill:topUp);
                hint=selected==0 ? $"보충 없이 최대 {plain.Covered}명 · 빵을 누르면 목표가 1개가 돼요." :
                    $"목표 1개씩 {selected}종 · 판매 최대 {plain.Covered}→{plan.Covered}명 · {capacity}";
            }
            Grid(count,"보충할 빵",hint);
            // On a short menu, Review and Confirm can occupy the exact
            // same rectangle. A second tap must not silently keep a zero goal.
            string action=plannedPrice.HasValue ? (selected>0 ? "함께 적용" : "가격 적용") :
                selected==0 ? "목표 유지" : single && choice.Blocked ? "목표 저장" : "보충 적용";
            var confirm=(PaperButton)TopLink("Post goals",action,()=>PostBoard(topUp),PaperRole.Primary);
            if (selected==0) confirm.ProtectConfirmation(2*FingerRadius,()=>Notify("보충할 빵을 확인해요"));
            if (compare) PriceKey(quote);
            if (single)
                SupplyReading(choice,selected>0);
            int index=0;
            foreach (var r in ShopMenu.All)
            {
                int mask=1<<(int)r.Id;
                if ((choices&mask)==0) continue;
                RecipeCard(r,index++,count,(topUp&mask)!=0,()=>
                {
                    topUp^=mask;
                    ShowPage(Page.Supply);
                });
            }
        }

        // The opening and proposed boards use the same tickets. Never
        // compare the full demand on one side to stocked sales on the other.
        string BoardForecast(int manual)
        {
            var from=Store.EstimateBoard(Store.MenuSelection);
            var to=Store.EstimateBoard(proposed);
            bool shortOnBread=from.Uncovered>0 || to.Uncovered>0;
            bool limited=Store.Automatic && shortOnBread;
            int oldBuyers=limited ? from.Covered : from.Buyers;
            int buyers=limited ? to.Covered : to.Buyers;
            int margin=limited ? to.CoveredMargin : to.Margin;
            int delta=margin-(limited ? from.CoveredMargin : from.Margin);
            string when=Store.PreviewTomorrow ? "내일 " : "";
            string basis=limited ? "판매 최대" : shortOnBread ? "모두 구우면" : "예상";
            string people=oldBuyers==buyers ? $"{buyers}명 유지" : $"{oldBuyers}→{buyers}명";
            string change=delta==0 ? "유지" : "("+Signed(delta)+")";
            string supply=manual>0 ? $" · {manual}종 목표 0개" :
                limited && to.Uncovered>0 ? $" · {Name(to.FirstMissing)} 보충 필요" : "";
            return $"{when}{basis} {people} · 이익 {Count(margin)} {change}{supply}";
        }

        void MenuPage()
        {
            int count=0;
            foreach (var r in ShopMenu.All)
                if (Store.Known(r.Id)) count++;
            int noGoal=BakeryBusiness.MenuCount(Store.ManualItems(proposed));
            int used=BakeryBusiness.MenuCount(proposed);
            string title=proposed==0 ? "메뉴판 · 기본" : $"메뉴판 · {used}/{Store.MenuCapacity}종";
            bool changed=proposed!=Store.MenuSelection;
            string hint=changed ? BoardForecast(noGoal) :
                noGoal>0 ? $"{noGoal}종은 목표가 0개예요. 보충할 빵을 고를 수 있어요." :
                proposed==0 ? $"최대 {Store.MenuCapacity}종 · 빵을 골라 이익을 비교해요." :
                "모두 내리면 기본 메뉴로 돌아가요.";
            bool compare=PriceComparison(out var quote);
            bool swap=Replacement(out var choice,quote);
            bool mill=differentBread.HasValue && differentBread.Value.Mill;
            string detail=differentBread.HasValue ? ReplacementHint(differentBread.Value) : BoardHint(quote,hint);
            Grid(count,compare || swap ? "메뉴판" : title,detail);
            bool keep=differentBread.HasValue && !mill && !changed && noGoal==0;
            bool canPost=changed || noGoal>0 || plannedPrice.HasValue || mill || keep;
            string confirm=mill ? "반죽 시작" : noGoal>0 ? "보충 검토" : keep ? "메뉴 유지" : "적용하기";
            var post=TopLink("Post menu",confirm,()=>
            {
                if (keep) { ShowPage(menuFrom); return; }
                if (mill || noGoal==0) { PostBoard(0); return; }
                topUp=0;
                ShowPage(Page.Supply);
            },canPost ? PaperRole.Primary : PaperRole.Secondary);
            if (compare) PriceKey(quote);
            if (swap) ReplacementKey(choice);
            if (!canPost) Disabled(post,"바꿀 메뉴를 먼저 골라요");
            int index=0;
            foreach (var r in ShopMenu.All)
            {
                if (!Store.Known(r.Id)) continue;
                int mask=1<<(int)r.Id;
                RecipeCard(r,index++,count,(proposed&mask)!=0,()=>
                {
                    if (!Store.CanList(proposed^mask))
                    {
                        Toast($"지금은 {Store.MenuCapacity}종까지 · 한 가지를 먼저 내려요");
                        return;
                    }
                    differentBread=null;
                    plannedPrice=null;
                    proposed^=mask;
                    ShowPage(Page.Menu);
                });
            }
        }
    }
}
