using System;
using UnityEngine;
using UnityEngine.UI;

namespace CheeseCat.Atelier
{
    public sealed partial class ShopHud
    {
        Text rate, kitchenStatus;
        int seatHover=-1;
        Image touchMark,dropMark;
        readonly Image[] bayMarks=new Image[4];
        float tapAge;
        int tapFrame;
        Vector2 mark;
        internal bool Scheduling => page==Page.Schedule;

        internal void TouchMark(Vector2 pixel)
        {
            tapFrame=Time.frameCount;
            tapAge=BakeryTheme.TurnSeconds;
            mark=(pixel-last.min)/scale;
            DrawTap(0);
        }

        void DrawTap(float dt)
        {
            if (tapAge<=0) return;
            // Several business ticks may be simulated before the first actual render.
            if (Time.frameCount!=tapFrame) tapAge=Mathf.Max(0,tapAge-dt);
            touchMark.gameObject.SetActive(tapAge>0);
            float k=tapAge/BakeryTheme.TurnSeconds;
            float size=U(Mathf.Lerp(BakeryTheme.Loaf,BakeryTheme.KeyArt,k*k));
            mark.x=Mathf.Clamp(mark.x,size/2,Safe.sizeDelta.x-size/2);
            mark.y=Mathf.Clamp(mark.y,size/2,Safe.sizeDelta.y-size/2);
            touchMark.color=Theme.Tint(Pigment.Cream50,k);
            Place(touchMark.transform,0,0,mark.x,mark.y,size,size);
        }

        internal void SeatTarget(BakehouseView room,int bay,bool fits,Vector2 pixel)
        {
            var pos=((fits ? room.SeatPoint(bay) : pixel)-last.min)/scale;
            seatHover=bay;
            dropMark.gameObject.SetActive(true);
            dropMark.sprite=art.Tool(fits ? "check" : "close");
            dropMark.material=stock.Print(2,fits ? Pigment.Mint500 : Pigment.Cocoa600);
            float u=U(28);
            Place(dropMark.transform,0,0,Mathf.Clamp(pos.x,u,Safe.sizeDelta.x-u),
                Mathf.Clamp(pos.y,ActionHeight+u,Safe.sizeDelta.y-u),2*u,2*u);
        }

        internal void HideTarget()
        {
            seatHover=-1;
            dropMark.gameObject.SetActive(false);
        }

        void BayMarkers(BakehouseView room)
        {
            for (int i=0;i<4;i++)
            {
                var icon=bayMarks[i];
                if (!Arranging || seatHover==i) { icon.gameObject.SetActive(false); continue; }
                Vector2 p=(room.SeatPoint(i)-last.min)/scale+Vector2.up*U(28);
                float u=U(20);
                icon.gameObject.SetActive(p.x>=u && p.x<=Safe.sizeDelta.x-u &&
                    p.y>=ActionHeight+u && p.y<=Safe.sizeDelta.y-IconSize-u);
                Place(icon.transform,0,0,p.x,p.y,2*u,2*u);
            }
        }
        Image flyingCoin, preview;
        Button editTables;
        int lastCash=-1,lastRate=int.MinValue,lastCompleted,seenDay,seenSales;
        int seenTips, seenCups, ticketTip, nextTag, paidMilk;
        float coinTime=1;
        Vector2 launch;
        FitOut? shownProject, shownPin, focusAfterClose;
        WindowStyle shownStyle;
        bool couldBuy;
        int? shownGap;
        public bool Arranging { get; private set; }

        static string ShortProject(FitOut item) => item switch
        {
            FitOut.Tables => "테이블", FitOut.SideOven => "보조 화덕", FitOut.Floor => "증축",
            FitOut.Staff => "채용", FitOut.Branch => "지점", _ => UpgradeLabel(item)
        };

        string TitleFor(FitOut item) => item switch
        {
            FitOut.Tables => "창가 테이블", FitOut.SideOven => "보조 화덕",
            FitOut.Floor or FitOut.Staff or FitOut.Branch => ProjectName(item), _ => UpgradeLabel(item)
        };

        Sprite PictureFor(FitOut item) => item switch
        {
            FitOut.Tables => art.Tool("round_table"), FitOut.SideOven => art.Tool("brick_oven"),
            FitOut.Floor or FitOut.Staff or FitOut.Branch => ProjectArt(item), _ => UpgradeArt(item)
        };

        string Benefit(FitOut item) => item switch
        {
            FitOut.Showcase => ShelfImpact(),
            FitOut.Tables => "다음 영업일부터 손님 2명 추가 · 우유 세트",
            FitOut.SideOven => "자동 영업 중 두 종류를 함께 구워요",
            FitOut.Floor => "손님 2명 · 알바 한 자리 · 메뉴 2종 추가",
            FitOut.Staff => StaffName(Store.Staff)+(Store.HiringRole==Duty.Register ?
                "가 손님 예산에 맞춰 계산해요" : "가 구운 빵을 진열해요"),
            FitOut.Branch => Name(BakeryBusiness.BranchBread(Store.Branches))+" 납품 · 개당 "+
                BakeryBusiness.BranchPrice(Store.Branches)+"골드",
            _ => UpgradeEffect(item)
        };

        void BuildTrade()
        {
            for (int i=0;i<4;i++)
            {
                bayMarks[i]=Symbol(service,art.Tool("check"),0,0,U(32),Pigment.Mint500);
                bayMarks[i].gameObject.SetActive(false);
                bayMarks[i].transform.SetAsFirstSibling();
            }
            touchMark=Symbol(service,art.Tool("star"),0,0,U(40),Pigment.Cheese400);
            touchMark.gameObject.SetActive(false);
            touchMark.transform.SetAsFirstSibling();
            dropMark=Symbol(service,art.Tool("check"),0,0,U(48),Pigment.Mint500);
            dropMark.transform.SetAsFirstSibling();
            HideTarget();
            kitchenStatus=Caption(timerPaper.transform,"",Theme.caption,.07f,.08f,.93f,.48f);
            kitchenStatus.name="Second oven";
            flyingCoin=Symbol(service,art.Tool("coin"),0,0,U(32),Pigment.Cheese400);
            flyingCoin.transform.SetAsFirstSibling();
            flyingCoin.gameObject.SetActive(false);
            preview=Picture(service,"Next addition",art.Tool("shop"));
            preview.color=Theme.Tint(Pigment.Cream50,.59f);
            preview.gameObject.SetActive(false);
            editTables=ShopTool("Arrange",ToggleLayout,"배치","테이블을 다른 창가 자리로 옮겨요",
                art.Tool("round_table"),out _);
            ResetTrade();
        }

        void ToggleLayout()
        {
            Arranging=!Arranging;
            if (Arranging) frameTables=true;
            ShowPage(Page.Floor);
            editTables.GetComponentInChildren<Text>().text=Arranging ? "완료" : "배치";
            Surface(editTables).Paint(Arranging ? Pigment.Mint500 : Pigment.Cream100);
            HideNotice();
            savedStep=-1;
        }

        bool frameTables;
        internal bool FrameTables()
        {
            bool result=frameTables;
            frameTables=false;
            return result;
        }

        void ResetTrade()
        {
            frameTables=false;
            lastRate=int.MinValue;
            calendarDay=0;
            sideSeconds=-1;
            gateRest=0;
            priorCounter=default;
            shownGold=lastCash=-1;
            seenDay=Store.Day;
            seenSales=Store.Sales;
            lastCompleted=Store.Completed;
            seenTips=Store.Report.AllTips;
            seenCups=Store.Report.cups;
            ticketTip=nextTag=paidMilk=0;
            firstVisit=null;
            coinTime=1;
            flyingCoin.gameObject.SetActive(false);
            shownProject=shownPin=focusAfterClose=null;
            shownStyle=WindowStyle.Original;
            Arranging=false;
            tapAge=0;
            touchMark.gameObject.SetActive(false);
            HideTarget();
            if (editTables)
            {
                editTables.GetComponentInChildren<Text>().text="배치";
                Surface(editTables).Paint(Pigment.Cream100);
            }
        }

        internal FitOut? TakeFocus()
        {
            if (Blocked) return null;
            var point=focusAfterClose;
            focusAfterClose=null;
            return point;
        }

        // The icon always means the original request. Do not relabel a
        // substitute as an order or keep saying sold out while it bakes.
        string ReplacementStatus()
        {
            if (shelfOffer.Count>0) return "대신 권하기";
            if (shownReplacement==Bread.None) return null;
            switch (Store.Step)
            {
                case BakeStep.InOven: return "대신 굽는 중";
                case BakeStep.Ready:
                case BakeStep.OnTray: return "대신 완성";
                default: return "대신 준비 중";
            }
        }

        // An exact recipe can still cost more than the whole till.
        // Report the same obstacle on folded slips and wide tickets.
        string OrderProgress(TicketPrep state) =>
            trayShortfall>0 && Store.Pinned.Id==Store.Wanted || batchQuote.MissingGold>0 ? "잔액 부족" :
            batchQuote.Match>0 ? "예산 초과" : state switch
        {
            TicketPrep.Picking => "준비 중", TicketPrep.Reserved => "다음 판",
            TicketPrep.Bowl => "준비됨", TicketPrep.Kneading => "반죽 중",
            TicketPrep.Dough => "반죽 끝", TicketPrep.Baking => "굽는 중",
            TicketPrep.Ready => "완성", TicketPrep.Tray => "진열 전",
            TicketPrep.Delivery => "운반 중", _ => "품절"
        };

        string FollowTicket() => run.TicketStop switch
        {
            WorkPlace.Board => Store.Problem==BakeProblem.None ? "반죽하기" :
                run.TrayShortfall>0 ? "수량 조절" : "수량 확인",
            WorkPlace.Oven => Store.Step==BakeStep.Dough ? "화덕에 넣기" : "직접 꺼내기",
            WorkPlace.Display => "진열하기",
            _ => run.Ticket switch
            {
                TicketPrep.Kneading => "반죽 중 · 주방 보기",
                TicketPrep.Reserved => "다음 판 · 주방 보기",
                TicketPrep.Baking => "굽는 중 · 주방 보기",
                TicketPrep.Delivery => "옮기는 중 · 주방 보기",
                _ => "준비 중 · 주방 보기"
            }
        };

        void ContinueTicket()
        {
            var job=run.TicketStop;
            ShowPage(Page.Floor);
            if (job!=WorkPlace.Floor) Order(job);
        }

        // Use the real typeface and the same minimum raster as a held label.
        // The time row reserves two digits, even after the clock reaches 9.
        static bool FitsLabel(Text text,string words,int pixels)
        {
            var settings=text.GetGenerationSettings(Vector2.zero);
            settings.resizeTextForBestFit=false;
            settings.fontSize=text.resizeTextMinSize;
            return text.cachedTextGeneratorForLayout.GetPreferredWidth(words,settings)+2<=pixels;
        }

