#if !UNITY_EDITOR && (UNITY_STANDALONE_LINUX || (UNITY_IOS && BAKERY_SIMULATOR_REVIEW))
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Clock=System.Diagnostics.Stopwatch;

namespace CheeseCat.Atelier
{
    public sealed partial class WorkshopEntry
    {
        const string RestingKey="key-resting", DepressedKey="key-pressed";
        const int TouchSamples=12;
        readonly List<string> responses=new List<string>();
        Texture2D keyArea;
        Color32[] unpressed;
        Rect tapRect;
        long beganTap,handledTap;
        string probing;

        // Measure both sides of the event loop. Read back only the interior of
        // the actual button after composition. This waits for the rendered pixels,
        // unlike timing Button.OnPointerDown alone. It excludes hardware input
        // sampling and panel scan-out, and includes the readback stall.
        IEnumerable<string> ProbeTaps(string id)
        {
            var key=hud.Safe.GetComponentsInChildren<PaperButton>().Single(b=>b.name==id);
            var box=BoundsOf(key);
            int side=Mathf.FloorToInt(Mathf.Min(box.width,box.height)*.72f);
            tapRect=new Rect(Mathf.Round(box.center.x-side*.5f),Mathf.Round(box.center.y-side*.5f),side,side);
            probing=id;
            keyArea=new Texture2D(side,side,TextureFormat.RGB24,false);
            var tap=new PointerEventData(EventSystem.current) { position=box.center, pointerId=7 };
            var hits=new List<RaycastResult>();
            EventSystem.current.RaycastAll(tap,hits);
            Need(hits.Count>0 && hits[0].gameObject==key.gameObject,"Covered tap probe "+id);
            for (int i=0;i<TouchSamples;i++)
            {
                yield return RestingKey;
                tap.eligibleForClick=true;
                beganTap=Clock.GetTimestamp();
                ExecuteEvents.Execute(key.gameObject,tap,ExecuteEvents.pointerDownHandler);
                handledTap=Clock.GetTimestamp();
                Need(key.GetComponent<PaperSurface>().Pressed && BoundsOf(key)==box,"Missed press on "+id);
                yield return DepressedKey;
                ExecuteEvents.Execute(key.gameObject,tap,ExecuteEvents.pointerExitHandler);
                ExecuteEvents.Execute(key.gameObject,tap,ExecuteEvents.pointerUpHandler);
                Need(!tap.eligibleForClick && !key.GetComponent<PaperSurface>().Pressed,"Missed release on "+id);
            }
            Destroy(keyArea);
            unpressed=null;
        }

        void MeasureTap(string label)
        {
            // Timestamp entry to the end-of-frame probe separately. A slow
            // frame and a GPU-to-CPU readback stall need different fixes.
            long endOfFrame=Clock.GetTimestamp();
            keyArea.ReadPixels(tapRect,0,0,false);
            long received=Clock.GetTimestamp();
            var pixels=keyArea.GetPixels32();
            if (label==RestingKey)
            {
                unpressed=pixels;
                return;
            }
            int changed=0;
            for (int i=0;i<pixels.Length;i++)
            {
                var a=pixels[i];
                var b=unpressed[i];
                if (Math.Abs(b.b-a.b)>=20 || Math.Abs(b.g-a.g)>=20 || Math.Abs(b.r-a.r)>=20) changed++;
            }
            Need(changed*10>=pixels.Length,"No visible press on "+probing);
            double Ms(long t) => 1000.0*(t-beganTap)/Clock.Frequency;
            responses.Add(FormattableString.Invariant(
                $"{probing}\t{Ms(handledTap):F4}\t{Ms(received):F4}\t{changed}\t{pixels.Length}\t{Ms(endOfFrame):F4}"));
        }

        void WriteTaps()
        {
            Need(responses.Count==TouchSamples*6 && presses.Count>0,"Missing tap probes");
            File.WriteAllLines(Path.Combine(captures,"response.tsv"),
                new[]{"button\tcallbackMs\treadbackMs\tchanged\tpixels\tendOfFrameMs"}.Concat(responses));
        }
    }
}
#endif
