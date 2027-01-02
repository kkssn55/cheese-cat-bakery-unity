using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace CheeseCat.Atelier
{
    // Issue #4 §5 / issue #14: the first three minutes. Everything here is reviewed paper art
    // (panel, pills, coat portraits, the tick) with Jua lettering; nothing is drawn in code.
    public sealed partial class ShopHud
    {
        static readonly string[] CoatNames={"치즈","삼색","초코","회색","우유"};
        public const string SkipWords = "건너뛰기", PaydayWords = "첫 선물 받기";
        public Button SkipWelcome { get; private set; }
        public Button SkipShift { get; private set; }
        public Button Go { get; private set; }
        public Button Later { get; private set; }
        public InputField NameField { get; private set; }
        public Button[] Coats { get; private set; }
        public Coat Chosen { get; private set; }
        public bool Typing => NameField != null && NameField.isFocused;
        Image profile, coach, lesson, portrait;
        Text coachLine, lessonTitle, lessonBody, goLabel, laterLabel;
        string cachedCoach, cachedLesson;
        Lesson shownLesson = (Lesson)(-1);

        public void ConnectLessons(UnityAction skip, UnityAction go, UnityAction later)
        {
            float tile=Mathf.Max(Touch,U(100)),g=Gap;
            float w=art.coats.Length*tile+(art.coats.Length-1)*g+2*Theme.padding;
            float h=U(88)+tile+Touch+Theme.padding+g;
            profile=Sheet(welcome,"Profile card",PaperRole.Panel,w,h);
            Place(profile.transform,0,.5f,w/2,0,w,h);
            FitLettering();
            var profileTitle=Label(profile.transform,"내 고양이",Theme.title,0,h/2-U(48),
                w-2*Theme.padding,U(64),TextAnchor.MiddleCenter,true);
            BakerySign(profileTitle,U(48),true);
            var field=Sheet(profile.transform,"Name",PaperRole.Chip,w-2*Theme.padding,Touch);
            field.raycastTarget=true;
            Place(field.transform,.5f,0,0,Theme.padding+tile+g+Touch/2,w-2*Theme.padding,Touch);
            var typed=Caption(field.transform,Onboarding.DefaultName,Theme.body,.08f,.12f,.92f,.88f);
            typed.resizeTextForBestFit=false;
            ((BakeryText)typed).Tabular=false;
            typed.horizontalOverflow=HorizontalWrapMode.Overflow;
            typed.verticalOverflow=VerticalWrapMode.Overflow;
            NameField = field.gameObject.AddComponent<InputField>();
            NameField.targetGraphic = field;
            NameField.textComponent = typed;
            NameField.transition = Selectable.Transition.None;
            NameField.navigation = new Navigation { mode = Navigation.Mode.None };
            NameField.lineType = InputField.LineType.SingleLine;
            NameField.characterLimit = Onboarding.MaxName;
            NameField.caretColor = Ink;
            NameField.customCaretColor = true;
            NameField.selectionColor=Theme.Tint(Pigment.Cheese400,.6f);
            NameField.onValidateInput = (text,index,c) => Allowed(c) ? c : '\0';
            NameField.onEndEdit.AddListener(words => NameField.text = Onboarding.Clean(words));
            NameField.text = Onboarding.DefaultName;

            Coats = new Button[art.coats.Length];
            for (int i=0;i<Coats.Length;i++)
            {
                var coat=(Coat)i;
                var key=Key(profile.transform,"Coat "+coat,()=>Choose(coat),0,0,tile,tile,null,PaperRole.Card);
                Place(key.transform,.5f,0,(i-2)*(tile+g),Theme.padding+tile/2,tile,tile);
                // Keep a full margin around the coat and the 24-unit check,
                // even on the 100-unit cards where the touch floor is lower.
                float margin=U(BakeryTheme.Tight);
                float portraitSize=Mathf.Min(tile*.61f,tile-3*margin-U(BakeryTheme.SmallCheck));
                float x=Mathf.Min(-tile*.095f,tile/2-U(BakeryTheme.SmallCheck)-2*margin-portraitSize/2);
                Draw(Face(key),art.coats[i],x,tile*.135f,portraitSize,portraitSize,"Portrait");
                Caption(Face(key),CoatNames[i],Theme.caption,.04f,.035f,.96f,.30f);
                Selected(key,true,smallBadge:true);
                Coats[i]=key;
            }
            Choose(Coat.Cheese);
            SkipWelcome=Key(welcome,"Skip lessons",skip,0,0,U(152),Touch,SkipWords);
            Place(SkipWelcome.transform,1,1,-U(152)*.5f,-Touch/2,U(152),Touch);

            coach=Sheet(shop,"Coach",PaperRole.Chip,U(252),U(60),true);
            coachLine=Caption(coach.transform,"",Theme.caption,.06f,.07f,.94f,.93f);
            SkipShift=Key(shop,"Skip",skip,0,0,U(152),Touch,SkipWords,PaperRole.Secondary,true);
            Place(SkipShift.transform,1,1,-U(152)*.5f,-Touch/2,U(152),Touch);

            float lw=Mathf.Min(Safe.sizeDelta.x*.61f,U(560)),lh=U(284)+ActionHeight;
            lesson=Sheet(shop,"Lesson card",PaperRole.Panel,lw,lh);
            Place(lesson.transform,0,.5f,lw/2,0,lw,lh);
            lessonTitle=Label(lesson.transform,"",Theme.title,0,lh/2-U(48),lw-2*Theme.padding,U(64),TextAnchor.MiddleCenter,true);
            BakerySign(lessonTitle,U(48),true);
            lessonBody=Caption(lesson.transform,"",Theme.body,.06f,.33f,.94f,.74f);
            portrait=Draw(lesson.transform,art.coats[0],lw*.259f,(ActionHeight-U(60))*.5f,U(116),U(116),"Portrait");
            float size=(lw-2*Theme.padding-g)/2;
            float y=-lh/2+Theme.padding+ActionHeight/2;
            Go=Key(lesson.transform,"Go",go,(size+g)/2,y,size,ActionHeight,null,PaperRole.Primary);
            goLabel=Caption(Face(Go),"",Theme.button,.04f,.07f,.96f,.93f,TextAnchor.MiddleCenter,true);
            Later=Key(lesson.transform,"Later",later,-(size+g)/2,y,size,ActionHeight);
            laterLabel=Caption(Face(Later),"",Theme.button,.04f,.07f,.96f,.93f);
            profile.gameObject.SetActive(false);
            SkipWelcome.gameObject.SetActive(false);
            coach.gameObject.SetActive(false);
            SkipShift.gameObject.SetActive(false);
            lesson.gameObject.SetActive(false);
        }

        bool Allowed(char c) => (char.IsLetterOrDigit(c) || c == ' ' || c == '-' || c == '_' || c == '.') &&
            !char.IsSurrogate(c) && art.jua.HasCharacter(c);

        public string Typed => NameField != null ? NameField.text : Onboarding.DefaultName;

        public void Choose(Coat coat)
        {
            Chosen = coat;
            for (int i=0;i<Coats.Length;i++) Selected(Coats[i],i==(int)coat);
        }

        // Words for the coach: at most seven syllables, so they fit the narrowest gap (494pt layer).
        public static string Coach(Onboarding lessons, OvenDay day)
        {
            switch (lessons.Step)
            {
                case Lesson.Order:
                case Lesson.Oven:
                case Lesson.Take:
                case Lesson.Serve:
                    switch (day.Phase)
                    {
                        case Service.Idle: return "손님을 기다려요";
                        case Service.Order: return "반죽부터 해요";
                        case Service.Kneading: return "반죽하고 있어요";
                        case Service.Dough: return "오븐에 넣어요";
                        case Service.Baking:
                            if (day.CanFan) return "부채질해 봐요";
                            if (!day.CanTake) return "조금만 기다려요";
                            var heat = day.Heat;
                            return heat == BakeGrade.Perfect ? "지금 꺼내요!" : heat == BakeGrade.Burnt ? "다시 구워요" :
                                heat == BakeGrade.Under ? "조금 더 구워요" : "얼른 꺼내요";
                        case Service.Bread: return "손님께 건네요";
                        case Service.Serving:
                        case Service.Thanks: return "손님이 기뻐해요";
                        default: return string.Empty;
                    }
                case Lesson.Payday: return day.Settling ? string.Empty : "곧 첫 정산해요";
                default: return string.Empty;
            }
        }

        public static string LessonTitle(Onboarding lessons)
        {
            switch (lessons.Step)
            {
                case Lesson.Pot: return $"첫 영업 선물 +{Onboarding.OpeningGift}골드";
                case Lesson.Decor: return "화분이 잘 어울려요";
                case Lesson.Share: return "첫 영업 카드";
                default: return string.Empty;
            }
        }

        public static string LessonBody(Onboarding lessons, OvenDay day)
        {
            switch (lessons.Step)
            {
                case Lesson.Pot: return $"화분을 놓아 가게를 꾸며요\n화분 {Onboarding.PotCost}골드\n지갑 {Count(day.Gold)}골드";
                case Lesson.Decor: return $"첫 꾸미기 보상이에요\n보상 {Onboarding.DecorReward}골드\n지갑 {Count(day.Gold)}골드";
                case Lesson.Share:
                    var t = day.Round == 1 ? day.RoundTally : day.DayTally;
                    return $"{lessons.Name}\n{Count(day.Day)}일째 첫 영업\n완벽 {Count(t.perfect)}, 골드 {Count(t.gold)}";
                default: return string.Empty;
            }
        }

        // Called after Display every frame. Profile on the welcome screen, then the coach during the
        // first order, then one card at a time over the first settlement.
        public void ShowLessons(Onboarding lessons, OvenDay day, bool inside)
        {
            if (profile == null) return;
            bool active = lessons != null && lessons.Active;
            profile.gameObject.SetActive(!inside && active && lessons.Step == Lesson.Profile);
            SkipWelcome.gameObject.SetActive(!inside && active);
            bool settling = day.Settling;
            string line = active && inside ? Coach(lessons,day) : string.Empty;
            coach.gameObject.SetActive(line.Length > 0);
            if (line.Length > 0)
            {
                if (line != cachedCoach) coachLine.text = cachedCoach = line;
                float w=Mathf.Min(U(284),(Safe.sizeDelta.x-WorkWidth)/2-2*Gap);
                Place(coach.transform,1,0,-w/2,ActionHeight/2,w,U(56));
            }
            // Hidden while the oven gauge shares the top edge, and over the settlement cards.
            SkipShift.gameObject.SetActive(inside && active && !settling && day.Phase != Service.Baking);
            bool card = inside && active && lessons.Carding(day);
            lesson.gameObject.SetActive(card);
            if (card)
            {
                report.gameObject.SetActive(false);
                // Leave the room clear so the new pot can be seen.
                SetShade(false);
                string body = LessonBody(lessons,day);
                if (body != cachedLesson || lessons.Step != shownLesson)
                {
                    cachedLesson = body;
                    shownLesson = lessons.Step;
                    lessonTitle.text = LessonTitle(lessons);
                    lessonBody.text = body;
                    bool share = lessons.Step == Lesson.Share;
                    portrait.gameObject.SetActive(share);
                    portrait.sprite = art.coats[(int)lessons.Coat];
                    lessonBody.rectTransform.anchorMax = new Vector2(share ? .60f : .94f,.74f);
                    goLabel.text = lessons.Step == Lesson.Pot ? "화분 놓기" : lessons.Step == Lesson.Decor ? "보상 받기" : "공유하기";
                    laterLabel.text = share ? "다음에" : SkipWords;
                }
                Go.interactable = lessons.Step != Lesson.Pot || lessons.CanPlacePot(day);
                Surface(Go).Hint=Go.interactable ? null : "화분을 살 골드가 부족해요";
            }
            // The first settlement card's button opens the gift instead of the next round.
            bool payday = inside && active && settling && lessons.Step == Lesson.Payday;
            if (payday) nextLabel.text = PaydayWords;
            else if (nextLabel.text == PaydayWords)
            {
                Receipt(day,out _,out var button);
                nextLabel.text = button;
            }
            // No investment button until the first three minutes are over.
            GuideOffers(day,active);
        }

        // The profile is wider than half the usable screen on compact devices.
        public float ProfileRight => profile.gameObject.activeInHierarchy
            ? profile.rectTransform.TransformPoint(new Vector3(profile.rectTransform.rect.xMax,0,0)).x
            : 0;

        public bool Carding => lesson != null && lesson.gameObject.activeInHierarchy;

        // Screen pixels of the card, for the share image.
        public Rect CardPixels()
        {
            var v = new Vector3[4];
            lesson.rectTransform.GetWorldCorners(v);
            return Rect.MinMaxRect(v[0].x,v[0].y,v[2].x,v[2].y);
        }

        public void CardButtons(bool shown, bool retry = false)
        {
            if (retry) goLabel.text = "다시 저장";
            Go.gameObject.SetActive(shown);
            Later.gameObject.SetActive(shown);
        }

        bool OverLessons(Vector2 point) => Over(coach,point) || Over(SkipShift,point) || Over(lesson,point);
    }
}
