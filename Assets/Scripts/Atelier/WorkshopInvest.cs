#if UNITY_STANDALONE_LINUX && !UNITY_EDITOR
namespace CheeseCat.Atelier
{
    // Issue #14: the shop investments, connected to the shop. The rules live in Core/OvenDay.cs; this
    // file only passes the card's buttons on and saves after a purchase.
    public sealed partial class WorkshopEntry
    {
        void PrepareInvest() => hud.ConnectInvest(OpenInvest,PickInvest,BuyInvest,CloseInvest);

        // From a settlement card only, and not during the first three minutes.
        void OpenInvest()
        {
            if (!inside || !day.Settling || hud.Investing || (lessons != null && lessons.Active)) return;
            hud.OpenInvest(day);
            Tone(1.33f);
            Draw(0);
        }

        void PickInvest(int index)
        {
            if (!hud.Investing) return;
            hud.Pick(index);
            Tone(1.12f);
            Draw(0);
        }

        // The gold leaves the wallet and the bread joins the menu in the same call, and both are saved
        // at once. The card stays open and shows the purchase.
        void BuyInvest()
        {
            if (!hud.Investing || !day.Invest(OvenDay.Investments[hud.Picked].Id)) return;
            Save();
            Tone(1.68f);
            Draw(0);
        }

        void CloseInvest()
        {
            if (!hud.Investing) return;
            hud.CloseInvest();
            Tone(1.12f);
            Draw(0);
        }
    }
}
#endif