        // The first line shares the row with the loaf. The queue and
        // countdown have the entire second line, even on a small phone.
        (string label,string detail,string note) FoldedLine(Bread id,bool waiting)
        {
            if (Store.CheckoutBranch>=0)
            {
                string branch=Store.CheckoutBranch==0 ? "역 앞 " : "공원 ";
                return ("본점 "+Store.LastPrice,branch+Store.Contract(Store.CheckoutBranch).Price,
                    ticketTip>0 ? "팁 "+ticketTip : null);
            }
            if (Store.Wanted==Bread.None)
            {
                string detail=ticketTip>0 ? "팁 "+ticketTip+" 포함" :
                    nextTag>0 ? "다음 "+nextTag : paidMilk>0 ? "우유 원가 -"+paidMilk : null;
                string amount="+"+Store.LastPrice;
                // The stacked slip has a full-width row below the loaf.
                // Reserve the widest digits including '1' in tabular ink.
                // The same amount must still fit when the receipt is held.
                int room=ticketColumn ? ticketTimePixels : ticketNamePixels;
                string width="+".PadRight(amount.Length,'0')+"골드";
                bool fits=FitsLabel(ticketInfo,width,room-Mathf.CeilToInt(U(BakeryTheme.Grid)*scale));
                if (fits) return (amount+"골드",detail,null);
                return (amount,detail ?? (firstVisit.HasValue ? null : "골드"),null);
            }
            if (Store.CanServe)
            {
                bool set=priorCounter.Bill.Drink>0;
                if (!ticketColumn && FitsLabel(ticketInfo,Name(id),ticketNamePixels))
                    return (Name(id),set ? "세트 건네기" : "건네기",null);
                return (set ? "세트" : "빵","건네기",null);
            }
            if (waiting && priorWait>0)
            {
                string seconds=priorWait+"초";
                if (priorCounter.Deal>0 && priorCounter.Bill.BreadPrice>0)
                {
                    if (ticketColumn) return (Gold(Store.Limit),seconds,"예산");
                    string budget="예산 "+Store.Limit;
                    return (FitsLabel(ticketInfo,"예산 000골드",ticketNamePixels) ?
                        budget+"골드" : budget,seconds,null);
                }
                if (Store.Stock(id)>0) return Store.Cashier>=0 ?
                    (StaffName(Store.Cashier),"계산 중",null) : ("금고","가득 참",null);
                string people=Store.WaitingBehind+"명";
                var substitute=ReplacementStatus();
                if (substitute!=null)
                {
                    if (ticketColumn) return (shelfOffer.Count>0 ? "권하기" : "준비 중",seconds,"대신");
                    string compact=shelfOffer.Count>0 ? "권하기" : Store.Step==BakeStep.InOven ? "굽는 중" : "준비 중";
                    return (FitsLabel(ticketInfo,substitute,ticketNamePixels) ? substitute : compact,
                        people+" · "+seconds,null);
                }
                string state=OrderProgress(run.Ticket);
                // Keep the queue beside its clock on a narrow slip too.
                // Reserve two digits so crossing 10s never changes rows.
                string named=Name(id)+" "+state;
                string queue=FitsLabel(ticketDetail,"2명 대기 · 00초",ticketTimePixels) ? " 대기 · " :
                    FitsLabel(ticketDetail,"2명 대기 00초",ticketTimePixels) ? " 대기 " : " ";
                return (!ticketColumn && FitsLabel(ticketInfo,named,ticketNamePixels) ? named : state,
                    people+queue+seconds,null);
            }
            if (waiting && Store.Stock(id)>0) return ("예산",Store.Limit+"골드",null);
            return !ticketColumn && FitsLabel(ticketInfo,Name(id),ticketNamePixels) ?
                (Name(id),"주세요",null) : ("주세요",null,null);
        }

        bool ShowQueueTime => Store.Customer==BuyerStep.Waiting && priorWait>0 &&
            Store.Stock(Store.Wanted)==0 && shownReplacement==Bread.None && shelfOffer.Count==0;

        void PrintOrder(Bread id,bool waiting)
        {
            string full=TicketLine(id,waiting);
            // A long press must never sell bread or open a sheet just
            // because a larger phone has room for the entire label.
            var slip=Surface(ticket);
            string hint=Store.Continuous ? full.Replace("\n"," · ") : null;
            var due=priorCounter.Bill;
            if (Store.Continuous && Store.CheckoutBranch<0 && Store.Customer==BuyerStep.Leaving && paidMilk>0)
                hint=$"매출 {Store.LastPrice} · 우유 원가 -{paidMilk} · 잔액 +{Store.LastPrice-paidMilk}";
            if (waiting && shownReplacement!=Bread.None)
                hint=Name(id)+" 대신 "+Name(shownReplacement)+" 준비 중 · "+priorWait+"초";
            if (waiting && shelfOffer.Count>0)
                hint=Name(id)+" 대신 "+Name(shelfOffer.Id)+" "+shelfOffer.UnitPrice+"골드 · "+priorWait+"초";
            if (due.BreadPrice>0)
            {
                // All three values fit on one line at the smallest
                // supported width. The handoff already carries the unit.
                string unit=due.Drink>0 && due.Tips>0 ? "" : "골드";
                hint=Name(id)+" "+due.BreadPrice+unit;
                if (due.Drink>0) hint+=" · 우유 "+due.Drink+unit;
                if (due.Tips>0) hint+=" · 팁 "+due.Tips+unit;
                if (due.Drink==0 && due.Tips==0)
                    hint=priorCounter.Deal>0 ? $"{Name(id)} · 이번만 {due.BreadPrice}골드 · {priorWait}초" :
                        hint+" · 짧게 눌러 건네기";
            }
            (string label,string detail,string note)=foldedTicket ? FoldedLine(id,waiting) : (full,null,null);
            if (firstVisit.HasValue && Store.Customer==BuyerStep.Leaving)
            {
                string greeting="새 손님 · "+Friends[(int)firstVisit.Value];
                // Tips, discounts, milk and branch proceeds have priority.
                // Keep the original long-press breakdown intact on a busy receipt.
                if (detail==null && note==null && !label.Contains("\n"))
                {
                    detail=FitsLabel(ticketDetail,greeting,ticketTimePixels) ? greeting : "새 손님";
                    if (Store.Continuous) hint+=" · "+Friends[(int)firstVisit.Value]+"의 첫 방문";
                }
            }
            RefreshHint(slip,hint);
            ticketInfo.text=label;
            ticketDetail.Tracking=ticketColumn && (nextTag>0 || ShowQueueTime) ?
                BakeryTheme.CompactTracking : 0;
            ticketDetail.text=detail;
            ticketDetail.gameObject.SetActive(detail!=null);
            ticketExtra.gameObject.SetActive(note!=null);
            if (note!=null) ticketExtra.text=note;
        }

        string TicketLine(Bread id,bool waiting)
        {
            int sent=Store.CheckoutBranch;
            if (sent>=0)
            {
                string paid=ticketTip>0 ? $"+{Store.LastPrice} (팁 {ticketTip} 포함)" : $"+{Store.LastPrice}골드";
                return $"본점 {paid}\n{SiteName(sent)} +{Store.Contract(sent).Price}골드";
            }
            if (Store.Wanted==Bread.None)
            {
                if (ticketTip>0) return $"+{Store.LastPrice}골드\n팁 {ticketTip}골드 포함";
                if (nextTag>0) return $"+{Store.LastPrice}골드\n다음 가격 {nextTag}골드";
                if (paidMilk>0) return $"+{Store.LastPrice}골드\n우유 원가 -{paidMilk}골드";
                return "+"+Store.LastPrice+"골드";
            }
            if (Store.CanServe) return Name(id)+"\n"+
                (priorCounter.Bill.Drink>0 ? "우유 세트 건네기" : "눌러서 건네기");
            if (waiting && priorWait>0)
            {
                if (priorCounter.Deal>0 && priorCounter.Bill.BreadPrice>0)
                    return "예산 "+Store.Limit+"골드\n남은 시간 "+priorWait+"초";
                if (Store.Stock(id)>0)
                    return Store.Cashier>=0 ? StaffName(Store.Cashier)+"가 계산 중이에요" : "금고가 가득 찼어요";
                string replacement=ReplacementStatus();
                return (replacement ?? Name(id)+" "+OrderProgress(run.Ticket))+"\n"+
                    Store.WaitingBehind+"명 대기 · "+priorWait+"초";
            }
            if (waiting && Store.Stock(id)>0) return Store.Limit+"골드까지요";
            return (Store.Special==id ? "추천 빵" : Name(id))+(shortRequest ? "\n주세요" : " 주세요");
        }

        int calendarDay, shiftHint;
        TableTray tableTray;
        string dateLabel, datePrompt;

        // Keep date, material reserve and purchase gap distinct. Measure again
        // on rotation. At most three lines fit inside the stationary button.
        void FitProject()
        {
            int room=Mathf.FloorToInt(dateCard.rectTransform.rect.width*scale*.92f*Theme.pressScale);
            string date=dateLabel ?? "";
            string prompt=datePrompt;
            bool stacked=false;
            if (!string.IsNullOrEmpty(prompt))
            {
                string caption=date+" · "+prompt;
                if (!FitsLabel(calendar,caption,room)) caption=date+" "+prompt;
                stacked=!FitsLabel(calendar,caption,room);
                if (!stacked) date=caption;
            }
            calendar.text=date;
            projectNotice.gameObject.SetActive(stacked);
            if (stacked) projectNotice.text=prompt;
            bool split=false;
            if (projectCaption!=null)
            {
                string offer=projectCaption+" "+projectAmount;
                if (stacked && !FitsLabel(projectName,offer,room))
                    offer=projectCaption+" "+projectAmount.Replace("골드","");
                split=!stacked && !FitsLabel(projectName,offer,room);
                projectName.text=split ? projectCaption+"\n"+projectAmount : offer;
            }
            // Use the same three baselines at desktop and phone density.
            // A multiline label can reserve more height for a line break.
            float splitAt=stacked ? .64f : split ? .66f : .5f;
            projectName.rectTransform.anchorMax=new Vector2(.96f,stacked ? .34f : splitAt);
            projectName.rectTransform.anchorMin=new Vector2(.04f,stacked ? .04f : split ? .012f : .14f);
            calendar.rectTransform.anchorMin=new Vector2(.04f,splitAt);
            calendar.rectTransform.anchorMax=new Vector2(.96f,stacked ? .94f : split ? .965f : .86f);
        }

        void RefreshHint(PaperSurface surface,string words)
        {
            if (surface.Hint==words) return;
            surface.Hint=words;
            if (hintOwner==surface) ShowHint(surface,words,false);
            else if (releasedHint==surface) HideNotice();
        }

        // A long project wraps at its price, never between digits. Store
        // the two parts so a rotation can reflow the same live projection.
        string projectCaption, projectAmount;
        void ProjectCaption(string description,string cost)
        {
            projectCaption=description;
            projectAmount=cost;
            FitCalendar();
        }

