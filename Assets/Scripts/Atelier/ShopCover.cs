using UnityEngine;
using UnityEngine.UI;

namespace CheeseCat.Atelier
{
    public sealed partial class ShopHud
    {
        CanvasGroup cover;
        RawImage coverArt;
        Image coverLabel;

        internal void PrepareCover()
        {
            welcome.gameObject.SetActive(false);
            SetShade(false);
            var layer=Relative(canvas.transform,"Opening bakery",0,0,1,1);
            cover=layer.gameObject.AddComponent<CanvasGroup>();
            cover.interactable=false;
            coverArt=layer.gameObject.AddComponent<RawImage>();
            coverArt.texture=art.openingArt;
            coverLabel=Sheet(layer,"Opening status",PaperRole.Chip,1,1);
            Caption(coverLabel.transform,"가게를 준비하고 있어요",Theme.body,.05f,0,.95f,1);
            FitCover();
        }

        // The kitchen is painted across the middle of the artwork. Crop its
        // edges to fill the device. Keep the status inside the live safe area.
        void FitCover()
        {
            if (!cover) return;
            float ratio=(float)width/height*coverArt.texture.height/coverArt.texture.width;
            float w=Mathf.Min(1,ratio), h=Mathf.Min(1,1/ratio);
            coverArt.uvRect=new Rect((1-w)*.5f,(1-h)*.5f,w,h);
            float row=Mathf.Max(U(Theme.chipHeight),2*BakeryTheme.BodyPoints*pixelsPerPoint/scale);
            float measure=Mathf.Max(U(BakeryTheme.CardMeasure),BakeryTheme.BodyPoints*12*pixelsPerPoint/scale);
            Place(coverLabel.transform,0,0,last.center.x/scale,last.yMin/scale+.5f*row,
                Mathf.Min(Safe.rect.width,measure),row);
        }

        void LiftCover(float amount)
        {
            if (!cover) return;
            cover.alpha=amount;
            // The book and the storefront are ready before the fade starts.
            cover.blocksRaycasts=false;
            if (amount>0) return;
            cover.gameObject.SetActive(false);
            Object.Destroy(cover.gameObject);
            cover=null;
            coverArt=null;
            coverLabel=null;
        }
    }
}
