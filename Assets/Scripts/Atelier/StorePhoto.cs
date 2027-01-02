using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

namespace CheeseCat.Atelier
{
    public sealed partial class WorkshopEntry
    {
        void PreparePhotos()
        {
            string folder=Application.persistentDataPath;
#if !UNITY_EDITOR && (UNITY_STANDALONE_LINUX || (UNITY_IOS && BAKERY_SIMULATOR_REVIEW))
            if (isolated) folder=captures ?? Application.temporaryCachePath;
#endif
            hud.PhotoFile=Path.Combine(folder,"cards","shop.png");
            hud.Shutter=controls=>StartCoroutine(PrintShop(controls));
        }

        // A bookend frame after the UI has disappeared. Let Unity render the
        // live baker, light, stock, room and camera exactly as the player saw them.
        IEnumerator PrintShop(RectTransform controls)
        {
            yield return new WaitForEndOfFrame();
            if (!hud.IsTaking(controls)) yield break;
            Texture2D image=null;
            try
            {
                try
                {
                    image=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
                    image.ReadPixels(new Rect(0,0,image.width,image.height),0,0,false);
                }
                catch (Exception e) when (ShopHud.PhotoError(e))
                {
                    Debug.LogWarning("Shop picture: "+e.GetType().Name);
                    hud.Developed(false);
                    yield break;
                }

                // The status must be visible before PNG compression, but never
                // be baked into the photograph. A resize can rebuild the camera
                // in the meantime. Only the original shutter owns this print.
                hud.Developing();
                yield return null;
                yield return new WaitForEndOfFrame();
                if (!hud.IsTaking(controls)) yield break;
                bool saved=SavePrint(image);
                hud.Developed(saved);
                if (saved) Tone(Foley.Page);
            }
            finally
            {
                if (image) Destroy(image);
            }
        }

        bool SavePrint(Texture2D image)
        {
            bool saved=false;
            try
            {
                var png=image.EncodeToPNG();
                if (png==null || png.Length==0) throw new IOException("No picture");
                string path=hud.PhotoFile;
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                // A failed write must leave the last complete photo available.
                string temp=path+".new",old=path+".previous";
                File.WriteAllBytes(temp,png);
                if (File.Exists(path))
                {
                    if (File.Exists(old)) File.Delete(old);
                    File.Move(path,old);
                }
                File.Move(temp,path);
                saved=true;
                if (File.Exists(old)) File.Delete(old);
            }
            catch (Exception e) when (ShopHud.PhotoError(e))
            {
                Debug.LogWarning("Shop picture: "+e.GetType().Name);
            }
            return saved;
        }
    }

    public sealed partial class ShopHud
    {
        internal Action<RectTransform> Shutter;
        internal string PhotoFile;
        internal bool Exposing => exposing && page==Page.Camera;
        internal bool Posing => page==Page.Camera;
        bool exposing;
        Texture2D print;
        RectTransform photoTools;

        internal static bool PhotoError(Exception e) => e is IOException || e is UnauthorizedAccessException ||
            e is UnityException || e is NotSupportedException || e is ArgumentException;

        string LastPhoto => File.Exists(PhotoFile) ? PhotoFile : PhotoFile+".previous";
        bool HasPhoto() => !string.IsNullOrEmpty(PhotoFile) && File.Exists(LastPhoto);

        void ReleasePhoto()
        {
            if (print) UnityEngine.Object.Destroy(print);
            print=null;
            photoTools=null;
            exposing=false;
        }

        internal bool IsTaking(RectTransform controls) => Exposing && controls && controls==photoTools;

        internal void Developing()
        {
            var status=Sheet(Leaf,"Saving photograph",PaperRole.Chip,
                Mathf.Min(Inner,U(BakeryTheme.CardMeasure)),ActionHeight);
            Position(status.transform,0,FooterY,status.rectTransform.rect.width,ActionHeight);
            Caption(status.transform,"사진을 저장하고 있어요",Theme.body,.05f,0,.95f,1);
        }

        internal void Developed(bool saved)
        {
            if (!Exposing) return;
            ShowPage(saved ? Page.Picture : Page.Camera);
            if (!saved) Toast("저장 공간을 확인해 주세요.");
        }

        bool DisplayPhoto()
        {
            try
            {
                if (!HasPhoto()) return false;
                print=new Texture2D(2,2,TextureFormat.RGB24,false);
                if (!print.LoadImage(File.ReadAllBytes(LastPhoto),true)) return false;
                float fit=Mathf.Min(Inner/print.width,(FirstY-FooterY-ActionHeight*.5f-Gap)/print.height);
                var photo=Box(Leaf,"My bakery").gameObject.AddComponent<RawImage>();
                photo.texture=print;
                photo.raycastTarget=false;
                Position(photo.transform,0,(ActionHeight-Touch)*.5f,print.width*fit,print.height*fit);
                return true;
            }
            catch (Exception e) when (PhotoError(e)) { return false; }
        }

        void PhotoPage()
        {
            SetShade(page==Page.Picture);
            sheet=Picture(Safe,"Photograph",art.receiptPaper);
            sheet.enabled=false;
            Position(Leaf,0,0,Safe.sizeDelta.x,Safe.sizeDelta.y);
            bool preview=page==Page.Camera;
            bool readable=!preview && DisplayPhoto();
            bool replace=HasPhoto();
            float h=Touch,w=Mathf.Min(Inner-Touch-Gap,U(472));
            if (preview)
            {
                var mark=Sheet(Leaf,"Stamp",PaperRole.Chip,w,U(56),true);
                Place(mark.transform,0,1,w/2+Theme.padding,-Theme.padding-U(28),w,U(56));
                Symbol(mark.transform,art.Tool("paw"),-w*.424f,0,U(32),Pigment.Cheese400);
                Caption(mark.transform,$"치즈냥   ·   매장 {Store.FloorLevel+1}단계   ·   친구 {Store.AlbumSize}/6",
                    Theme.caption,.15f,.03f,.95f,.97f);
            }
            photoTools=Relative(Leaf,"Camera controls",0,0,1,1);
            Close(photoTools,"Close page",BackPage);
            if (!preview)
            {
                var status=Sheet(photoTools,"Picture storage",PaperRole.Chip,w,h);
                Place(status.transform,0,1,w/2+Theme.padding,-Theme.padding-h/2,w,h);
                titleLine=Caption(status.transform,readable ? "이 기기에 보관한 사진" : "사진을 열지 못했어요.",
                    Theme.body,.05f,.03f,.95f,.97f);
            }
            float size=Mathf.Min((Inner-Gap)*.5f,U(300)), x=(size+Gap)*.5f;
            Key(photoTools,"Leave photo",()=>ShowPage(Page.Floor),-x,FooterY,size,ActionHeight,"영업 계속");
            if (preview)
                Key(photoTools,"Take photo",()=>
                {
                    if (exposing || Shutter==null) return;
                    exposing=true;
                    photoTools.gameObject.SetActive(false);
                    Shutter(photoTools);
                },x,FooterY,size,ActionHeight,replace ? "이 사진으로 교체" : "앱에 한 장 저장",PaperRole.Primary);
            else
                Key(photoTools,"Retake",()=>ShowPage(Page.Camera),x,FooterY,size,ActionHeight,"다시 찍기",PaperRole.Primary);
        }
    }
}