        // Opening the date shows the store. Only a separate confirmation
        // buys anything. The hold quote updates while sales and batches
        // continue, without cloning the book or forecasting a new day.
        void DrawCalendar(bool canDelegate,FitOut? next,Investment offer,WindowStyle style,int styleCost,int? reserve,
            TableTray tray)
        {
            int at=Store.Continuous ? Store.ShiftReview : -1;
            int hint=at<0 ? canDelegate ? 4 : 0 : Store.Role(at)!=Duty.Rest ? 1 : Store.RestMs(at)>0 ? 2 : 3;
            bool low=reserve>0;
            if (hint==0 && low) hint=Store.CanServe || Store.CanTakePayment(Store.Deal) ? 5 : 6;
            int price=next.HasValue ? offer.Cost : styleCost;
            bool plan=Store.Continuous && price>0;
            if (calendarDay==Store.Day && hint==shiftHint && shownGap==reserve && lastCash==Store.Cash &&
                shownProject==next && shownStyle==style && couldBuy==offer.Ready && tray.Matches(tableTray)) return;
            tableTray=tray;
            calendarDay=Store.Day;
            shiftHint=hint;
            string prompt=hint switch
            {
                1 => "교대", 2 => "휴식", 3 => "복귀", 4 => "진열",
                5 => "판매 먼저", 6 => $"사면 원가 {reserve} 부족", _ => "투자 보기"
            };
            if (tray.Reduced && hint==0)
                prompt=tray.Manual ? $"사면 {tray.Missing} 부족" : $"빵 {tray.Count}→{tray.Affordable}개";
            bool showPrompt=hint==6 || (hint!=0 ? Store.Day<10000 : plan && Store.Day<100);
            dateLabel=!showPrompt && Store.Day<100 ? Store.Day+"일차" : Gold(Store.Day)+"일";
            datePrompt=showPrompt ? prompt : null;
            FitCalendar();
            if (!Store.Continuous) return;
            string target=next.HasValue ? ShortProject(next.Value) : StyleName(style);
            string words;
            if (low) words=$"{target} 구매 시 다음 빵 원가 {reserve}골드 부족";
            else if (hint!=0) words=hint==4 ? "진열 담당과 다음 투자" : "알바 "+prompt+"와 다음 투자";
            else if (tray.Reduced) words=tray.Manual ?
                $"구매 후 {offer.Balance}골드 · {tray.Count}개엔 {tray.Missing} 부족" :
                $"구매 후 {offer.Balance}골드 · 첫 판 {tray.Count}개 → {tray.Affordable}개";
            else if (!plan) words="오늘 매출과 손님 대기";
            else if (Store.Cash<price) words=$"{target} {Count(price)}골드 · {Count(price-Store.Cash)}골드 더 필요";
            else if (next.HasValue && Store.WaitingForDay(next.Value)) words=target+" · 내일 한 번 더 확장할 수 있어요";
            else if (next.HasValue && Store.WaitingForKitchen(next.Value)) words=target+" · 진열을 마친 뒤 설치해요";
            else if (Store.PreviewTomorrow) words=target+" · 내일 쓸 수 있는 돈을 확인해요";
            else words=$"{target} {Count(price)}골드 · 구매 후 {Count(Store.Cash-price)}골드";
            RefreshHint(Surface(dateCard),words);
        }

        void DrawTrade(BakehouseView room,float dt)
        {
            DrawTap(dt);
            DrawMail();
            BayMarkers(room);
            bool live=Store.Continuous;
            editTables.gameObject.SetActive(live);
            var changed=seenDay==Store.Day && seenSales<Store.Sales;
            if (changed && lastCash>=0)
            {
                var id=Store.Completed!=lastCompleted && room.Visitor ? room.Visitor.position+Vector3.up*.6f :
                    BakehouseView.Centre(WorkPlace.Display);
                launch=((Vector2)room.Camera.WorldToScreenPoint(id)-last.min)/scale;
                coinTime=0;
            }
            // The extra is already in LastPrice. Keep the actual amount on
            // this ticket through the exit, even on the fourth sale when the
            // letter itself has expired. Never attribute a dispatch to it.
            if (seenDay!=Store.Day || lastCompleted!=Store.Completed)
            {
                bool counterSale=changed && Store.Completed==lastCompleted+1 && Store.LastSale!=Bread.None;
                ticketTip=counterSale ? Mathf.Max(0,Store.Report.AllTips-seenTips) : 0;
                paidMilk=counterSale && Store.Report.cups>seenCups ? Store.MilkCost : 0;
                // A goal or a first visit can replace the temporary notice.
                // Keep the next tag on the paid order until this guest leaves.
                nextTag=counterSale && priorCounter.Deal>0 ? Store.Price(Store.LastSale) : 0;
            }
            if (Store.Customer!=BuyerStep.Leaving)
            {
                nextTag=paidMilk=0;
                firstVisit=null;
            }
            seenCups=Store.Report.cups;
            seenTips=Store.Report.AllTips;
            seenDay=Store.Day;
            seenSales=Store.Sales;
            lastCompleted=Store.Completed;
            if (coinTime<1)
            {
                coinTime=Mathf.Min(1,coinTime+dt/.38f);
                flyingCoin.gameObject.SetActive(coinTime<1);
                Vector2 end=Vector2.up*Safe.sizeDelta.y+goldCard.rectTransform.anchoredPosition+
                    balanceCoin.rectTransform.anchoredPosition;
                float t=1-(1-coinTime)*(1-coinTime);
                var point=Vector2.Lerp(launch,end,t);
                point.y=Mathf.Min(Safe.sizeDelta.y-U(20),point.y+U(84)*4*t*(1-t));
                Place(flyingCoin.transform,0,0,point.x,point.y,U(36),U(36));
            }
            if (lastRate!=Store.PerMinute)
            {
                lastRate=Store.PerMinute;
                FitBalance();
            }
            // Share the floor bottleneck with the calendar sheet. A spare
            // showcase can be more urgent than the next room in the ladder.
            var advice=live ? Store.InspectCounter() : default;
            var next=advice.Project;
            var style=next.HasValue ? WindowStyle.Original : Store.NextStyle;
            int styleCost=Store.StyleCost(style);
            var project=next.HasValue ? Store.Project(next.Value) : default;
            int? reserve=next.HasValue ? Store.CounterReserveGap(project) : Store.StyleReserveGap(style);
            bool showWindow=styleCost>0 && Store.PreviewStyle(style);
            var tray=next==FitOut.Tables && reserve==0 ? run.FirstTrayAfterTables(project) : default;
            bool resize=!tray.Matches(tableTray);
            DrawCalendar(advice.Action==Suggestion.Assign && advice.Problem!=Pressure.Price,next,project,style,styleCost,reserve,tray);
            if (lastCash!=Store.Cash || shownProject!=next || shownStyle!=style || shownPin!=Store.TrackedProject ||
                couldBuy!=project.Ready || shownGap!=reserve || resize)
            {
                lastCash=Store.Cash;
                SetBalance(lastCash);
                shownProject=next;
                shownStyle=style;
                if (shownGap!=reserve) savedStep=-1;
                shownGap=reserve;
                couldBuy=project.Ready;
                shownPin=Store.TrackedProject;
                if (next.HasValue)
                {
                    var p=project;
                    bool countdown=p.Shortfall>0 && (shownPin.HasValue || p.Preview);
                    string amount=countdown ? Count(p.Shortfall)+"골드 더" : !shownPin.HasValue || tray.Reduced ? Count(p.Cost)+"골드" :
                        p.Ready ? reserve==0 ? "가능" : Count(p.Cost)+"골드" : p.Item<=FitOut.Oven ? "대기" : "내일";
                    ProjectCaption(ShortProject(p.Item),amount);
                    preview.sprite=PictureFor(p.Item);
                    preview.material=stock.Print(2,Pigment.Cocoa600);
                    Surface(dateCard).Paint(reserve==0 && !tray.Reduced ? Pigment.Mint500 : Pigment.Cream100);
                }
                else if (styleCost>0)
                {
                    string amount=showWindow && styleCost>lastCash ? Count(styleCost-lastCash)+"골드 더" : Count(styleCost)+"골드";
                    ProjectCaption(StyleName(style),amount);
                    preview.sprite=StyleArt(style);
                    preview.material=stock.Print(2,Pigment.Cocoa600);
                    Surface(dateCard).Paint(reserve==0 ? Pigment.Mint500 : Pigment.Cream100);
                }
                else
                {
                    Surface(dateCard).Paint(Pigment.Cream100);
                    projectAmount=projectCaption=null;
                    FitCalendar();
                    if (live) projectName.text="영업 현황";
                }
            }
            if (!live)
            {
                // Opening the doors changes the day state without a transaction.
                projectName.text=Store.Hours==ShopHours.Preparing ? "영업 준비" : Store.CanClose ? "결산 대기" : "영업 중";
            }
            bool show=!Arranging && (next.HasValue && next!=FitOut.Tables && project.Preview ||
                showWindow);
            preview.gameObject.SetActive(show);
            // The mission can dock beside the village entrance on a short
            // screen. Position the investment picture after that final fit.
            // Use the existing second line while a helper is due. An active
            // second oven always gets that line back, even on the same second.
            var bake=Store.SideBatch;
            bool baking=Store.Step==BakeStep.InOven;
            int runner=baking && bake.Empty && Store.RunnerCanCollect ? Store.Runner : -1;
            int seconds=bake.Empty ? 0 : (bake.left+999)/1000;
            ShowOvenStatus(baking,bake.Empty ? Bread.None : bake.bread,seconds,runner);
        }

        bool twoGauges, stackOven;
        int sideSeconds, statusRunner=-1, ovenPieces;
        Bread sideBread, ovenLoaf;

        void ShowOvenStatus(bool baking,Bread bread,int seconds,int runner)
        {
            // With two ovens the silhouettes distinguish trays. Otherwise
            // use the free line for the paid order, apart from the hand keys.
            var loaf=baking && Store.Automatic && bread==Bread.None && runner<0 ? Store.Batch.Id : Bread.None;
            int pieces=loaf==Bread.None ? 0 : Store.Count;
            bool both=baking && (bread!=Bread.None || runner>=0 || loaf!=Bread.None);
            if (seconds==sideSeconds && statusRunner==runner && sideBread==bread && twoGauges==both &&
                ovenLoaf==loaf && ovenPieces==pieces) return;
            bool changeHeight=twoGauges!=both || stackOven && both && (sideBread==Bread.None)!=(bread==Bread.None);
            ovenLoaf=loaf;
            ovenPieces=pieces;
            sideSeconds=seconds;
            statusRunner=runner;
            sideBread=bread;
            if (changeHeight)
            {
                twoGauges=both;
                FitOvenStatus();
            }
            WriteOvenStatus();
        }

        void WriteOvenStatus()
        {
            kitchenStatus.text=sideBread!=Bread.None ? (narrowCue ? "" : "보조 ")+Name(sideBread)+
                (stackOven ? "\n" : " ")+sideSeconds+"초" :
                statusRunner>=0 ? StaffName(statusRunner)+" 진열" :
                ovenLoaf!=Bread.None ? Name(ovenLoaf)+" "+ovenPieces+"개" : "";
        }

