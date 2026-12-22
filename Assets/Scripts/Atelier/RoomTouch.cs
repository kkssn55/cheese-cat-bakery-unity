using UnityEngine;

namespace CheeseCat.Atelier
{
    // The furniture answers a finger, a scoop or a coin. Models keep their base on the
    // floor or the counter: only their size and tilt move, and they always come to rest.
    public sealed partial class BakehouseView
    {
        public const float TillX = 2.16f, TillZ = -.61f;

        sealed class Toy
        {
            const float Rest = .55f;
            readonly Transform part;
            readonly Vector3 size;
            readonly Quaternion stand;
            float age = Rest, press, tilt;
            public Toy(Transform part)
            {
                this.part = part;
                size = part.localScale;
                stand = part.localRotation;
            }
            public Vector3 Centre => part.position + Vector3.up*.3f;
            public void Play(float press,float tilt)
            {
                age = 0;
                this.press = press;
                this.tilt = tilt;
            }
            public void Settle(float dt)
            {
                if (age >= Rest) return;
                age = Mathf.Min(Rest,age+dt);
                float swing = age >= Rest ? 0 : Mathf.Exp(-7*age)*Mathf.Cos(age*21);
                float height = 1-press*swing;
                float width = ShopCheer.Spread(height);
                part.localScale = Vector3.Scale(size,new Vector3(width,height,width));
                part.localRotation = Quaternion.Euler(0,0,tilt*Mathf.Exp(-6*age)*Mathf.Sin(age*19))*stand;
                if (age >= Rest) part.localRotation = stand;
            }
        }

        readonly Toy[] stations = new Toy[(int)WorkPlace.Egg], decor = new Toy[4];
        Toy till;

        public void Nudge(WorkPlace place)
        {
            if ((int)place < stations.Length) stations[(int)place]?.Play(.08f,0);
        }
        public void RingTill() => till.Play(.06f,0);

        // The nearest ornament under the finger, or -1. It rocks unless the player wants less motion.
        public int TouchDecor(Vector2 pixel,float finger,bool still)
        {
            int nearest = -1;
            float best = finger;
            for (int i = 0; i < decor.Length; i++)
            {
                float far = Vector2.Distance(pixel,Camera.WorldToScreenPoint(decor[i].Centre));
                if (far > best) continue;
                best = far;
                nearest = i;
            }
            if (nearest >= 0 && !still) decor[nearest].Play(.03f,4);
            return nearest;
        }

        public void Settle(float dt)
        {
            foreach (var toy in stations) toy?.Settle(dt);
            foreach (var toy in decor) toy.Settle(dt);
        }
    }
}
