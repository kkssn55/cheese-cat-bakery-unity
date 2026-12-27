using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CheeseCat.Atelier
{
    // A line may be completed or dismissed, never accepted by tapping the text.
    public sealed class CounterDialogue : MonoBehaviour, IPointerClickHandler
    {
        Text body;
        string line;
        int speed, visible;
        float began;
        System.Action next;

        public void Begin(Text label,string words,int rate,System.Action onNext)
        {
            body=label;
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
            if (body && visible<line.Length)
            {
                int count=1+Mathf.FloorToInt((Time.unscaledTime-began)*speed);
                if (count>visible) Write(count);
            }
        }

        public void OnPointerClick(PointerEventData tap)
        {
            if (tap.button!=PointerEventData.InputButton.Left) return;
            if (visible<line.Length) Write(line.Length);
            else next();
        }
    }
}