        void FitOvenStatus()
        {
            var rect=timerPaper.rectTransform;
            stackOven=rect.rect.width*scale/pixelsPerPoint < BakeryTheme.StandaloneLabel;
            kitchenStatus.gameObject.SetActive(twoGauges);
            // Only the second oven needs a third line on short screens.
            // Keep the main countdown beside the bar, above the bread name.
            bool three=twoGauges && stackOven && sideBread!=Bread.None;
            rect.sizeDelta=new Vector2(rect.sizeDelta.x,three ? Mathf.Max(Touch,U(112)) : U(twoGauges ? 92 : 64));
            kitchenStatus.rectTransform.anchorMin=new Vector2(.025f,three ? .025f : .06f);
            kitchenStatus.rectTransform.anchorMax=new Vector2(.975f,three ? .66f : twoGauges ? .48f : .64f);
            float y=three ? .285f*rect.sizeDelta.y : twoGauges ? U(20) : 0;
            void Raise(RectTransform part) => part.anchoredPosition=new Vector2(part.anchoredPosition.x,y);
            Raise(timeIcon.rectTransform);
            Raise(timeTrack.rectTransform);
            Raise(minutesLeft.rectTransform);
        }

        string PressureNote(Advice a,out bool compare)
        {
            compare=false;
            switch (a.Problem)
            {
                case Pressure.Price:
                    if (a.Action==Suggestion.Assign)
                    {
                        var till=Store.CompareRegister();
                        return till.Pieces==0 && till.Margin==0 ? "할인해도 지금 팔 수 있는 빵은 늘지 않아요." :
                            $"계산을 맡기면 판매 {Signed(till.Pieces)}개 · 예상 이익 {Signed(till.Margin)}골드";
                    }
                    return a.Action==Suggestion.Match ? $"예산 {Store.Deal}골드 · 이번만 깎아 줄까요?" :
                    Store.Deal>0 ? "금고가 가득 찼어요. 먼저 골드를 써요." :
                    a.Bread!=Bread.None ? Name(a.Bread)+" 값이 예산을 넘어요." : "예산에 맞춰 줄 계산 담당이 필요해요.";
                case Pressure.OffMenu: return Name(a.Bread)+" 보충 목표가 0개예요.";
                case Pressure.Full: case Pressure.ShortOfFunds:
                    if (Store.Sample) return "밀가루 가게에서 치즈빵 한 개를 지원해요.";
                    var why=a.Problem==Pressure.Full ? "빈칸 없음" : "재료비 부족";
                    if (a.Action==Suggestion.Offer) return why+" · "+Name(a.Bread)+"은 예산에 맞아요.";
                    if (a.Action==Suggestion.Introduce) return $"{why} · {Name(a.Bread)} {Store.Stock(a.Bread)}개 남았어요.";
                    return why+" · 남은 빵을 메뉴에 올려요.";
                case Pressure.SoldOut:
                    if (run.Ticket==TicketPrep.Reserved) return Name(a.Bread)+" 다음 판을 예약했어요.";
                    if (run.Ticket==TicketPrep.Picking) return Name(a.Bread)+" 재료를 담고 있어요.";
                    if (run.Ticket==TicketPrep.Bowl) return Name(a.Bread)+" 재료가 준비됐어요.";
                    return Name(a.Bread)+" 품절 · 지금 한 판 구워요.";
                case Pressure.Ready: return "지금 빵을 건네면 기다리지 않아요.";
                case Pressure.Late when a.Action==Suggestion.Assign:
                case Pressure.Busy when a.Action==Suggestion.Assign:
                    int runner=Store.RunnerCandidate;
                    if (runner==Store.Cashier && Store.ClerkMatches>0)
                        return $"진열을 맡기면 할인 {Store.ClerkMatches}건은 직접 해요.";
                    return runner==Store.Cashier ? "계산대를 비우고 꺼내기·진열을 맡겨요." :
                        $"{StaffName(runner)}에게 꺼내기와 진열을 맡길 수 있어요.";
                case Pressure.Busy:
                    if (Store.Delivery.Pieces(a.Bread)>0) return "진열 담당이 빵을 옮기고 있어요.";
                    if (run.Ticket==TicketPrep.Kneading) return Name(a.Bread)+" 반죽을 만들고 있어요.";
                    if (run.Ticket==TicketPrep.Dough) return "반죽이 끝났어요. 화덕에 넣어 주세요.";
                    if (Store.Step==BakeStep.InOven && Store.Batch.Id==a.Bread && Store.RunnerCanCollect)
                        return StaffName(Store.Runner)+"가 꺼내서 진열해요. 직접 꺼내도 돼요.";
                    return "굽는 동안 손님이 기다리고 있어요.";
                case Pressure.Late:
                    if (a.Action!=Suggestion.Rest) return Store.Step==BakeStep.OnTray ?
                        "치즈가 든 빵을 진열대에 놓아요." : "구운 빵을 꺼내 진열해요.";
                    int tired=Store.NeedsRest;
                    return Store.Cashier==tired && Store.ClerkMatches>0 ?
                        $"쉬면 계산대가 비어요 · 할인 가능 {Store.ClerkMatches}건" :
                        $"{StaffName(tired)} 휴식 {RestSeconds(tired)}초면 피로가 풀려요.";
                case Pressure.Clear when a.Action==Suggestion.Send: return Name(a.Bread)+" · 지점에 보낼 수 있어요.";
                default:
                    if (Store.PreviewTomorrow) return "내일 첫 주문 · "+Name(Store.Upcoming(1));
                    if (Store.Special!=Bread.None) return Name(Store.Special)+" 추천 판매마다 팁 1골드";
                    var bread=Store.SuggestSpecial;
                    var forecast=Store.CompareSign(bread,true);
                    // Give the decision its context, without promising an
                    // estimated sale or taking space from a live counter tip.
                    var sample=Store.RecentChange;
                    if (forecast.Difference==0 && sample.Complete)
                    {
                        compare=true;
                        if (sample.kind==ChangeKind.Menu)
                            return "손님 네 명이 다녀갔어요. 이 메뉴를 유지할까요?";
                        int oldTag=BakeryBusiness.TagPrice(sample.bread,sample.before);
                        int newTag=BakeryBusiness.TagPrice(sample.bread,sample.after);
                        return $"{Name(sample.bread)} {oldTag}→{newTag}골드 · 이 가격을 유지할까요?";
                    }
                    return Name(bread)+" 추천 시 "+SignForecast(forecast);
            }
        }

        bool FollowDough(Advice a) => a.Problem==Pressure.Busy && a.Bread==Store.Wanted &&
            run.Ticket==TicketPrep.Dough && run.TicketStop==WorkPlace.Oven;

        string ShortAction(Advice a) => a.Action switch
        {
            Suggestion.Prepare when run.CanAskMill => "무료 반죽",
            Suggestion.Price => "가격 비교", Suggestion.Goal => "재고 조정", Suggestion.Match => "이번만 할인",
            Suggestion.Offer => "손님 응대", Suggestion.Introduce => "다음 손님에게 소개",
            Suggestion.Assign => a.Problem==Pressure.Price ? "계산 담당 보기" : "진열 담당 보기",
            Suggestion.Rest => "업무 나누기",
            _ when FollowDough(a) => FollowTicket(),
            Suggestion.Collect when run.Pending>0 => "주방 보기",
            Suggestion.Prepare when a.Bread==Store.Wanted && run.Ticket!=TicketPrep.Missing => FollowTicket(),
            Suggestion.Prepare => "재료 담기", Suggestion.Collect => Store.Step==BakeStep.Ready ? "직접 꺼내기" : "진열하기",
            Suggestion.Send => "지점 납품", Suggestion.Serve => "빵 건네기", Suggestion.Ledger => "가게 장부", _ => "메뉴판 편집"
        };

        void HelpCounter(Advice a)
        {
            if (FollowDough(a)) { ContinueTicket(); return; }
            switch (a.Action)
            {
                case Suggestion.Price: prior=Page.Advice; chosenBread=a.Bread; ShowPage(Page.Tags); return;
                case Suggestion.Goal:
                    if (run.CanRefillTicket) TicketGoal();
                    else Select(a.Bread);
                    return;
                case Suggestion.Match:
                    if (Store.Haggle()) { Post(Foley.Coins); gateRest=GateRest; }
                    ShowPage(Page.Floor); return;
                case Suggestion.Introduce: Introduce(); return;
                case Suggestion.Offer: ShowPage(Store.Customer==BuyerStep.Waiting ? Page.Customer : Page.Ledger); return;
                case Suggestion.Assign: case Suggestion.Rest:
                    worker=a.Action==Suggestion.Rest ? Store.NeedsRest :
                        a.Problem!=Pressure.Price ? Store.RunnerCandidate : Store.CanAssign(0,Duty.Register) ? 0 : 1;
                    ShowPage(Page.Schedule);
                    return;
                case Suggestion.Prepare:
                    if (run.CanAskMill) { AskMill(); return; }
                    if (a.Bread==Store.Wanted && run.Ticket!=TicketPrep.Missing) { ContinueTicket(); return; }
                    if (!run.CanPrepare) { ShowPage(Page.Floor); return; }
                    var shown=run.BatchOffer;
                    if (shown.Count>0 && shown.Id==a.Bread && shown.ByHand && !shown.Suggested)
                    {
                        if (run.PickQuotedRecipe(shown)) FinishRecipe(a.Bread,a.Bread);
                        else ShowPage(Page.Advice);
                        return;
                    }
                    ChooseBread(a.Bread); return;
                case Suggestion.Collect:
                    ShowPage(Page.Floor);
                    if (run.Pending==0) Order(Store.Step==BakeStep.Ready ? WorkPlace.Oven : WorkPlace.Display);
                    return;
                case Suggestion.Send: ShowPage(Page.Dispatch); return;
                case Suggestion.Serve: ShowPage(Page.Floor); HandOver(); return;
                case Suggestion.Ledger: ShowPage(Page.Ledger); return;
                default: proposed=Store.MenuSelection; ShowPage(Page.Menu); return;
            }
        }

        public bool HandOver()
        {
            if (!Store.Serve()) return false;
            Post(Foley.Coins);
            gateRest=GateRest;
            return true;
        }

        // Keep service on the left and investment on the right. Highlight
        // the shortcut with the same ink as its explanation, never a passive
        // trip to the ledger when a tray is already on its way.
        bool CanHelpNow(Advice a)
        {
            if (FollowDough(a)) return true;
            if (!a.CounterFirst) return false;
            if (a.Action==Suggestion.Collect) return run.Pending==0;
            if (a.Action!=Suggestion.Prepare || run.CanAskMill) return true;
            return run.Ticket==TicketPrep.Missing ? run.CanPrepare : run.TicketStop!=WorkPlace.Floor;
        }

        string AfterPurchase(InvestmentBudget budget)
        {
            string day=budget.Tomorrow ? "내일 " : "";
            string cost=Name(budget.Bread)+" 원가";
            return $"{day}{cost} {budget.Missing}골드 부족";
        }

