#if UNITY_EDITOR || UNITY_STANDALONE_LINUX
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace CheeseCat.Atelier
{
    // Issue #4 §5 / issue #14: the first three minutes. Everything here is reviewed paper art
    // (panel, pills, coat portraits, the tick) with Jua lettering; nothing is drawn in code.
    public sealed partial class ShopHud
    {
        public const string SkipWords = "건너뛰기", PaydayWords = "첫 선물 받기";
        // Bottom row in points: the sound button ends at 116+97/2, the action button starts 99+174/2
        // from the right edge, and the baking action is 154 wide at the centre.
        const float ActionHalf = 77, CoachWidth = 190;
        public Button SkipWelcome { get; private set; }
        public Button SkipShift { get; private set; }
        public Button Go { get; private set; }
        public Button Later { get; private set; }
        public InputField NameField { get; private set; }
        public Button[] Coats { get; private set; }
        public Coat Chosen { get; private set; }
        public bool Typing => NameField != null && NameField.isFocused;
        Image profile, coach, lesson, portrait;
        Image[] ticks;
        Text coachLine, lessonTitle, lessonBody, goLabel, laterLabel;
        string cachedCoach, cachedLesson;
        Lesson shownLesson = (Lesson)(-1);

        public void ConnectLessons(UnityAction skip, UnityAction go, UnityAction later)
        {
            // Welcome: the guest's cat. Name and coat only; the 3D baker stays the cheese cat.
            profile = Picture(welcome,"Profile card",art.paper);
            Place(profile.transform,0,0,158,180,300,190);
            Caption(profile.transform,"내 고양이",20,.1f,.72f,.9f,.85f);
            var field = Picture(profile.transform,"Name",art.ribbon);
            field.raycastTarget = true;
            Place(field.transform,.5f,0,0,109,210,50);
            var typed = Caption(field.transform,Onboarding.DefaultName,17,.15f,.23f,.92f,.74f);
            typed.resizeTextForBestFit = false;
            typed.horizontalOverflow = HorizontalWrapMode.Overflow;
            typed.verticalOverflow = VerticalWrapMode.Overflow;
            NameField = field.gameObject.AddComponent<InputField>();
            NameField.targetGraphic = field;
            NameField.textComponent = typed;
            NameField.transition = Selectable.Transition.None;
            NameField.navigation = new Navigation { mode = Navigation.Mode.None };
            NameField.lineType = InputField.LineType.SingleLine;
            NameField.characterLimit = Onboarding.MaxName;
            NameField.caretColor = Ink;
            NameField.customCaretColor = true;
            NameField.selectionColor = new Color(1,.84f,.25f,.6f);
            NameField.onValidateInput = (text,index,c) => Allowed(c) ? c : '\0';
            NameField.onEndEdit.AddListener(words => NameField.text = Onboarding.Clean(words));
            NameField.text = Onboarding.DefaultName;

            Coats = new Button[art.coats.Length];
            ticks = new Image[art.coats.Length];
            for (int i = 0; i < Coats.Length; i++)
            {
                var coat = (Coat)i;
                Coats[i] = Press(profile.transform,"Coat " + coat,art.coats[i],() => Choose(coat));
                Coats[i].image.preserveAspect = true;
                Place(Coats[i].transform,.5f,0,(i-2)*54,50,50,50);
                ticks[i] = Picture(Coats[i].transform,"Chosen",art.tick);
                Place(ticks[i].transform,1,0,-6,6,20,20);
            }
            Choose(Coat.Cheese);
            SkipWelcome = Press(welcome,"Skip lessons",art.mint,skip);
            Place(SkipWelcome.transform,1,1,-56.5f,-35,97,50);
            Caption(SkipWelcome.transform,SkipWords,15,.24f,.23f,.89f,.74f);

            // Shift: one short line at the bottom, and the same skip at the top right.
            coach = Picture(shop,"Coach",art.ribbon);
            coachLine = Caption(coach.transform,"",15,.15f,.23f,.92f,.74f);
            SkipShift = Press(shop,"Skip",art.mint,skip);
            Place(SkipShift.transform,1,1,-52,-35,88,50);
            Caption(SkipShift.transform,SkipWords,15,.24f,.23f,.89f,.74f);

            // First settlement: gift, pot, decoration and card, one card at a time.
            lesson = Picture(shop,"Lesson card",art.paper);
            Place(lesson.transform,0,.5f,158,0,300,200);
            lessonTitle = Caption(lesson.transform,"",20,.1f,.70f,.9f,.84f);
            lessonBody = Caption(lesson.transform,"",16,.1f,.36f,.9f,.68f);
            portrait = Picture(lesson.transform,"Portrait",art.coats[0]);
            portrait.preserveAspect = true;
            portrait.rectTransform.anchorMin = new Vector2(.62f,.36f);
            portrait.rectTransform.anchorMax = new Vector2(.9f,.70f);
            portrait.rectTransform.offsetMin = portrait.rectTransform.offsetMax = Vector2.zero;
            Go = Press(lesson.transform,"Go",art.honey,go);
            Place(Go.transform,.5f,0,-54,38,170,52);
            goLabel = Caption(Go.transform,"",18,.24f,.23f,.89f,.74f);
            Later = Press(lesson.transform,"Later",art.mint,later);
            Place(Later.transform,.5f,0,89,38,100,50);
            laterLabel = Caption(Later.transform,"",15,.24f,.23f,.89f,.74f);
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
            for (int i = 0; i < ticks.Length; i++) ticks[i].gameObject.SetActive(i == (int)coat);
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
                case Lesson.Pot: return $"화분을 놓아 가게를 꾸며요\n화분 {Onboarding.PotCost}골드\n지갑 {day.Gold}골드";
                case Lesson.Decor: return $"첫 꾸미기 보상이에요\n보상 {Onboarding.DecorReward}골드\n지갑 {day.Gold}골드";
                case Lesson.Share:
                    var t = day.Round == 1 ? day.RoundTally : day.DayTally;
                    return $"{lessons.Name}\n{day.Day}일째 첫 영업\n완벽 {t.perfect}, 골드 {t.gold}";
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
                // In the free gap of the bottom row, right of the centred action button (always centred
                // since issue #14 put the waiting line right of the counter). The width follows the layer.
                float width = Safe.sizeDelta.x, gap = 7;
                float left = width*.5f + ActionHalf + gap, right = width - 8;
                float w = Mathf.Min(CoachWidth,right - left);
                Place(coach.transform,0,0,left + w*.5f,35,w,36);
            }
            // Hidden while the oven gauge shares the top edge, and over the settlement cards.
            SkipShift.gameObject.SetActive(inside && active && !settling && day.Phase != Service.Baking);
            bool card = inside && active && lessons.Carding(day);
            lesson.gameObject.SetActive(card);
            if (card)
            {
                report.gameObject.SetActive(false);
                // Leave the room clear so the new pot can be seen.
                shade.gameObject.SetActive(false);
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
                    lessonBody.rectTransform.anchorMax = new Vector2(share ? .6f : .9f,.68f);
                    goLabel.text = lessons.Step == Lesson.Pot ? "화분 놓기" : lessons.Step == Lesson.Decor ? "보상 받기" : "공유하기";
                    laterLabel.text = share ? "다음에" : SkipWords;
                }
                Go.interactable = lessons.Step != Lesson.Pot || lessons.CanPlacePot(day);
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
#endif
