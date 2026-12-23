using System;
using System.Collections.Generic;

namespace CheeseCat
{
    // The loose end of an ear, a scarf or a hat brim. It is pulled to where the body carries it,
    // gets there late, swings past and settles. Solved exactly for a pull that moves in a straight
    // line, so 30 and 120 frames a second swing alike and a slow frame cannot blow it up.
    public struct SoftTip
    {
        // A longer pause or a wider step than this is somebody new in another place, not a swing.
        public const float Pause=.25f, Leap=9;
        float x,y,z, speedX,speedY,speedZ, goalX,goalY,goalZ;
        bool live;
        public float X => x;
        public float Y => y;
        public float Z => z;

        public void Rest(float atX,float atY,float atZ)
        {
            x=goalX=atX; y=goalY=atY; z=goalZ=atZ;
            speedX=speedY=speedZ=0;
            live=true;
        }

        // hertz: how fast it swings. damping: 0 swings for ever, 1 only returns.
        // drag: the share of the damping that holds it back against the room instead of the body.
        public void Follow(float atX,float atY,float atZ,float seconds,float hertz,float damping,float drag)
        {
            float far=Math.Abs(atX-goalX)+Math.Abs(atY-goalY)+Math.Abs(atZ-goalZ);
            if (!live || seconds<0 || seconds>Pause || far>Leap*Math.Max(seconds,.02f)) { Rest(atX,atY,atZ); return; }
            if (seconds==0) return;
            double w=2*Math.PI*hertz, fall=damping*w, turn=w*Math.Sqrt(1-damping*damping);
            float fade=(float)Math.Exp(-fall*seconds), c=(float)Math.Cos(turn*seconds), s=(float)Math.Sin(turn*seconds);
            float late=(float)(2*damping*drag/w), a=(float)fall, b=(float)turn;
            Swing(ref x,ref speedX,goalX,atX,seconds,late,fade,c,s,a,b);
            Swing(ref y,ref speedY,goalY,atY,seconds,late,fade,c,s,a,b);
            Swing(ref z,ref speedZ,goalZ,atZ,seconds,late,fade,c,s,a,b);
            goalX=atX; goalY=atY; goalZ=atZ;
        }

        static void Swing(ref float at,ref float speed,float from,float to,float seconds,float late,float fade,
            float c,float s,float a,float b)
        {
            float pace=(to-from)/seconds, lag=late*pace;
            float off=at-from+lag, rush=(speed-pace+a*off)/b;
            at=to-lag+fade*(off*c+rush*s);
            speed=pace+fade*((b*rush-a*off)*c-(b*off+a*rush)*s);
        }
    }

    public enum SoftKind { Ear, Cloth, Kept }

    // One loose part of a guest in the guest's standing space: the soles at 0, the cat one unit
    // tall, x and z as Unity shows them, the face towards +z. Measured on the imported models.
    public sealed class SoftPart
    {
        public readonly string Name;
        public readonly SoftKind Kind;
        // It hangs from here and is measured at the tip.
        public readonly float X,Y,Z, TipX,TipY,TipZ;
        // Away from the body. In, Out and Side are the farthest it ever leans, in degrees.
        public float OutX,OutY,OutZ, In,Out,Side;
        public float Hertz=3.4f, Damping=.2f, Drag=.8f;
        // The height of the skin that carries it. A scarf is tied where the head turns and lies on the chest.
        public float Held;
        // How far the part reaches beside its axis, where along it the whole surface follows, where
        // past the tip it ends, and the depth in front of which it lies.
        public float Wide=1, Reach=.8f, Ends=9, Front=-9;
        // The whole piece swings; only the red silk swings; a quarter of a round brim.
        public bool Rigid, Silk, Brim;
        // How far each step pushes it out: the leg under an apron, the air under a scarf.
        public float Kick;
        // How much longer or shorter a fast move makes it.
        public float Give;
        public float Length { get; }
        readonly float ax,ay,az;

        public SoftPart(string name,SoftKind kind,float x,float y,float z,float tipX,float tipY,float tipZ)
        {
            Name=name; Kind=kind;
            X=x; Y=Held=y; Z=z; TipX=tipX; TipY=tipY; TipZ=tipZ;
            float dx=tipX-x, dy=tipY-y, dz=tipZ-z;
            Length=(float)Math.Sqrt(dx*dx+dy*dy+dz*dz);
            ax=dx/Length; ay=dy/Length; az=dz/Length;
        }