        // The sample is observed trade. Report the changed item's own orders,
        // not every visitor, and keep sign forecasts in the advice above.
        string CounterResult(CounterSample sample,bool compact=false)
        {
            if (sample.Active && sample.guests>0)
            {
                string what=sample.kind==ChangeKind.Price ? Name(sample.bread) : "메뉴";
                if (sample.orders==0) return $"{what} 주문 없음 · 새 손님 {sample.guests}명";
                string reason=sample.tooDear>0 ? $"예산 초과 {sample.tooDear}건" :
                    sample.empty>0 ? $"품절 {sample.empty}건" :
                    sample.cheaper>0 ? $"할인 {sample.cheaper}건" :
                    sample.swapped>0 ? $"다른 빵 {sample.swapped}건" : $"{Count(sample.receipts)}골드";
                return compact ? $"{what} 판매 {sample.bought}/{sample.orders} · {reason}" :
                    $"{what} {sample.orders}건 중 {sample.bought}건 판매 · {reason}";
            }
            var report=Store.Report;
            if (report.assists==0 && Store.ClerkSales==0 && Store.AssistantBatches==0 && report.AllTips==0)
                return compact ? $"매출 {Count(Store.Sales)} · 이익 {Signed(Store.Profit)}" :
                    $"매출 {Count(Store.Sales)}골드 · 이익 {Signed(Store.Profit)}골드";
            string work="";
            void Item(string entry) => work+=work.Length==0 ? entry : (compact ? "  " : " · ")+entry;
            if (report.assists>0) Item(compact ? $"직접 {report.assists}" : $"직접 {report.assists}개");
            if (Store.ClerkSales>0) Item(compact ? $"계산 {Store.ClerkSales}" : $"알바 계산 {Store.ClerkSales}개");
            if (Store.AssistantBatches>0) Item(compact ? $"진열 {Store.AssistantBatches}판" : $"알바 진열 {Store.AssistantBatches}판");
            if (report.AllTips>0) Item($"팁 {report.AllTips}골드");
            return work;
        }

        void TradePage()
        {
            var a=Store.InspectCounter();
            int review=Store.ShiftReview;
            Panel(MenuW,U(196+BakeryTheme.Tight)+Row);
            var sample=Store.RecentChange;
            Title("가게 한눈에");
            if (Store.Tables==4)
            {
                var window=HeaderKey("Milk sets",null,()=>ShowPage(Page.Window),Touch,PaperRole.Icon);
                // The selected stroke takes four units on the 56-unit key.
                // Leave the full touch target and split its print above the rim.
                bool small=Touch<U(72);
                float icon=U(small ? Theme.body : BakeryTheme.KeyArt);
                Draw(Face(window),art.IngredientPicture(Ingredient.Milk),0,U(small ? BakeryTheme.Related : BakeryTheme.Tight),icon,icon);
                Caption(Face(window),"세트",Theme.minimum,.05f,small ? .06f : .02f,.95f,small ? .46f : .42f);
                Surface(window).Hint="창가 우유 세트와 판매 내역";
                if (Store.OfferMilk) Surface(window).Paint(Pigment.Mint500,true);
            }
            if (sample.Active)
            {
                var read=SplitLink("Read reaction","손님 반응",$"{sample.guests}/{CounterSample.Size}명",
                    ()=>ShowPage(Page.Reaction));
                Surface(read).Hint=sample.kind==ChangeKind.Price ?
                    "이전 가격과 비교하고 유지하거나 되돌려요." : "이전 메뉴와 비교하고 유지하거나 되돌려요.";
                if (sample.Complete) Surface(read).Paint(Pigment.Mint500);
            }
            TopLink("Edit menu","메뉴판",()=>{ proposed=Store.MenuSelection; ShowPage(Page.Menu); });
            float shiftWidth=Mathf.Max(Touch,U(232)), side=review<0 ? 0 : shiftWidth+Gap;
            float area=Inner-side;
            float left=-Inner*.5f;
            float block=FirstY-FooterY-Row-ActionHeight*.5f-Gap;
            // Keep the leading item clear of the rounded edge, even when
            // the home bar takes space away from all three 16 pt rows.
            float oneLine=BakeryTheme.BodyPoints*pixelsPerPoint/scale;
            float minimum=oneLine*Theme.leading+U(BakeryTheme.ReadingInset);
            // On a short display, split the spare height between the
            // recommendation and the line before the three action keys.
            float air=Mathf.Clamp(block-minimum-3*oneLine*Theme.leading,0,U(BakeryTheme.Tight));
            float row=Mathf.Min(Mathf.Max(TextRow,oneLine*Theme.leading),
                (block-air-Mathf.Max(minimum,TextRow))/3);
            float lead=block-air-3*row;
            float start=FirstY-lead;
            // Reserve a common label gutter instead of one run of prose.
            // The shift link ends above the investment line. A forecast
            // or a warning must leave room for its final amount and unit.
            float inset=U(BakeryTheme.Related);
            Text Summary(string heading,string words,int index)
            {
                float y=start-(index+.5f)*row;
                float gutter=U(BakeryTheme.HeadingArt);
                Label(Leaf,heading,Theme.caption,left+inset+gutter*.5f,y,gutter,row,
                    TextAnchor.MiddleLeft).color=Theme[Pigment.Cocoa600];
                float span=(index==2 ? Inner : area)-inset-gutter;
                return Label(Leaf,words,Theme.body,left+inset+gutter+span*.5f,y,span,row,TextAnchor.MiddleLeft);
            }
            bool help=CanHelpNow(a);
            string why=PressureNote(a,out bool compare);
            int shortfall=run.TrayShortfall;
            bool resize=shortfall>0 && a.Action==Suggestion.Prepare;
            if (resize)
            {
                why=$"{Name(Store.Pinned.Id)} {Store.Portions}개 · 재료비 {shortfall}골드 부족";
                help=true;
            }
            if (compare) help=true;
            float size=Mathf.Min(lead-U(BakeryTheme.Tight),U(BakeryTheme.HeadingArt));
            var note=Note("Counter advice",left+area*.5f,FirstY-lead*.5f,area,lead-U(BakeryTheme.Tight));
            float available=area-2*inset;
            var text=Label(note.transform,why,Theme.body,0,0,available,lead-U(BakeryTheme.Tight),TextAnchor.MiddleLeft);
            if (available>=text.preferredWidth+size+inset)
            {
                var icon=compare ? sample.kind==ChangeKind.Price ? art.RecipePicture(sample.bread) : art.Tool("basket") :
                    a.Bread!=Bread.None ? art.RecipePicture(a.Bread) :
                    art.Tool(help ? "pose_surprise" : "pose_kneading");
                Draw(note.transform,icon,-available*.5f+size*.5f,0,size,size);
                Position(text.transform,(size+inset)*.5f,0,available-size-inset,lead-U(BakeryTheme.Tight));
            }
            string stock=a.Orders==0 ? "새 주문 대기 중" : a.Missing==0 ?
                $"주문 {a.Orders}건 모두 준비됨" : $"주문 {a.Orders}건 중 {a.Missing}건 부족";
            Summary("지금",$"{stock} · 분당 {Signed(Store.PerMinute)}골드",0);
            var result=Summary(sample.Active && sample.guests>0 ? "실적" : "오늘",CounterResult(sample),1);
            if (result.preferredWidth+U(BakeryTheme.ReadingInset)>result.rectTransform.rect.width)
                result.text=CounterResult(sample,true);
            var p=a.Project;
            var budget=p.HasValue ? Store.BudgetFor(p.Value) : default;
            var tray=p==FitOut.Tables && budget.Missing==0 ? run.FirstTrayAfterTables(budget.Offer) : default;
            bool low=budget.Missing>0 || tray.Reduced;
            string windowNote=null;
            if (!p.HasValue && Store.CanDecorate) windowNote=WindowAdvice(out low);
            // Show the consequence where the player can already choose
            // between serving and opening the separate investment sheet.
            Summary(Store.TrackedProject.HasValue ? "목표" : "투자",windowNote ?? (tray.Reduced ?
                (tray.Manual ? $"테이블을 사면 {tray.Count}개에 {tray.Missing}골드 부족" :
                    $"테이블을 사면 첫 판 {tray.Count}개 → {tray.Affordable}개") :
                low ? "구매하면 "+AfterPurchase(budget) :
                p.HasValue && Store.SaleBeforeProject(p.Value,out var ticket) ? TicketBudget(ticket,0) :
                p.HasValue ? Benefit(p.Value) : "모든 지점이 문을 열었어요."),2);
            var y=FooterY+Row;
            if (review>=0)
                ShiftLink(review,FirstY-(block-air-row)*.5f,shiftWidth,
                    Mathf.Max(Touch,Mathf.Min(2*TextRow,block-air-row)));
            WithSymbol(Key(Leaf,"Letter",()=>ShowPage(Page.Post),-StepX,y,CardW,ActionHeight,
                Store.HasLetter ? "새 편지" : "단골 편지"),Theme.letter);
            if (p.HasValue)
                WithSymbol(Key(Leaf,"Compare projects",()=>ShowPage(Page.Investments),0,y,CardW,ActionHeight,"투자 비교"),art.Tool("shop"));
            else WithSymbol(Key(Leaf,"Work bench",()=>ShowPage(Page.Equipment),0,y,CardW,ActionHeight,"가게 설비"),art.Tool("oven"));
            var featured=Store.PreviewTomorrow ? Store.Featured.Id : Store.SuggestSpecial;
            WithSymbol(Key(Leaf,"Special",()=>Select(featured),StepX,y,CardW,ActionHeight,
                (Store.PreviewTomorrow ? "내일 " : "추천 ")+Name(featured)),art.RecipePicture(featured));
            if (resize) Footer("Resize tray","수량 조절",()=>ShowPage(Page.Portions),-1);
            else if (compare)
                Footer("Review decision",sample.kind==ChangeKind.Price ? "가격 비교" : "메뉴 비교",
                    ()=>ShowPage(Page.Compare),-1);
            else if (a.Action==Suggestion.Rest && review==Store.NeedsRest)
                Footer("Quick help","가게 장부",()=>ShowPage(Page.Ledger),-1,false);
            else
            {
                Footer("Quick help",ShortAction(a),()=>HelpCounter(a),-1,help);
            }
            if (p.HasValue)
            {
                var offer=budget.Offer;
                string price=offer.Shortfall>0 ? $"{offer.Shortfall}골드 더" : Count(offer.Cost)+"골드";
                Footer("Next project",ShortProject(offer.Item)+" "+price,()=>
                {
                    selection=offer.Item;
                    ShowPage(Page.Plan);
                },1,!help && !low && offer.Ready);
            }
            else if (Store.CanDecorate) Footer("Window styles","창가 꾸미기",OpenStyles,1,!help && !low);
            else Footer("View team","알바 관리",()=>ShowPage(Page.Team),1,!help);
        }

        static string MenuSummary(int menu)
        {
            if (menu==0) return "기본 메뉴";
            var list=new System.Collections.Generic.List<string>();
            foreach (var recipe in ShopMenu.All)
                if ((menu & 1<<(int)recipe.Id)!=0) list.Add(recipe.Name);
            return string.Join(" · ",list);
        }

        // Single-loaf boards should name the bread they are about to
        // keep or restore. Share the same portrait and title on market day.
        void BoardHeading(Transform card,int menu,string label,float width,bool current)
        {
            int count=BakeryBusiness.MenuCount(menu);
            if (count==1)
            {
                foreach (var recipe in ShopMenu.All)
                {
                    if ((menu & (1<<(int)recipe.Id))==0) continue;
                    ComparisonLabel(card,art.RecipePicture(recipe.Id),label+" · "+recipe.Name+"만",width,current);
                    return;
                }
            }
            string title=menu==0 ? "기본 메뉴" : count+"종";
            ComparisonLabel(card,art.Tool("basket"),label+" · "+title,width,current);
        }

