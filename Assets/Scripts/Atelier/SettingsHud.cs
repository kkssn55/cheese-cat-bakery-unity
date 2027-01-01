using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace CheeseCat.Atelier
{
    public sealed partial class ShopHud
    {
        // Keep the live buttons and slider through setting changes so a double tap
        // cannot hit the next page, or lose a drag when a new preview begins.
        void Options()
        {
            float h=Mathf.Max(Touch,Theme.rowHeight);
            bool together=Compact;
            Panel(MenuW,(h+Gap)*(together ? 2 : 3)+TextRow*1.5f);
            Title("가게 설정");

            float y=FirstY-h/2;
            // Keep room for all four glyphs of "100%" and a full gap
            // from the + key. Neither the step keys nor the rail moves.
            float valueWidth=U(128), titleWidth=U(152), inset=U(Theme.gap);
            float step=Touch;
            float left=-Inner/2+titleWidth+step+Gap;
            float right=Inner/2-valueWidth-step-Gap;
            Label(Leaf,"음악 볼륨",Theme.body,(-Inner+titleWidth+inset)/2,y,titleWidth-inset,h,TextAnchor.MiddleLeft);
            var volume=Label(Leaf,"",Theme.body,(Inner-valueWidth)/2,y,valueWidth-2*inset,h,TextAnchor.MiddleRight);
            var track=VolumeBar(left,right,y,h);
            var hint=hintLine=Line("",FooterY+h/2+Gap+TextRow*.77f,Theme.body);
            float second=y-h-Gap;
            float rowWidth=together ? (Inner-Gap)/2 : Inner;
            float offset=together ? (Inner+Gap)/4 : 0;
            Button mute=null,master=null,quieter=null,louder=null,listen=null;
            mute=Switch("Mute music","마을 음악",-offset,second,rowWidth,h,()=>Change(mix.ToggleMute));
            master=Switch("Switch sound","전체 소리",offset,together ? second : second-h-Gap,rowWidth,h,()=>
            {
                soundOn=!soundOn;
                audioSwitch();
                Refresh();
            });
            quieter=Key(Leaf,"Music down",()=>Change(mix.Quieter),left-Gap-step/2,y,step,step,"-");
            louder=Key(Leaf,"Music up",()=>Change(mix.Louder),right+Gap+step/2,y,step,step,"+");
            float cell=(Inner+Gap)/3;
            WithSymbol(Key(Leaf,"Help",()=>ShowPage(Page.Tips),-cell,FooterY,cell-Gap,ActionHeight,"영업 안내"),art.Tool("book"));
            listen=Key(Leaf,"Preview music",()=>
            {
                previewMusic=!previewMusic;
                Refresh();
            },0,FooterY,cell-Gap,ActionHeight,"미리 듣기",PaperRole.Primary);
            WithSymbol(listen,art.Tool("pose_wave"));
            WithSymbol(Key(Leaf,"Rush",()=>{ previewMusic=false; rush(); },cell,FooterY,cell-Gap,ActionHeight,
                "오븐 러시",PaperRole.Secondary),art.Tool("oven"));

            void Refresh()
            {
                // A slider movement or toggle supersedes the previous blocked
                // key. Leave a held key or an unrelated sale notification alone.
                if (releasedHint) HideNotice();
                volume.text=mix.Percent+"%";
                track.SetValueWithoutNotify(mix.Percent/10);
                // Both switches read positively, even when the master
                // temporarily silences the saved village preference.
                UpdateSwitch(mute,!mix.Muted);
                UpdateSwitch(master,soundOn);
                quieter.interactable=mix.Percent>0;
                Surface(quieter).Hint=quieter.interactable ? "음악 10% 줄이기" : "음악이 가장 작아요";
                louder.interactable=mix.Percent<100;
                Surface(louder).Hint=louder.interactable ? "음악 10% 키우기" : "음악이 가장 커요";
                // A muted preview will resume at the same position unless
                // cancelled. It is still actionable, but is no longer playing.
                bool canHear=soundOn && mix.Audible;
                bool waiting=previewMusic && !canHear;
                listen.GetComponentInChildren<Text>().text=waiting ? "듣기 취소" : previewMusic ? "듣기 중지" : "미리 듣기";
                Surface(listen).Paint(waiting ? Pigment.Cream100 : previewMusic ? Pigment.Mint500 : Pigment.Cheese400);
                listen.interactable=previewMusic || canHear;
                hint.text=quietBook ? "체험 중인 영업은 저장되지 않아요." :
                    waiting ? ResumeHint() :
                    !soundOn && mix.Muted ? "전체 소리와 마을 음악을 켜세요." :
                    !soundOn ? "미리 들으려면 전체 소리를 켜세요." :
                    mix.Muted ? "음악만 껐어요. 효과음은 그대로예요." :
                    mix.Percent==0 ? "미리 들으려면 음악을 키우세요." :
                    previewMusic ? "마을 음악을 듣고 있어요." : "마을에서 이 음량으로 재생돼요.";
                Surface(listen).Hint=listen.interactable ? null : !soundOn ? "전체 소리를 켜면 들을 수 있어요." :
                    mix.Muted ? "마을 음악을 켜면 들을 수 있어요." : "음악을 키우면 들을 수 있어요.";
            }
            string ResumeHint()
            {
                if (mix.Percent==0 && (!soundOn || mix.Muted)) return "소리를 켜고 음량을 올리면 이어 들어요.";
                if (!soundOn && mix.Muted) return "두 스위치를 켜면 이어 들어요.";
                if (!soundOn) return "전체 소리를 켜면 이어 들어요.";
                if (mix.Muted) return "마을 음악을 켜면 이어 들어요.";
                return "음량을 올리면 이어 들어요.";
            }
            void Change(UnityAction change)
            {
                change();
                saveMusic();
                Refresh();
            }
            track.onValueChanged.AddListener(stepValue=>
            {
                int percent=10*Mathf.RoundToInt(stepValue);
                if (mix.Percent==percent) return;
                Change(()=>
                {
                    int distance=(percent-mix.Percent)/10;
                    for (int i=0;i<Mathf.Abs(distance);i++)
                        if (distance>0) mix.Louder(); else mix.Quieter();
                });
            });
            Refresh();
        }

        Slider VolumeBar(float left,float right,float y,float h) => PaperSlider("Music volume",left,right,y,h,10);
        Slider PaperSlider(string id,float left,float right,float y,float h,int maximum)
        {
            float w=right-left;
            var hit=Picture(Leaf,id,art.receiptPaper);
            hit.material=stock.Print(0);
            hit.preserveAspect=false;
            hit.color=Theme.Tint(Pigment.Cream50,0);
            hit.raycastTarget=true;
            Position(hit.transform,(left+right)/2,y,w,h);
            float knob=U(Theme.thumb);
            var path=Relative(hit.transform,"Track",0,.5f,1,.5f);
            path.sizeDelta=new Vector2(-knob,Theme.gaugeHeight);
            var track=Gauge(path,"Rail",0,0,w-knob,Theme.gaugeHeight,Pigment.Cream200);
            var fill=Gauge(path,"Volume",0,0,0,Theme.gaugeHeight,Pigment.Cheese400);
            fill.rectTransform.sizeDelta=Vector2.zero;
            var thumb=Gauge(path,"Handle",0,0,knob,knob,Pigment.Cheese600);
            thumb.rectTransform.sizeDelta=new Vector2(knob,knob-Theme.gaugeHeight);
            var grip=Gauge(thumb.transform,"Knob",0,0,knob-6,knob-6,Pigment.Cheese400);
            var slider=hit.gameObject.AddComponent<PaperTrack>();
            slider.Contact=contact;
            slider.Knob=Surface(grip);
            slider.PressSound=ClickSound;
            slider.transition=Selectable.Transition.None;
            slider.navigation=new Navigation { mode=Navigation.Mode.None };
            slider.targetGraphic=hit;
            slider.handleRect=thumb.rectTransform;
            slider.fillRect=fill.rectTransform;
            slider.minValue=0;
            slider.maxValue=maximum;
            slider.wholeNumbers=true;
            return slider;
        }

        Button Switch(string id,string label,float x,float y,float width,float h,UnityAction toggle)
        {
            float w=U(Theme.toggleWidth);
            // The name, state and switch share one stationary hit area. Nothing
            // moves to a different control while a finger crosses this row.
            // The pressed row has rounded ends. Keep the ink and the track
            // inside them without shrinking the hit area.
            float edge=width/2-U(Theme.gap);
            float center=edge-w/2;
            var box=Key(Leaf,id,toggle,x,y,width,h,null,PaperRole.Chip);
            Surface(box).Style(noShadow:true,pressOnly:true);
            var face=Face(box);
            float usable=2*edge-w-Gap;
            float stateWidth=Mathf.Min(U(112),usable*.34f);
            float nameWidth=usable-stateWidth;
            Label(face,label,Theme.body,-edge+nameWidth/2,0,nameWidth,h,TextAnchor.MiddleLeft);
            Label(face,"",Theme.caption,-edge+nameWidth+stateWidth/2,0,stateWidth,h).name="State";
            ToggleArt(face,center,0);
            return box;
        }

        void ToggleArt(Transform face,float x,float y)
        {
            var bed=Gauge(face,"Toggle",x,y,U(Theme.toggleWidth),U(Theme.toggleHeight),Pigment.Cream200);
            Gauge(bed.transform,"Knob",0,0,U(Theme.thumb),U(Theme.thumb),Pigment.Cream50);
        }

        void UpdateSwitch(Button box,bool on,string state=null)
        {
            var face=Face(box);
            var bed=face.Find("Toggle");
            Surface(bed).Paint(on ? Pigment.Mint500 : Pigment.Cocoa300);
            var knob=(RectTransform)bed.Find("Knob");
            knob.anchoredPosition=Vector2.right*((on ? 1 : -1)*U(Theme.toggleWidth-Theme.toggleHeight)*.5f);
            face.Find("State").GetComponent<Text>().text=state ?? (on ? "켜짐" : "꺼짐");
        }
    }
}
