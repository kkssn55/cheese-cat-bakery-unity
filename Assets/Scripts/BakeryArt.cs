#if UNITY_EDITOR // Preserved only for the CounterStudy regression fixture.
using System;
using CheeseCat;
using UnityEngine;

// Main.unity links only the art used on this path. All bread sprites use the face-free set.
[Serializable]
public sealed class BakeryArt
{
    public Sprite home, coin, plant, hint, tray, slot, panel, close;
    public Sprite gold, mint, pink, guide;
    public Sprite flour, milk, egg;
    public Sprite student, ovenPose, happyPose, heart, ovenTrack, ovenFill, paw;
    public Sprite cheese, croissant, melon, baguette, donut, cake, pudding, cookie;

    public Sprite Picture(Bread id)
    {
        switch (id)
        {
            case Bread.Cheese: return cheese;
            case Bread.Croissant: return croissant;
            case Bread.Melon: return melon;
            case Bread.Baguette: return baguette;
            case Bread.Donut: return donut;
            case Bread.Cake: return cake;
            case Bread.Pudding: return pudding;
            case Bread.Cookie: return cookie;
            default: return null;
        }
    }
}
#endif