        public const float BrimFrom=.27f, BrimTo=.48f;
        // How far a point of the surface goes along with the tip, 0 to 1.
        public float Pull(float x,float y,float z,bool silk=false)
        {
            if (Rigid) return 1;
            if (Silk && !silk) return 0;
            if (Brim)
            {
                float r=(float)Math.Sqrt(x*x+z*z), toward=(x*OutwardX+z*OutwardZ)/Math.Max(r,1e-5f);
                return toward<=0 ? 0 : SoftBody.Ease(BrimFrom,BrimTo,r)*toward*toward;
            }
            const float past=.22f;
            float dx=x-X, dy=y-Y, dz=z-Z, along=dx*ax+dy*ay+dz*az;
            float beside=(float)Math.Sqrt(Math.Max(0,dx*dx+dy*dy+dz*dz-along*along));
            return SoftBody.Ease(0,Reach,along/Length)*(1-SoftBody.Ease(Ends,Ends+past,along/Length))*(1-SoftBody.Ease(Wide,Wide*1.36f,beside))*
                SoftBody.Ease(Front-.012f,Front+.006f,z);
        }
        float OutwardX => Math.Abs(TipX)>Math.Abs(TipZ) ? Math.Sign(TipX) : 0;
        float OutwardZ => Math.Abs(TipX)>Math.Abs(TipZ) ? 0 : Math.Sign(TipZ);
    }

    // What is loose on every cat that walks through the shop, and what their mood does to it.
    public static class SoftBody
    {
        public static float Ease(float low,float high,float v)
        {
            float t=Math.Min(1,Math.Max(0,(v-low)/(high-low)));
            return t*t*(3-2*t);
        }

        // A lean that never passes its stop and meets it softly.
        public static float Lean(float degrees,float low,float high)
        {
            float stop=degrees<0 ? low : high;
            return stop<=0 ? 0 : (float)(stop*Math.Tanh(degrees/stop));
        }

        static void Ears(List<SoftPart> body,float x,float y,float z,float tipX,float tipY,float tipZ,
            float wide,float inward,float hertz)
        {
            for (int side=-1;side<=1;side+=2)
                body.Add(new SoftPart(side<0 ? "Ear L" : "Ear R",SoftKind.Ear,side*x,y,z,side*tipX,tipY,tipZ)
                {
                    OutX=side, In=inward, Out=22, Side=16, Hertz=hertz, Damping=.17f, Drag=.7f, Wide=wide, Give=.12f
                });
        }

        static SoftPart[] Make(string model)
        {
            var body=new List<SoftPart>();
            switch(model)
            {
                case "town_hamlet_cat_black": Ears(body,.222f,.855f,.075f,.238f,.998f,.125f,.074f,12,4.1f); break;
                case "town_hamlet_cat_calico_plump": Ears(body,.236f,.815f,-.015f,.277f,.996f,.002f,.086f,7,3.5f); break;
                case "town_hamlet_cat_white": Ears(body,.252f,.855f,.005f,.248f,.997f,.013f,.076f,8,4f); break;
                case "town_hamlet_cat_calico_glasses":
                    Ears(body,.232f,.850f,.055f,.232f,.996f,.080f,.078f,12,3.8f);
                    // The two loops of the bow tie.
                    for (int side=-1;side<=1;side+=2)
                        body.Add(new SoftPart(side<0 ? "Bow L" : "Bow R",SoftKind.Cloth,side*.018f,.318f,.272f,side*.098f,.318f,.286f)
                        {
                            OutY=1, In=17, Out=17, Side=6, Hertz=4.4f, Damping=.15f, Drag=.5f, Wide=.052f, Reach=.7f, Ends=1.1f, Front=.236f
                        });
                    break;
                case "town_hamlet_cat_orange_scarf":
                    Ears(body,.198f,.850f,.070f,.206f,.997f,.078f,.078f,12,4f);
                    // The two ends below the knot of the scarf.
                    for (int side=-1;side<=1;side+=2)
                        body.Add(new SoftPart(side<0 ? "Scarf L" : "Scarf R",SoftKind.Cloth,side*.050f,.478f,.246f,side*.066f,.384f,.258f)
                        {
                            OutZ=1, In=2, Out=34, Side=16, Hertz=2.7f+.2f*side, Damping=.16f, Drag=1, Wide=.046f, Reach=.6f, Ends=1.02f, Front=.250f, Held=.384f, Kick=5
                        });
                    break;
                case "town_hamlet_cat_cookie_baker":
                    Ears(body,.196f,.745f,.030f,.222f,.862f,.038f,.074f,8,4f);
                    body.Add(new SoftPart("Toque",SoftKind.Cloth,0,.838f,.040f,0,1,.050f)
                    {
                        OutZ=1, In=13, Out=13, Side=13, Hertz=2.3f, Damping=.15f, Drag=.6f, Wide=.175f, Reach=.95f, Give=.08f
                    });
                    break;
                case "town_hamlet_cat_grey_apron":
                    Ears(body,.206f,.825f,-.010f,.236f,1,0,.090f,11,3.4f);
                    body.Add(new SoftPart("Apron",SoftKind.Cloth,0,.272f,.165f,0,.134f,.160f)
                    {
                        OutZ=1, In=1.5f, Out=26, Side=5, Hertz=2.3f, Damping=.2f, Drag=1, Wide=.152f, Reach=.6f, Ends=1.06f, Front=.095f, Kick=11
                    });
                    break;
            }
            return body.ToArray();
        }

