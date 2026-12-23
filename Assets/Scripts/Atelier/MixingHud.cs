using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CheeseCat.Atelier
{
    public sealed partial class ShopHud
    {
        MixingSheet mixing;
        bool buyingForMix;
        readonly Text[] mixAmounts=new Text[3], mixNotes=new Text[3];
        readonly Button[] subtract=new Button[3], add=new Button[3];
        Button fitMix, startMix, alternativeMix;
        Text mixCaption, mixAction, mixStatus, alternativeName;

        void OpenMix(WorkPlace extra=WorkPlace.Floor)
        {
            if (!MixingSheet.Editable(run))
            {
                if (Store.Step==BakeStep.OnTray) Notify("진열대에 먼저 놓아 주세요");
                else if (!Store.HandsFree) Notify("반죽을 오븐에 넣고 열어요");
                else if (!Store.Serving) ShowPage(Page.Ledger);
                else Notify("빵을 옮긴 뒤에 열어요");
                return;
            }
            noticeLeft=0;
            mixing=new MixingSheet(run,extra);
            ShowPage(Page.Mix);
        }

        void ChangeScoop(Ingredient item,int sign)
        {
            if (mixing.Adjust(item,sign)) { UpdateMix(); chime(1+.08f*sign); }
        }

        void MixingPage()
        {
            var r=mixing.Recipe;
            InkAt(Leaf,BowlName(r),20,-154,104,132,28);
            Art(Leaf,Concealed(r) ? art.Tool("pin_star") : art.MenuPicture(r.Id),-154,57,105,65);
            mixCaption=InkAt(Leaf,"",17,51,100,231,24);
            Choice("Mix recipe","빵 바꾸기",-154,-3,121,()=>ShowPage(Page.MixRecipe),art.mint,16);
            Choice("Mix portions","수량 "+mixing.Count+"개",-154,-58,121,()=>ShowPage(Page.Portions),art.mint,16);
            for(int i=0;i<3;i++)
            {
                var item=(Ingredient)i;
                float y=50-54*i;
                Art(Leaf,supplies[i].sprite,-63,y,40,39);
                InkAt(Leaf,IngredientName(item),17,-7,y+10,70,23);
                mixNotes[i]=InkAt(Leaf,"",14,-7,y-11,81,19);
                subtract[i]=Choice("Remove "+item,"-",62,y,52,()=>ChangeScoop(item,-1),art.mint,25);
                mixAmounts[i]=InkAt(Leaf,"",20,124,y,67,30);
                add[i]=Choice("Add "+item,"+",185,y,52,()=>ChangeScoop(item,1),art.honey,23);
            }
            fitMix=Choice("Fit recipe","레시피대로", -141,-113,137,()=>
            {
                mixing.Fit();
                UpdateMix();
                chime(1.29f);
            },art.mint);
            alternativeMix=Choice("Other bread","",0,-113,139,()=>
            {
                if (mixing.Choose(mixing.Alternative)) ShowPage(Page.Mix);
            },art.honey,15);
            alternativeName=alternativeMix.GetComponentInChildren<Text>();
            mixStatus=InkAt(Leaf,"",15,0,-112,138,43);
            startMix=Choice("Start mix","",142,-113,137,ConfirmMix);
            mixAction=startMix.GetComponentInChildren<Text>();
            UpdateMix();
        }

        void UpdateMix()
        {
            for(int i=0;i<3;i++)
            {
                var item=(Ingredient)i;
                int amount=mixing.Amount(item), need=mixing.Need(item);
                int delta=amount-need;
                mixAmounts[i].text=amount+" / "+need;
                mixNotes[i].text=delta>0 ? delta+"개 초과" : delta<0 ? -delta+"개 부족" :
                    need==0 ? "생략" : "알맞음";
                mixNotes[i].color=delta==0 ? LeafInk : RoseInk;
                subtract[i].interactable=amount>0;
                Mix probe=mixing.Draft;
                add[i].interactable=probe.Change(item,1);
            }
            mixCaption.text=Concealed(mixing.Recipe) ? "담은 양 / 필요한 양" :
                "담은 양 / 필요량   ·   "+SupplyName(IngredientStock.Special(mixing.Recipe.Id))+" 자동";
            mixCaption.fontSize=15;
            fitMix.interactable=!mixing.Exact;
            var other=mixing.Alternative;
            alternativeMix.gameObject.SetActive(other!=null);
            mixStatus.gameObject.SetActive(other==null);
            if (other!=null) alternativeName.text=BowlName(other)+" 선택";
            else mixStatus.text=!mixing.FitsCase ? "빈자리 "+Store.Space+"개" :
                !mixing.Supplied ? "재료 "+mixing.Shortage+"개분 부족" :
                mixing.Exact ? (mixing.CanBake ? "굽기 "+BakeTime(mixing.Recipe.Seconds)+"초" : "오븐 사용 중") :
                mixing.Excess ? "남으면 보관" : "한 판 기준";
            bool go=mixing.Ready;
            mixAction.text=!mixing.FitsCase ? (Store.Space>0 ? "수량 줄이기" : "진열대 보기") :
                !mixing.Supplied ? "재료 사기" :
                mixing.CanBake ? mixing.Count+"개 굽기" : "미리 담기";
            startMix.interactable=go || !mixing.FitsCase || !mixing.Supplied;
            bool focus=fitMix.interactable && !startMix.interactable;
            Cloth(fitMix.image,focus ? Teal : Sage);
            fitMix.GetComponentInChildren<Text>().color=focus ? Ivory : Ink;
            Cloth(startMix.image,startMix.interactable ? Teal : Color.white);
            mixAction.color=startMix.interactable ? Ivory : Ink;
        }

        void ConfirmMix()
        {
            if (!mixing.FitsCase) { ShowPage(Store.Space>0 ? Page.Portions : Page.Ledger); return; }
            if (!mixing.Supplied) { Market(mixing.Recipe.Id,true); return; }
            if (!mixing.Apply()) return;
            Post();
            ShowPage(Page.Floor);
        }

        void MixRecipes()
        {
            bool table=page==Page.TableMenu;
            Title(table ? (seat+1)+"번 테이블의 예약 메뉴" : "어떤 빵을 만들까요?");
            var menu=new List<Recipe>();
            foreach (var recipe in BakeryMenu.All)
                if (Store.Known(recipe.Id) || !table && recipe==Store.Trial) menu.Add(recipe);
            int across=Math.Min(5,menu.Count);
            for(int i=0;i<menu.Count;i++)
            {
                Recipe r=menu[i];
                int count=i<across ? across : menu.Count-across;
                float x=(i%across-(count-1)*.5f)*85;
                float y=menu.Count<=5 ? 5 : i<across ? 33 : -62;
                bool selected=table ? r.Id==Store.TableMenu(seat) : r==mixing.Recipe;
                var item=Paper(Leaf,"Choose mix "+r.Id,art.Tool(selected ? "tab_on" : "tab"),()=>
                {
                    if (table)
                    {
                        if (!Store.PlanTable(seat,r.Id)) return;
                        Post();
                        ShowPage(Page.Table);
                    }
                    else if (mixing.Choose(r)) ShowPage(Page.Mix);
                },x,y,81,88);
                Art(item.transform,Concealed(r) ? art.Tool("pin_star") : art.MenuPicture(r.Id),0,11,43,38);
                InkAt(item.transform,BowlName(r),14,0,-19,77,20);
                if (selected) Art(item.transform,art.Tool("check"),-24,26,22,22);
            }
            if (menu.Count<=5) Line(table ? "예약하신 손님께 드릴 빵 하나를 골라요." : "지금 담은 재료는 그대로 두고 레시피만 바꿔요.",-82,16);
        }
    }
}
