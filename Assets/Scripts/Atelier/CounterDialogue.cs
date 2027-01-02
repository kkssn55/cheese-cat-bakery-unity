using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CheeseCat.Atelier
{
    // A line may be completed or dismissed, never accepted by tapping the text.
    public sealed class CounterDialogue : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler
    {
        internal PaperContact Contact;
        internal System.Action PressSound;
        int? held, released;
        Text body,nameTag,note;
        Vector2 textHome;
        Image picture;
        string line,guest;
        Sprite order;
        readonly Dictionary<PaperSurface,(string title,Sprite loaf)> hints=
            new Dictionary<PaperSurface,(string,Sprite)>();
        internal bool Reading { get; private set; }

        internal void Header(Text tag,Image loaf,Text guide)
        {
            nameTag=tag;
            guest=tag.text;
            picture=loaf;
            order=loaf.sprite;
            note=guide;
        }

        // Bind art and price to the key the user actually pressed. Never
        // look a price up on a different ticket once the finger is down.
        internal void Hint(Button key,string title,string words,Sprite loaf=null)
        {
            var face=key.GetComponent<PaperSurface>();
            face.Hint=words;
            hints[face]=(title,loaf);
        }

        internal void Explain(PaperSurface key,string words)
        {
            Reading=true;
            body.rectTransform.anchoredPosition=new Vector2(textHome.x,0);
            if (note) note.gameObject.SetActive(false);
            (string title,Sprite loaf) pair=key && hints.TryGetValue(key,out var saved) ? saved : ("안내",null);
            nameTag.text=pair.title;
            picture.sprite=pair.loaf ? pair.loaf : order;
            body.text=words;
        }

        // A hold may start on the first character. Restore the complete
        // request and its picture together, without another typing delay.
        internal void Restore()
        {
            if (!Reading) return;
            Reading=false;
            body.rectTransform.anchoredPosition=textHome;
            if (note) note.gameObject.SetActive(true);
            nameTag.text=guest;
            picture.sprite=order;
            Write(line.Length);
        }
        int speed, visible;
        float began;
        System.Action next;

        public void Begin(Text label,string words,int rate,System.Action onNext)
        {
            body=label;
            textHome=body.rectTransform.anchoredPosition;
            line=words;
            speed=rate;
            began=Time.unscaledTime;
            next=onNext;
            Write(1);
        }

        void Write(int length)
        {
            visible=Mathf.Min(line.Length,length);
            body.text=line.Substring(0,visible);
        }

        void Update()
        {
            if (!Reading && body && visible<line.Length)
            {
                int count=1+Mathf.FloorToInt((Time.unscaledTime-began)*speed);
                if (count>visible) Write(count);
            }
        }

        public void OnPointerDown(PointerEventData tap)
        {
            if (tap.button!=PointerEventData.InputButton.Left || held.HasValue) return;
            if (Contact!=null && !Contact.Begin(this,tap)) return;
            held=tap.pointerId;
            released=null;
            PressSound?.Invoke();
        }

        public void OnPointerUp(PointerEventData tap)
        {
            if (held!=tap.pointerId) return;
            if (tap.eligibleForClick) released=tap.pointerId;
            held=null;
            Contact?.End(this);
        }

        void OnDisable()
        {
            held=released=null;
            Contact?.End(this);
        }

        public void OnPointerClick(PointerEventData tap)
        {
            if (tap.button!=PointerEventData.InputButton.Left || released!=tap.pointerId) return;
            released=null;
            if (Reading) Restore();
            else if (visible<line.Length) Write(line.Length);
            else next();
        }
    }
}