        void ReactionPage()
        {
            var c=Store.RecentChange;
            if (!c.Active) { BackPage(); return; }
            bool price=c.kind==ChangeKind.Price;
            Panel(MenuW,U(280));
            Title(price ? Name(c.bread)+" 가격을 바꾼 뒤" : "메뉴판을 바꾼 뒤");
            TopLink("Compare reaction",Store.PreviewTomorrow ? "내일 예상" : "판매 예상",()=>ShowPage(Page.Compare));
            string tags=price ? $"{BakeryBusiness.TagPrice(c.bread,c.before)}골드에서 "+
                $"{BakeryBusiness.TagPrice(c.bread,c.after)}골드로" : "지금 "+MenuSummary(c.after);
            Line(price ? tags+"   ·   새 손님 "+c.guests+"/"+CounterSample.Size+"명" : tags,FirstY-U(16),Theme.caption);
            // A visit is counted when it ends. An empty sample isn't a
            // failed sale and an unrelated order isn't a price refusal.
            if (c.orders==0)
            {
                bool waiting=c.guests==0;
                var card=Note("Waiting for orders",0,FirstY-U(108),Inner,U(140)).transform;
                float size=U(BakeryTheme.SectionArt), edge=U(BakeryTheme.ReadingInset);
                float offset=size+edge;
                Draw(card,waiting ? art.Tool("pose_kneading") : art.RecipePicture(c.bread),
                    -Inner*.5f+edge+size*.5f,0,size,size);
                string heading=waiting ? "새 손님을 기다려요" : Name(c.bread)+" 주문이 없었어요";
                string detail=waiting ? c.skipTicket ? "이미 받은 주문은 빼고 다음 손님부터 세요." :
                    "손님이 계산하거나 돌아가면 한 명씩 세요." :
                    "가격 때문에 돌아간 손님으로 세지 않아요.";
                Label(card,heading,Theme.body,offset*.5f,U(Theme.caption),
                    Inner-offset-2*edge,TextRow,TextAnchor.MiddleLeft);
                Label(card,detail,Theme.caption,offset*.5f,-U(Theme.caption),
                    Inner-offset-2*edge,TextRow,TextAnchor.MiddleLeft);
            }
            else
            {
                float w=(Inner-Theme.cardGap)/2;
                void Result(int side,Sprite picture,string title,string amount,string detail)
                {
                    var card=Note(title,side*(w+Theme.cardGap)/2,FirstY-U(108),w,U(140)).transform;
                    ComparisonLabel(card,picture,title,w);
                    Label(card,amount,Theme.body,0,0,w-2*U(BakeryTheme.Related),TextRow);
                    Label(card,detail,Theme.body,0,-U(40),w-2*U(BakeryTheme.Related),TextRow);
                }
                int lost=c.orders-c.bought-c.swapped;
                string sale=c.bought>0 ? $"판매 {c.bought}건 · {Count(c.receipts)}골드" : "주문한 빵 판매 없음";
                // The observation records the amount received, not its breakdown.
                // Don't suggest that a set or a tip came with a particular sale.
                int full=c.bought-c.cheaper;
                string paid=c.cheaper>0 ? full>0 ? $"제값 {full}건 · 할인 {c.cheaper}건" : $"할인 {c.cheaper}건" :
                    full>0 ? $"제값 {full}건" : c.swapped>0 ?
                    "대체 판매는 장부에서" : "받은 금액이 없어요";
                Result(-1,price ? art.RecipePicture(c.bread) : art.Tool("basket"),$"주문 {c.orders}건",sale,paid);
                string reason=c.tooDear>0 && c.empty>0 ? $"예산 초과 {c.tooDear} · 품절 {c.empty}" :
                    c.tooDear>0 ? $"예산 초과 {c.tooDear}건" : c.empty>0 ? $"품절 {c.empty}건" :
                    lost>0 ? $"그 외 {c.Passed}건" : c.swapped>0 ? "다른 빵도 팔았어요" : "모두 팔았어요";
                string more=c.Passed>0 && c.Passed!=lost ? $"기타 {c.Passed}건" : "";
                if (c.swapped>0) more+=(more=="" ? "" : " · ")+$"다른 빵 {c.swapped}건";
                if (more=="") more=c.tooDear>0 ? "빵값을 비교해 보세요" : c.empty>0 ? "보충 목표를 확인해 보세요" :
                    lost>0 ? "예산과 재고는 충분해요" : c.Complete ? "네 명의 반응을 모았어요" :
                    $"다음 {CounterSample.Size-c.guests}명도 지켜봐요";
                Result(1,art.Tool("book"),lost>0 ? $"놓친 주문 {lost}건" : "놓친 주문 없음",reason,more);
            }
            Line(price ? c.orders==0 ? "위에서 두 가격의 예상 판매를 비교해 보세요." :
                "이 빵을 찾은 손님만 세요. 금액은 실제 매출이에요." :
                $"새 손님 {c.guests}/{CounterSample.Size}명 · 자리를 비운 동안의 판매는 따로 세요.",FirstY-U(204),Theme.body);
            Line(price ? "가격을 되돌려도 받은 주문과 매출은 그대로예요." :
                "이전 "+MenuSummary(c.before),FirstY-U(244),Theme.caption);
            ReactionActions(c);
        }

        void DealPage()
        {
            if (!Store.CompareDeal(out var offer)) { ShowPage(Page.Floor); return; }
            Panel(MenuW,U(292));
            // Both choices settle the bill above. Only compare later orders below.
            var bill=offer.Bill;
            Title(Name(offer.Bread));
            string parts=bill.Drink>0 ? $" · 우유 {bill.Drink}" : "";
            if (bill.Tips>0) parts+=$" · 팁 {bill.Tips}";
            bool refill=offer.CanRefill && Store.Listed(offer.Bread);
            float receipt=U(304), right=Inner*.5f-headerReserve-receipt*.5f;
            float offset=parts.Length==0 ? 0 : .5f*TextRow;
            CoinLabel(Leaf,$"결제 {Count(bill.Payment)}골드",right,HeadingY+offset,receipt,
                U(Theme.body),Theme.body,TextRow);
            if (parts.Length>0)
                Label(Leaf,$"빵 {bill.BreadPrice}{parts}",Theme.caption,right,HeadingY-offset,receipt,TextRow)
                    .color=Theme[Pigment.Cocoa600];
            headerReserve+=receipt+Gap;
            if (refill)
            {
                var link=TopLink("Compare deal refill","보충 비교",()=>
                {
                    pendingDeal=offer;
                    chosenBread=offer.Bread;
                    ShowPage(Page.Target);
                });
                Surface(link).Hint="보충 목표에 따라 달라질 이익을 봐요.";
            }
            string when=offer.Tomorrow ? "내일" : "오늘 남은";
            string basis=!offer.Supply.Automatic ? "직접 굽기" : $"보충 목표 {offer.Supply.Target}개";
            hintLine=Line($"{when} 주문 {offer.Keep.Requests}건  ·  {basis}  ·  꾹 눌러 매출과 원가 보기",
                FirstY-U(20),Theme.caption);
            float w=(Inner-Gap)/2;
            void Option(int side,string label,int price,MenuEstimate next)
            {
                var card=Note(label,side*(w+Gap)/2,FirstY-U(132),w,U(168)).transform;
                ComparisonLabel(card,side<0 ? art.RecipePicture(offer.Bread) : art.Tool("book"),label,w,height:56);
                Label(card,$"예상 이익 {Count(next.CoveredMargin)}골드",Theme.body,0,U(16),w-U(20),TextRow);
                Label(card,$"가격표 {Count(price)}골드",Theme.caption,0,-U(20),w-U(20),TextRow).color=Theme[Pigment.Cocoa600];
                Label(card,$"수요 {next.Buyers}명 · 최대 {next.Covered}개",Theme.caption,0,-U(56),w-U(20),TextRow).color=Theme[Pigment.Cocoa600];
            }
            Option(-1,"이번만 할인",Store.Price(offer.Bread),offer.Keep);
            Option(1,"가격표 변경",bill.BreadPrice,offer.Change);
            var comparison=offer.Following;
            int people=comparison.Buyers, gain=comparison.Margin;
            string delta=offer.Keep.Requests==0 ? (offer.Tomorrow ? "내일은 이 빵 주문이 없어요." : "오늘은 이 빵 주문이 더 없어요.") :
                offer.Change.Buyers>0 && offer.Change.Covered==0 ?
                    refill ? "보충 목표를 올리면 더 팔 수 있어요." :
                    "이번에 다 팔려요. 다음 빵은 직접 구워 주세요." :
                !offer.Supply.Automatic && comparison.Limited && people>0 && gain>=0 ?
                    $"준비한 {offer.Supply.Ready}개 기준 · 판매 {Signed(people)}개 · 이익 {Signed(gain)}골드" :
                people==0 && gain==0 ? "판매 수와 이익이 같아요." :
                people==0 ? $"가격을 내려도 판매량은 같아요 · 이익 {Signed(gain)}골드" :
                comparison.MoreSalesForLessProfit ? $"{people}개 더 팔아도 이익은 {-gain}골드 줄어요." :
                $"가격 변경  ·  판매 {Signed(people)}개 · 이익 {Signed(gain)}골드";
            blockedNote=Ribbon(delta,FirstY-U(252));

            void Sell(bool change)
            {
                if (!Store.AcceptDeal(offer,change))
                {
                    ShowPage(Page.Floor);
                    Notify("주문이 달라졌어요. 손님을 다시 확인해요.");
                    return;
                }
                gateRest=GateRest;
                Post(Foley.Coins);
                ShowPage(Page.Floor);
                Notify(change ? $"가격표 변경 · 다음부터 {Store.Price(offer.Bread)}골드" :
                    $"이번만 할인 · 가격표 {Store.Price(offer.Bread)}골드 유지");
            }
            void Choice(string id,string words,bool change,MenuEstimate next,MenuChoice side)
            {
                var key=Payment(id,words,()=>Sell(change),change ? 1 : -1,comparison.Advantage==side);
                string tag=change ? "변경" : "유지";
                Surface(key).Hint=$"{tag}  ·  매출 {Count(next.CoveredReceipts)} · 재료비 {Count(next.CoveredMaterials)} · 이익 {Count(next.CoveredMargin)}골드";
            }
            Choice("Sell once","이번만 깎기",false,offer.Keep,MenuChoice.Keep);
            Choice("Change tag and sell","바꿔서 팔기",true,offer.Change,MenuChoice.Change);
        }

