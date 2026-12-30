#if UNITY_STANDALONE_LINUX && !UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace CheeseCat.Atelier
{
    // The recorder outside the game captures its X display and private audio
    // sink together. This check uses the actual buttons, never writes a save,
    // and never calls Play or changes the position, pitch or loop flag.
    public sealed partial class WorkshopEntry
    {
        int musicLoops;
        double loopAt;
        readonly float[] outputSamples=new float[4096];

        IEnumerable<string> Hear(string label,float seconds,bool playing)
        {
            double start=Time.realtimeSinceStartupAsDouble;
            double settled=-1;
            float expected=playing ? Mathf.Pow(music.Mix.Percent*.01f,2) : 0;
            for (;;)
            {
                TickBakery(hud.StreetOpen ? Mathf.Min(.1f,Time.unscaledDeltaTime) : 0);
                yield return label;
                double now=Time.realtimeSinceStartupAsDouble;
                if (music.Voice.isPlaying!=playing || Mathf.Abs(music.Voice.volume-expected)>=.0001f)
                    settled=-1;
                else if (settled<0) settled=now;
                // Allow a full second at the final level even on software rendering.
                if (now-start>=seconds && settled>=0 && now-settled>=1) break;
                Need(now-start<12,$"Wrong music state at {label} gain={music.Voice.volume:F4} playing={music.Voice.isPlaying}");
            }
        }

        IEnumerable<string> ListenToVillage()
        {
            Application.targetFrameRate=24;
            var voice=music.Voice;
            Need(voice.clip==art.villageMusic && voice.loop && !voice.isPlaying && voice.pitch==1 &&
                GetComponents<AudioSource>().Count(v=>v.loop)==1,"One village loop expected");
            // Restore the new-shop master level in the otherwise isolated check.
            ToggleSound();
            TickBakery(0);
            ShopClick("Options");
            foreach (var v in Hear("settings",1.8f,false)) yield return v;
            ShopClick("Preview music");
            foreach (var v in Hear("preview",3,true)) yield return v;
            ShopClick("Music up");
            foreach (var v in Hear("louder",2,true)) yield return v;
            int before=voice.timeSamples;
            ShopClick("Mute music");
            foreach (var v in Hear("muted",2,false)) yield return v;
            Need(audible && music.Mix.Percent==40 && music.Mix.Muted,"Mute affected effects or volume");
            ShopClick("Mute music");
            foreach (var v in Hear("restored",2,true)) yield return v;
            Need(voice.timeSamples>before,"Unmuting restarted the song");
            ShopClick("Switch sound");
            foreach (var v in Hear("master-off",2,false)) yield return v;
            ShopClick("Music down");
            ShopClick("Switch sound");
            foreach (var v in Hear("master-on",2,true)) yield return v;
            ShopClick("Close page");
            foreach (var v in Hear("floor",2,false)) yield return v;

            var book=Serialize(owner);
            ShopClick("Village");
            // Use the same two seconds of preparation as the graphics check.
            for (int i=0;i<48;i++)
            {
                TickBakery(WalkStep);
                yield return "entry";
            }
            Need(voice.isPlaying && voice.timeSamples>before,"Village lost the preview cursor");
            double due=Time.realtimeSinceStartupAsDouble;
            int pending=0;
            foreach (string name in VillageTour())
            {
                // Run every gesture. As with an ordinary fixed update, catch up
                // between renders if the software GPU falls behind the audio.
                if (name==WalkFrame)
                {
                    due+=WalkStep;
                    if (++pending<4 && Time.realtimeSinceStartupAsDouble>=due) continue;
                }
                pending=0;
                do { yield return hud.Strolling ? "walking" : "map"; }
                while (Time.realtimeSinceStartupAsDouble<due);
            }
            Need(hud.StreetOpen && !hud.Strolling,"Walk did not return to the village map");
            // Wait out the entire original passage, including the natural loop.
            do
            {
                TickBakery(Mathf.Min(.1f,Time.unscaledDeltaTime));
                yield return "square";
            } while (musicLoops==0 || Time.realtimeSinceStartupAsDouble-loopAt<7);
            ShopClick("Close page");
            Need(!hud.StreetOpen && Serialize(owner)==book,"Music changed the shop");
            foreach (var v in Hear("exit",2,false)) yield return v;
            Need(musicLoops==1 && music.Mix.Percent==30 && !music.Mix.Muted,"Missing natural loop");
        }

        void CaptureMusicPage(string label)
        {
            // Preserve the same full frame the listener saw, including the HUD.
            var picture=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
            try
            {
                picture.ReadPixels(new Rect(0,0,Screen.width,Screen.height),0,0,false);
                File.WriteAllBytes(Path.Combine(captures,label+".png"),picture.EncodeToPNG());
            }
            finally { Destroy(picture); }
        }

        IEnumerator RecordVillageMusic()
        {
            int oldSample=0;
            var steps=ListenToVillage().GetEnumerator();
            var voice=music.Voice;
            string previous=null;
            var end=new WaitForEndOfFrame();
            using (var trace=new StreamWriter(Path.Combine(captures,"playback.csv")))
            {
                trace.WriteLine("utcMs,elapsed,dsp,page,sample,gain,listenerRms,playing,volume,muted,master");
                trace.AutoFlush=true;
                for (;;)
                {
                    try
                    {
                        if (!steps.MoveNext()) break;
                    }
                    catch (Exception error)
                    {
                        Debug.LogError("Bakery check failed "+error);
                        Application.Quit(1);
                        yield break;
                    }
                    yield return end;
                    try
                    {
                        var label=steps.Current;
                        double now=Time.realtimeSinceStartupAsDouble;
                        var sample=voice.timeSamples;
                        if (label!=previous)
                        {
                            CheckVisibleHud(Mathf.Max(1,Screen.dpi/160));
                            if (label=="settings" || label=="muted" || label=="master-off")
                            {
                                CheckSoundControls(hud.Safe.GetComponentsInChildren<UnityEngine.UI.Selectable>());
                                CaptureMusicPage(label);
                            }
                            Debug.Log($"Bakery music {label} time={now:F3} sample={sample}");
                            previous=label;
                        }
                        if (label=="walking" || label=="map" || label=="square")
                        {
                            Need(voice.isPlaying && voice.volume>.089f,"Stopped during "+label);
                            if (oldSample>voice.clip.samples*.9f && sample<voice.clip.samples*.1f)
                            {
                                musicLoops++;
                                loopAt=now;
                                Debug.Log($"Bakery music wrap time={now:F3} from={oldSample} to={sample}");
                            }
                            else Need(sample>=oldSample,"Music restarted in "+label);
                        }
                        oldSample=sample;
                        AudioListener.GetOutputData(outputSamples,0);
                        double sum=0;
                        foreach (var x in outputSamples) sum+=x*x;
                        double rms=Math.Sqrt(sum/outputSamples.Length);
                        var mix=music.Mix;
                        trace.WriteLine(FormattableString.Invariant(
                            $"{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()},{now:F6},{AudioSettings.dspTime:F6},{label},{sample},{voice.volume:F6},{rms:F8},{voice.isPlaying},{mix.Percent},{mix.Muted},{audible}"));
                    }
                    catch (Exception error)
                    {
                        Debug.LogError("Bakery check failed "+error);
                        Application.Quit(1);
                        yield break;
                    }
                    yield return null;
                }
            }
            Debug.Log($"Bakery music complete loops={musicLoops} samples={voice.clip.samples} hz={voice.clip.frequency}");
            Application.Quit(0);
        }
    }
}
#endif