        static SoftPart[] Pack(CustomerKind whose)
        {
            switch(whose)
            {
                // The bag bounces behind its straps.
                case CustomerKind.School: return new[] { new SoftPart("Bag",SoftKind.Kept,0,.400f,-.125f,0,.330f,-.400f)
                    { OutY=1, In=5, Out=13, Side=6, Hertz=2.9f, Damping=.17f, Drag=.4f, Reach=.32f } };
                // The puff of the cap; its peak stays with the face.
                case CustomerKind.Commuter: return new[] { new SoftPart("Puff",SoftKind.Kept,0,.875f,0,0,1.090f,-.010f)
                    { OutZ=1, In=10, Out=10, Side=10, Hertz=3, Damping=.16f, Drag=.5f, Reach=.95f, Give=.08f } };
                case CustomerKind.Reader: return new[] { new SoftPart("Book",SoftKind.Kept,-.375f,.335f,.030f,-.385f,.050f,.030f)
                    { OutX=-1, In=2, Out=7, Side=7, Hertz=2.8f, Damping=.2f, Drag=.4f, Rigid=true } };
                // The basket swings below its handle.
                case CustomerKind.Foodie: return new[] { new SoftPart("Basket",SoftKind.Kept,-.322f,.440f,.060f,-.335f,.060f,.058f)
                    { OutX=-1, In=3, Out=13, Side=19, Hertz=1.7f, Damping=.18f, Drag=.35f, Rigid=true } };
                // Four quarters of the brim, then the two ends of the ribbon that lie on it.
                default: return new[] {
                    Quarter("Brim L",-1,0), Quarter("Brim R",1,0), Quarter("Brim front",0,1), Quarter("Brim back",0,-1),
                    Ribbon("Ribbon L",-.285f,-.300f,2.8f), Ribbon("Ribbon R",-.160f,-.405f,2.4f) };
            }
        }
        static SoftPart Quarter(string name,int x,int z) =>
            new SoftPart(name,SoftKind.Kept,x*SoftPart.BrimFrom,.848f,z*SoftPart.BrimFrom,x*.5f,.835f,z*.5f)
            { OutY=1, In=10, Out=10, Hertz=3.1f, Damping=.16f, Drag=.7f, Brim=true };
        static SoftPart Ribbon(string name,float tipX,float tipZ,float hertz) =>
            new SoftPart(name,SoftKind.Kept,-.150f,.885f,-.235f,tipX,.846f,tipZ)
            { OutY=1, In=1, Out=32, Side=15, Hertz=hertz, Damping=.14f, Drag=1, Wide=.075f, Reach=.75f, Silk=true };

        static readonly Dictionary<string,SoftPart[]> bodies=new Dictionary<string,SoftPart[]>();
        static readonly SoftPart[][] packs=new SoftPart[Enum.GetValues(typeof(CustomerKind)).Length][];
        // Ears and clothes of a cat, by the name of its model.
        public static SoftPart[] Of(string model)
        {
            if (!bodies.TryGetValue(model,out var body)) bodies.Add(model,body=Make(model));
            return body;
        }
        // The loose parts of what a guest wears or carries.
        public static SoftPart[] Worn(CustomerKind whose) => packs[(int)whose] ?? (packs[(int)whose]=Pack(whose));

        // Red silk among straw, by its colour as the file stores it.
        public static bool IsSilk(float red,float green) => green<red*.22f;

        // Somebody who stands flicks an ear now and then: -1 the left, 1 the right, 0 neither.
        // The same seconds always give the same answer.
        const float Spell=2.7f, FlickFor=.095f;
        public static int Flick(float seconds,int seed)
        {
            int cell=(int)Math.Floor(seconds/Spell);
            uint dice=unchecked((uint)(cell*73856093)^(uint)((seed+11)*19349663));
            dice=unchecked((dice^(dice>>13))*1274126177u);
            dice^=dice>>16;
            if (dice%4==0) return 0;
            float at=seconds-cell*Spell-.35f-(dice>>4)%64/64f*1.7f;
            // Every other time it flicks twice.
            bool now=at>=0 && at<FlickFor || (dice>>11&1)==1 && at>=.21f && at<.21f+FlickFor;
            return !now ? 0 : (dice>>12&1)==0 ? -1 : 1;
        }

        // How an ear is held, in degrees: up and to the front for somebody looking forward to
        // bread, down to the side and back when it takes too long. mood runs from -1 to 1.
        public static float EarOut(float mood,float attention) => (mood<0 ? -26 : -5)*mood-2*Eager(mood,attention);
        public static float EarForward(float mood,float attention) => (mood<0 ? 15 : 7)*mood+5*Eager(mood,attention);
        static float Eager(float mood,float attention) => attention*Math.Min(1,1+mood);
        public const float FlickOut=36, FlickBack=-24;
    }
}