        void CompareReaction()
        {
            var c=Store.RecentChange;
            if (!Store.CompareChange(c,out var keep,out var undo)) { ShowPage(Page.Advice); return; }
            bool price=c.kind==ChangeKind.Price;
            var comparison=new SalesComparison(keep,undo,Store.Automatic);
            bool stocked=comparison.Limited;
            // Reserve the complete refill target below the two comparison cards.
            // At 320 pt high, a fixed row otherwise cuts into their bottom edge.
            float cardHeight=U(stocked ? 128 : 136);
            float cardCenter=U(40)+cardHeight*.5f;
            float refill=Mathf.Max(U(228),cardCenter+cardHeight*.5f+Gap+Touch*.5f);
            Panel(MenuW,stocked ? Mathf.Max(U(280),refill+Touch*.5f) : U(280));
            Title(price ? Name(c.bread)+" 가격 비교" : "메뉴별 판매 비교");
            TopLink("See reaction","실제 반응",()=>ShowPage(Page.Reaction));
            string when=Store.PreviewTomorrow ? "내일 주문" : "남은 주문";
            string bread=price ? Name(c.bread) : "전체 메뉴";
            int people=comparison.Buyers, gold=comparison.Margin;
            string basis=Store.Automatic ? "" : " · 모두 구우면";
            string delta=people==0 && gold==0 ? "예상 판매와 이익이 같아요" :
                $"복구하면 {Signed(people)}명 · 이익 {Signed(gold)}골드";
            string summary=stocked ? $"{when} {keep.Requests}건 · {delta}" :
                $"{when} · {bread} {keep.Requests}건{basis}";
            Line(summary,FirstY-U(16),stocked ? Theme.body : Theme.caption).color=Theme[Pigment.Cocoa600];
            float w=(Inner-Theme.cardGap)/2;
            void Choice(int side,string label,int selection,MenuEstimate quote)
            {
                var card=Note(label,side*(w+Theme.cardGap)/2,FirstY-cardCenter,w,cardHeight).transform;
                if (price)
                {
                    string tag=Count(BakeryBusiness.TagPrice(c.bread,selection))+"골드";
                    ComparisonLabel(card,art.RecipePicture(c.bread),label+" · "+tag,w,current:side<0);
                }
                else BoardHeading(card,selection,label,w,side<0);
                string buyers=stocked ? $"수요 {quote.Buyers}명 · 가능 {quote.Covered}명" : $"예상 구매 {quote.Buyers}명";
                // Volume and earnings are both decision inputs. Use ink,
                // not a smaller type size, to set off the supporting row.
                Label(card,buyers,Theme.body,0,0,w-U(20),TextRow).color=Theme[Pigment.Cocoa600];
                Label(card,$"원가 뺀 이익 {Signed(stocked ? quote.CoveredMargin : quote.Margin)}골드",Theme.body,0,-U(40),w-U(20),TextRow);
            }
            Choice(-1,"지금",c.after,keep);
            Choice(1,"이전",c.before,undo);
            string gap=keep.Requests==0 ? "두 가격 모두 이 빵을 찾는 손님이 없어요." :
                people==0 && gold==0 ? "두 선택의 예상 판매와 이익이 같아요." :
                $"되돌리면   구매 {Signed(people)}명   ·   이익 {Signed(gold)}골드";
            if (stocked)
            {
                var missing=keep.Uncovered>0 ? keep.FirstMissing : undo.FirstMissing;
                // The trial recomputes both columns. Span the centre line so
                // it cannot be read as part of the restore button on the right.
                float width=Mathf.Min(Inner,U(2*BakeryTheme.CardMeasure));
                var change=Key(Leaf,"Test refill",()=>
                {
                    chosenBread=missing;
                    ShowPage(Page.CompareGoal);
                },0,FirstY-refill,width,Touch);
                Caption(Face(change),Name(missing)+" 목표 0개 · 보충 비교",Theme.body,
                    .06f,.07f,.94f,.93f,TextAnchor.MiddleCenter);
                WithSymbol(change,art.RecipePicture(missing));
                Surface(change).Hint="목표가 0개예요. 바꿨을 때의 이익을 비교해요.";
            }
            else
            {
                Line(gap,FirstY-U(208),Theme.body);
                Line(price ? "새로 굽는 원가 기준 · 시간과 급여는 제외해요." :
                    "이전 "+MenuSummary(c.before),FirstY-U(252),Theme.caption).color=Theme[Pigment.Cocoa600];
            }
            ReactionActions(c,comparison.Advantage);
        }

        // Read both footer choices with their columns. Naming the only
        // changed loaf saves a trip to the full list for a six vs seven board.
        static string RestoreBoardLabel(CounterSample c)
        {
            if (c.before==0) return "기본 메뉴로 복구";
            var changed=c.ChangedListing;
            if (changed!=Bread.None)
                return Name(changed)+(c.RestoresListing ? " 다시 올리기" : " 메뉴에서 빼기");
            return "이전 메뉴로 복구";
        }

        // Actual customer reactions never predict the other board. Leave
        // both actions neutral until the player opens a forecast.
        void ReactionActions(CounterSample c,MenuChoice focus=MenuChoice.Neither)
        {
            bool price=c.kind==ChangeKind.Price;
            string keep=price ? BakeryBusiness.TagPrice(c.bread,c.after)+"골드 유지" : "지금 메뉴 유지";
            string revert=price ? BakeryBusiness.TagPrice(c.bread,c.before)+"골드로 복구" : RestoreBoardLabel(c);
            Footer("Keep change",keep,()=>ShowPage(Page.Advice),-1,focus==MenuChoice.Keep);
            Footer("Undo change",revert,()=>
            {
                if (!Store.RevertChange(c)) { BackPage(); return; }
                Post(Foley.Page);
                ShowPage(Page.Advice);
                if (price || c.ChangedListing==Bread.None) Toast(revert);
                else Toast(Name(c.ChangedListing)+(c.RestoresListing ? " 다시 판매해요" : " 메뉴에서 내렸어요"));
            },1,focus==MenuChoice.Change);
        }

        static readonly FitOut[] OfferOrder =
        {
            FitOut.Tables, FitOut.Showcase, FitOut.Floor, FitOut.Staff, FitOut.Branch,
            FitOut.Mixer, FitOut.Oven, FitOut.SideOven
        };

        string InvestmentLabel(FitOut item) => item switch
        {
            FitOut.Tables => "좌석 2개 추가", FitOut.Showcase => ShelfSummary(),
            FitOut.Floor => "메뉴 2종 추가", FitOut.Staff => Store.HiringRole==Duty.Register ? "계산 맡기기" : "진열 맡기기",
            FitOut.Branch => Name(BakeryBusiness.BranchBread(Store.Branches))+" 납품",
            FitOut.Mixer => "한 판 5개", FitOut.Oven => "굽기 단축", _ => "두 종류 함께"
        };

        void Track(FitOut? item)
        {
            if (!Store.TrackProject(item)) { ShowPage(Page.Investments); return; }
            Post(Foley.Page);
            var plan=Store.InspectCounter().Project;
            if (!plan.HasValue) { ShowPage(Page.Advice); return; }
            selection=plan.Value;
            ShowPage(Page.Plan);
        }

        void InvestmentsPage()
        {
            float w=Mathf.Max(CardW,U(276)),gap=Theme.cardGap;
            float space=Safe.sizeDelta.y-2*Theme.padding-Header-2*gap-TextRow-Gap;
            float h=Mathf.Max(Touch,Mathf.Min(U(112),space/3));
            Panel(3*w+2*gap+2*Theme.padding,3*h+2*gap+TextRow+Gap,false);
            Title("다음 투자 고르기");
            Line("달력에만 표시해요. 구매 전에는 돈이 나가지 않아요.",FirstY-TextRow/2,Theme.body);
            w=(Inner-2*gap)/3;
            for (int i=0;i<=OfferOrder.Length;i++)
            {
                FitOut? option=i==0 ? null : OfferOrder[i-1];
                var item=option.GetValueOrDefault();
                bool can=!option.HasValue || Store.CanTrack(item);
                var card=Key(Leaf,option.HasValue ? "Track "+item : "Follow advice",()=>Track(option),
                    (i%3-1)*(w+gap),FirstY-TextRow-Gap-h/2-i/3*(h+gap),w,h,null,PaperRole.Card);
                var face=Face(card);
                bool narrow=w<U(276);
                float pictureWidth=U(narrow ? 40 : 48);
                var picture=Draw(face,option.HasValue ? PictureFor(item) : art.Tool("paw"),
                    -w/2+U(12)+pictureWidth/2,U(narrow ? 20 : 0),pictureWidth,pictureWidth);
                string name="자동 추천",effect="지금 필요한 것";
                int price=0;
                if (option.HasValue)
                {
                    name=ShortProject(item);
                    if (can)
                    {
                        price=Store.Project(item).Cost;
                        effect=InvestmentLabel(item);
                    }
                    else
                    {
                        bool owned=Store.Level(item)==(item>=FitOut.Floor && item<=FitOut.Branch ? 2 : 1);
                        effect=owned ? "완료" : item==FitOut.Branch ? "채용 필요" :
                            item==FitOut.SideOven && Store.FloorLevel>0 ? "화덕 교체 필요" : "증축 필요";
                        picture.material=stock.Print(2,Pigment.Cocoa300);
                        Symbol(face,owned ? art.Tool("check") : Theme.padlock,-w/2+U(narrow ? 24 : 56),-U(20),U(28),
                            owned ? Pigment.Mint500 : Pigment.Cocoa600);
                        Disabled(card,effect);
                    }
                }
                bool tracked=Store.TrackedProject==option;
                Selected(card,tracked);
                // Keep the full check plus the same breathing room on both
                // sides. The old price and badge met at the last digit.
                float left=-w/2+U(20)+pictureWidth;
                float right=w/2-U(tracked ? BakeryTheme.Check+2*BakeryTheme.Tight : BakeryTheme.Tight);
                if (price>0)
                {
                    // Allow three digits after the picture. Leave the top right
                    // free for the same selection mark as on the recipe cards.
                    float bill=U(price>=100 ? 84 : 72);
                    // A tracked project also has a check at top right. Use
                    // the amount alone if the coin would displace its name.
                    if (right-bill-left<U(104))
                    {
                        bill=U(56);
                        Label(face,Count(price),Theme.caption,right-bill/2,U(24),bill,TextRow);
                    }
                    else CoinLabel(face,Count(price),right-bill/2,U(24),bill,U(24),Theme.caption,TextRow);
                    right-=bill+U(BakeryTheme.Grid);
                }
                Label(face,name,Theme.smallButton,(left+right)/2,U(24),right-left,TextRow);
                float indent=narrow ? option.HasValue && !can ? U(40) : 0 : U(48);
                Label(face,effect,Theme.caption,indent/2,-U(20),w-indent-U(16),TextRow);
            }
        }

        // The calendar, equipment and growth pages all use the same
        // next uncovered order. This is advice, never a purchase veto.
        string IngredientWarning(FitOut item)
        {
            if (!Store.Continuous) return null;
            var budget=Store.BudgetFor(item);
            if (budget.Missing==0) return null;
            string when=budget.Wages>0 ? "급여 정산 후" : "구매 후";
            return $"{when} {Count(budget.Available)}골드 · {AfterPurchase(budget)}";
        }

        static string TicketBudget(ProjectSale sale,int missing)
        {
            if (missing>0) return $"{missing}골드 부족 · 지금 팔면 +{sale.Net}골드";
            var after=sale.After;
            string effect=after.Offer.Shortfall>0 ? $"구매까지 {after.Offer.Shortfall}골드 더" :
                after.Missing>0 ? $"사면 재료비 {after.Missing}골드 부족" :
                after.Tomorrow ? $"사면 내일 {after.Available}골드" :
                $"사면 {after.Available}골드 남음";
            return $"지금 팔면 +{sale.Net}골드 · {effect}";
        }

