#if UNITY_STANDALONE_LINUX && !UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace CheeseCat.Atelier
{
    // Issue #4 §5 / issue #14: the first three minutes, connected to the shop. The rules live in
    // Core/Onboarding.cs; this file only stores the lesson save and drives the HUD and the pot.
    public sealed partial class WorkshopEntry
    {
        const string LessonKey = Key + ".lessons";
        Onboarding lessons;
        // Where the share card is written. The verification player points it at its capture folder.
        string cardFolder;
        bool sharing;

        void PrepareLessons()
        {
            lessons = LoadLessons();
            hud.ConnectLessons(SkipLessons,LessonGo,LessonLater);
            day.AssistMs = lessons.Assist(day);
            ShowLessons();
        }

        // New guests start the lessons. A returning player (a shop save without a lesson save) and an
        // unreadable lesson save never replay them, so the opening gift is paid at most once.
        Onboarding LoadLessons()
        {
            if (isolated) return Onboarding.Finished();
            if (PlayerPrefs.HasKey(LessonKey))
            {
                try { return Onboarding.Restore(JsonUtility.FromJson<LessonSave>(PlayerPrefs.GetString(LessonKey))) ?? Onboarding.Finished(); }
                catch (ArgumentException) { return Onboarding.Finished(); }
            }
            return PlayerPrefs.HasKey(Key) ? Onboarding.Finished() : new Onboarding();
        }

        // Written with the day save, so the wallet and the lesson rewards never disagree.
        void SaveLessons()
        {
            if (isolated || lessons == null) return;
            PlayerPrefs.SetString(LessonKey,JsonUtility.ToJson(lessons.Snapshot()));
        }

        void StoreLessons()
        {
            if (inside) Save();
            else if (!isolated)
            {
                SaveLessons();
                PlayerPrefs.Save();
            }
        }

        // Every frame after the day has moved, and once when the shop opens.
        void Lessons()
        {
            if (lessons == null) return;
            if (inside && lessons.Step == Lesson.Profile)
            {
                lessons.Begin(hud.Typed,hud.Chosen);
                StoreLessons();
            }
            day.AssistMs = lessons.Assist(day);
            if (inside && lessons.Follow(day)) Save();
            day.AssistMs = lessons.Assist(day);
            ShowLessons();
        }

        void ShowLessons()
        {
            if (view != null) view.Pot.gameObject.SetActive(lessons.Pot);
            hud.ShowLessons(lessons,day,inside);
        }

        // The first settlement card's button: opens the lesson cards instead of the next round.
        bool HoldLessons()
        {
            if (lessons == null || !lessons.Holding(day)) return false;
            if (lessons.Collect(day))
            {
                Save();
                Tone(1.5f);
                ShowLessons();
            }
            return true;
        }

        void SkipLessons()
        {
            if (lessons == null || sharing) return;
            lessons.Skip();
            day.AssistMs = 0;
            StoreLessons();
            Tone(1.12f);
            ShowLessons();
        }

        void LessonGo()
        {
            if (lessons == null || sharing) return;
            bool done = false;
            switch (lessons.Step)
            {
                case Lesson.Pot: done = lessons.PlacePot(day); break;
                case Lesson.Decor: done = lessons.ClaimDecor(day); break;
                case Lesson.Share: StartCoroutine(ShareCard()); return;
            }
            if (!done) return;
            Save();
            Tone(1.68f);
            ShowLessons();
        }

        void LessonLater()
        {
            if (lessons == null || sharing) return;
            if (lessons.Step == Lesson.Share) lessons.Share(false);
            else lessons.Skip();
            Save();
            Tone(1.12f);
            ShowLessons();
        }

        // Writes the card as a PNG. Handing it to the system share sheet needs a native bridge that this
        // project does not have yet (issue #14 decision), so accepting only keeps the image.
        IEnumerator ShareCard()
        {
            sharing = true;
            hud.CardButtons(false);
            yield return new WaitForEndOfFrame();
            bool written = false;
            try
            {
                var area = hud.CardPixels();
                int x = Mathf.Clamp(Mathf.RoundToInt(area.xMin),0,Screen.width-1);
                int y = Mathf.Clamp(Mathf.RoundToInt(area.yMin),0,Screen.height-1);
                int w = Mathf.Clamp(Mathf.RoundToInt(area.width),1,Screen.width-x);
                int h = Mathf.Clamp(Mathf.RoundToInt(area.height),1,Screen.height-y);
                var image = new Texture2D(w,h,TextureFormat.RGB24,false);
                try
                {
                    image.ReadPixels(new Rect(x,y,w,h),0,0,false);
                    image.Apply(false);
                    var folder = Directory.CreateDirectory(cardFolder ?? Path.Combine(Application.persistentDataPath,"cards"));
                    byte[] png = image.EncodeToPNG();
                    if (png == null || png.Length == 0) throw new IOException("Empty card");
                    File.WriteAllBytes(Path.Combine(folder.FullName,"first-shift.png"),png);
                    written = true;
                }
                finally { Destroy(image); }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is UnityException)
            {
                Debug.LogWarning("Card save failed: " + e.GetType().Name);
            }
            finally
            {
                sharing = false;
                hud.CardButtons(true, !written);
            }
            if (written && lessons.Share(true))
            {
                Save();
                Tone(1.68f);
            }
            ShowLessons();
        }
    }
}
#endif
