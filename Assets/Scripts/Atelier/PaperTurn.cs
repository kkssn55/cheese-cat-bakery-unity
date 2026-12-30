using UnityEngine;

namespace CheeseCat.Atelier
{
    // One easing curve for both the sliding paper and the fade on full-height pages.
    public struct PaperTurn
    {
        float remaining;
        public bool Moving => remaining>0;
        public float Offset
        {
            get
            {
                float t=remaining/BakeryTheme.TurnSeconds;
                return t*t*(3-2*t);
            }
        }

        public static float Travel(float frame,float sheet,float distance) =>
            Mathf.Clamp((frame-sheet)*.5f,0,distance);

        public void Begin() => remaining=BakeryTheme.TurnSeconds;

        public void Advance(float seconds,bool held)
        {
            if (held || !(seconds>0)) return;
            remaining=Mathf.Max(0,remaining-seconds);
        }
    }

    public sealed partial class ShopHud
    {
        enum Stage { Store, Welcome, Profile, Oven, Lesson, Receipt, Investment }
        (Stage,Page,int) lastView;
        PaperTurn turn;
        float previousShade, initialShade;
        bool seenPaper, shadeRequested, lastShade;

        void SetShade(bool show)
        {
            shadeRequested=show;
            // Dimming may still be fading out when the next page opens.
            // Don't intercept a new tap on the underlying shop.
            shade.raycastTarget=show;
            shade.gameObject.SetActive(show || previousShade>0);
        }
        readonly CanvasGroup ink;

        (Stage,Page,int) CurrentView()
        {
            if (welcome.gameObject.activeSelf)
                return (profile && profile.gameObject.activeSelf ? Stage.Profile : Stage.Welcome,Page.Floor,0);
            if (!shop.gameObject.activeSelf)
                return (Stage.Store,page,page==Page.Price ? (int)chosenBread : page==Page.Ledger ? offset : 0);
            if (Investing) return (Stage.Investment,Page.Floor,0);
            if (lesson && lesson.gameObject.activeSelf) return (Stage.Lesson,Page.Floor,(int)shownLesson);
            return (report && report.gameObject.activeSelf ? Stage.Receipt : Stage.Oven,Page.Floor,0);
        }

        // The conversation sits on the baseline and the interior preview
        // hangs from the top. Both keep their own authored anchor and offset.
        bool Centred => sheet && shadeRequested && sheet.rectTransform.anchorMin.y==.5f;
        internal float PaperTravel => Centred
            ? PaperTurn.Travel(Safe.rect.height,PanelH,U(BakeryTheme.TurnDistance)) : 0;

        // Evaluate the final page of the frame, after customer, paper, lesson
        // and escape handling. A price change or a redraw doesn't restart it.
        // No transparent copy of the outgoing controls can receive input.
        internal void TurnPage(float seconds,bool settle=false)
        {
            var next=CurrentView();
            if (!seenPaper || lastView!=next || lastShade!=shadeRequested)
            {
                lastView=next;
                lastShade=shadeRequested;
                // The first frame may include scene construction or a resume.
                // Start here instead of charging that time to the transition.
                seconds=0;
                seenPaper=true;
                initialShade=previousShade;
                turn.Begin();
            }
            if (!turn.Moving) return;
            float travel=PaperTravel;
            bool finish=settle || (cover || travel==0) && contact.Held;
            turn.Advance(finish ? BakeryTheme.TurnSeconds : seconds,contact.Held && !finish);
            float t=turn.Offset;
            LiftCover(t);
            // The safe area and edge controls never move. Only slide a centred
            // sheet that fits wholly inside the frame. At 0 clearance use the
            // same curve for a fade, including the storefront and oven tools.
            if (Centred) sheet.rectTransform.anchoredPosition=Vector2.down*(travel*t);
            ink.alpha=travel>0 || cover ? 1 : 1-t;
            previousShade=Mathf.Lerp(shadeRequested ? Theme.dimOpacity : 0,initialShade,t);
            if (!shadeRequested && !turn.Moving) shade.gameObject.SetActive(false);
            shade.color=Theme.Tint(Pigment.Cocoa900,previousShade);
        }
    }
}