        void SellForProject(ProjectSale sale)
        {
            if (!Store.SellBeforeProject(sale))
            {
                ShowPage(Page.Advice);
                Toast("주문이 달라졌어요. 견적을 다시 확인해요.");
                return;
            }
            gateRest=GateRest;
            Post(Foley.Coins);
            ShowPage(Page.Floor);
            var after=sale.After.Offer;
            string left=after.Shortfall>0 ? $"{ShortProject(after.Item)}까지 {after.Shortfall}골드" :
                sale.After.Missing>0 ? $"구매하면 재료비 {sale.After.Missing}골드 부족" : ShortProject(after.Item)+" 비용 확보";
            Notify($"판매 직후 {Count(Store.Cash)}골드 · "+left);
        }

        // These two actions lead to different trays. Neither starts automation
        // or pays for dough. The live bowl and the table quote must still match.
        void TablesOrBread(Investment offer,TableTray tray)
        {
            var shown=run.BatchOffer;
            Panel(MenuW,U(292));
            Title(TitleFor(FitOut.Tables));
            float wallet=U(304);
            CoinLabel(Leaf,$"보유 {Count(Store.Cash)}골드",Inner*.5f-headerReserve-wallet*.5f,
                HeadingY,wallet,U(Theme.body),Theme.body,TextRow);
            headerReserve+=wallet+Gap;
            hintLine=Line(Benefit(FitOut.Tables),FirstY-U(20),Theme.caption);
            float width=(Inner-Gap)*.5f;
            void Option(int side,Sprite image,string title,string amount,string bill,string result)
            {
                var paper=Note(title,side*(width+Gap)*.5f,FirstY-U(132),width,U(168)).transform;
                ComparisonLabel(paper,image,title,width,height:56);
                Label(paper,amount,Theme.body,0,U(16),width-U(20),TextRow);
                Label(paper,bill,Theme.caption,0,-U(20),width-U(20),TextRow).color=Theme[Pigment.Cocoa600];
                Label(paper,result,Theme.caption,0,-U(56),width-U(20),TextRow).color=Theme[Pigment.Cocoa600];
            }
            int cost=offer.Balance+tray.Missing;
            int left=Store.Cash-cost;
            Option(-1,art.RecipePicture(tray.Bread),"빵 먼저",$"{Name(tray.Bread)} {tray.Count}개",
                $"반죽할 때 {cost}골드",$"반죽 후 {left}골드");
            Option(1,PictureFor(FitOut.Tables),"테이블 먼저",$"{Name(tray.Bread)} {tray.Affordable}개 가능",
                $"테이블 {offer.Cost}골드",$"구매 후 {offer.Balance}골드");
            blockedNote=Ribbon(tray.Manual ? $"선택한 {tray.Count}개 유지 · 테이블을 사면 재료비 {tray.Missing}골드 부족" :
                $"테이블과 빵 {tray.Count}개를 함께 준비하려면 {tray.Missing}골드가 더 필요해요.",FirstY-U(252));
            bool Current()
            {
                var current=Store.Project(FitOut.Tables);
                if (current.Ready && current.Cost==offer.Cost && current.Balance==offer.Balance &&
                    tray.Matches(run.FirstTrayAfterTables(current)) &&
                    shown.Matches(run.BatchOffer)) return true;
                ShowPage(Page.Advice);
                Notify("잔액과 수량을 다시 확인해요");
                return false;
            }
            if (tray.Preparing)
                Footer("Continue baking","빵 계속 만들기",()=>ShowPage(Page.Floor),-1);
            else Payment("Prepare before tables",$"{tray.Count}개 재료 담기",()=>
            {
                if (!Current()) return;
                if (run.PickQuotedRecipe(shown)) FinishRecipe(shown.Id,shown.Id);
                else ShowPage(Page.Advice);
            },-1);
            Payment("Invest now",$"테이블 사기 · {offer.Cost}골드",()=>
            {
                if (Current()) BuyProject(FitOut.Tables,offer.Cost);
            },1,false);
        }

        void BuyProject(FitOut item,int cost)
        {
            if (!Store.Improve(item)) return;
            Purchased(item);
            ShowPage(Page.Floor);
            InvestmentReceipt(item,cost);
        }

        void ProjectPage()
        {
            var item=selection;
            var budget=Store.BudgetFor(item);
            var p=budget.Offer;
            if (item==FitOut.Tables && budget.Missing==0)
            {
                var tray=run.FirstTrayAfterTables(p);
                if (tray.Reduced)
                {
                    TablesOrBread(p,tray);
                    return;
                }
            }
            Panel(DialogW,U(268));
            Title(TitleFor(item));
            if (item==FitOut.Showcase) ShelfLink();
            bool sellNow=Store.SaleBeforeProject(item,out var sale);
            if (!sellNow) EstimateRow(PictureFor(item),p.Cost,Store.TrackedProject==item);
            if (sellNow)
            {
                // Quote the exact bread and the one-off price. Keep the
                // wallet delta below, separate from the till receipt.
                string product=Name(sale.Bread)+(sale.Drink>0 ? " 세트" : "");
                string ticket=product+(sale.Discount ? " · 이번만 " : " · ")+sale.Counter+"골드";
                string extra=sale.Milk>0 ? $"우유 원가 -{sale.Milk}" : "";
                if (sale.Outlet>0) extra+=(extra.Length>0 ? " · " : "")+$"납품 +{sale.Outlet}";
                else if (sale.Tips>0) extra+=(extra.Length>0 ? " · " : "")+$"팁 +{sale.Tips} 포함";
                if (extra.Length==0)
                    extra=sale.Discount ? $"가격표 {sale.TagPrice}골드 유지" : "진열대에서 한 개";
                float d=U(BakeryTheme.SectionArt);
                float start=U(BakeryTheme.ReadingInset);
                Draw(Leaf,art.RecipePicture(sale.Bread),-Inner*.5f+start+d*.5f,FirstY-.5f*d,d,d);
                float textWidth=Inner-3*start-d, x=(start+d)*.5f;
                Label(Leaf,ticket,Theme.body,x,FirstY-U(20),textWidth,TextRow,TextAnchor.MiddleLeft);
                Label(Leaf,extra,Theme.caption,x,FirstY-U(60),textWidth,TextRow,TextAnchor.MiddleLeft);
                ReadingLine((Store.TrackedProject==item ? "내 목표   ·   " : "")+
                    $"보유 {Count(Store.Cash)}   ·   비용 {Count(p.Cost)}골드",FirstY-U(108),Theme.caption);
            }
            ReadingLine(Benefit(item),FirstY-U(sellNow ? 148 : 132),Theme.caption);
            string wait=Store.WaitingForKitchen(item) ? "먼저 진열을 마쳐요" :
                Store.WaitingForDay(item) ? "다음 영업일에 열려요" : null;
            string reserve=budget.Bread==Bread.None ? "남은 주문분 확보" :
                $"{Name(budget.Bread)} 1개에 {budget.Ingredient}골드";
            string balance=budget.Tomorrow ? $"내일 {Count(budget.Available)}골드" : $"구매 후 {Count(p.Balance)}골드";
            string why=p.Shortfall>0 ? $"{Count(p.Shortfall)}골드 더 모아요" : wait ?? $"{balance} · {reserve}";
            int missing=budget.Missing;
            bool low=missing>0;
            blockedNote=Ribbon(why,FirstY-U(196));
            if (sellNow) Line(TicketBudget(sale,missing),FirstY-U(240),Theme.caption);
            else if (budget.Wages>0)
            {
                string net=low ? $"재료비 {missing}골드 부족" : $"구매 직후 {Count(p.Balance)}골드";
                Line($"급여 {budget.Wages}골드 차감 · {net}",FirstY-U(240),Theme.caption);
            }
            else if (low)
            {
                string tip=Store.OnDisplay>0 ? "진열한 빵을 먼저 팔아요." :
                    Store.Space<Store.Capacity ? "만들던 빵을 먼저 팔아요." :
                    "빵부터 구워 둘까요?";
                Line($"{missing}골드 부족 · {tip}",FirstY-U(240),Theme.body);
            }
            else if (p.Shortfall>0 && wait!=null) Line(wait,FirstY-U(240),Theme.body);
            else if (p.Shortfall>0 && Store.OnDisplay>0)
                Line($"진열된 빵 {Store.OnDisplay}개 · 가격표 합계 {Count(Store.ShelfValue)}골드",FirstY-U(240),Theme.caption);
            else if (item==FitOut.Showcase)
            {
                var footprint=Store.InspectShelf();
                Line($"진열 {Store.OnDisplay}개 · 만드는 중 {footprint.Used-Store.OnDisplay}개 · 설치 후 {BakeryBusiness.LargeCase}칸",
                    FirstY-U(240),Theme.caption);
            }
            else if (item==FitOut.Tables)
                Line("적정가 이상에 팔아야 우유도 나가요.",FirstY-U(240),Theme.body);
            else if (item==FitOut.Staff)
                Line("근무 20초당 급여 1골드",FirstY-U(240),Theme.caption);
            else if (item==FitOut.SideOven)
                Line("수동으로 고른 다음 판을 먼저 챙겨요.",FirstY-U(240),Theme.body);
            if (sellNow)
            {
                // An explicit counter action, never a deferred or automatic purchase.
                Footer("Sell first",sale.Discount ? "빵 할인 판매" : "빵 먼저 팔기",
                    ()=>SellForProject(sale),-1,low);
            }
            else Footer("Skip purchase","돌아가기",BackPage,-1,false);
            Payment("Invest now",item==FitOut.Staff ? "채용하기" : "구매하기",()=>BuyProject(item,p.Cost),
                1,!low,p.Ready ? null : p.Shortfall>0 && wait==null && !sellNow ? ExpansionIncome(item) : why);
        }

        // Only the live purchase notice may gain a second line item. Closing
        // it or showing any newer message must also retire this receipt.
        string investmentReceipt;
        int mixingPaid;

        void InvestmentReceipt(FitOut item,int price)
        {
            string name=item==FitOut.Staff ? StaffName(Store.Staff-1)+" 출근" : ShortProject(item);
            string detail=item==FitOut.Staff ? name+" · "+Jobs[(int)Store.Role(Store.Staff-1)] :
                name+" 완성 · "+Count(price)+"골드 사용";
            Notify(detail);
            investmentReceipt=name+" -"+Count(price);
            mixingPaid=0;
        }

        internal void ShowBatchCost(int cost)
        {
            if (cost<=0 || investmentReceipt==null || Blocked || noticeTime()>=expires) return;
            // A display case and a second oven can trigger two paid batches
            // before this toast expires. Neither a sale nor a wage is dough.
            string label=investmentReceipt;
            int paid=mixingPaid+cost;
            double until=expires;
            Toast(label+" · 재료 -"+Count(paid)+"골드");
            investmentReceipt=label;
            mixingPaid=paid;
            expires=until;
        }

        void Purchased(FitOut item)
        {
            run.Cook.Expand(Store.FloorLevel);
            focusAfterClose=item;
            Post(Foley.Upgrade);
        }
    }
}
