using System;

namespace CheeseCat
{
    // A small walkable view of the square. Use the whole display to keep the
    // edges on the terrain, but align the three destinations to the safe area.
    public sealed class VillageCamera : ITownLens
    {
        public const float Pitch = 37f, Closest = 3.05f, HomeZ = -.5f;
        // The painted meadow is mirrored beyond the last row of cottages.
        // Leave room above the engine and follow a walker onto the far bank.
        public const float North = -12.25f, South = 10.76f;
        public static readonly float Tilt = (float)Math.Sin(Pitch*Math.PI/180);
        public float X { get; private set; }
        public float Z { get; private set; } = HomeZ;
        public float Zoom { get; private set; } = 1;
        public float Pixels => Zoom * basePixels;
        float basePixels = 1, centreX, centreY, width, height;
        float startSpan, startZoom, anchorX, anchorZ;
        bool held;

        public void Fit(float width, float height, float cx, float cy, float safeWidth, float safeHeight)
        {
            if (width<=0 || height<=0 || safeWidth<=0 || safeHeight<=0) return;
            this.width=width;
            this.height=height;
            centreX=cx;
            centreY=cy;
            basePixels=Math.Min(safeWidth/19.4f,safeHeight/12.55f);
            Clamp();
        }

        public void Home(bool explore)
        {
            Release();
            X=0;
            Z=HomeZ;
            Zoom=explore ? 1.38f : 1;
        }

        static float Limit(float x,float low,float high) => Math.Min(high,Math.Max(low,x));
        static bool Finite(float x) => !float.IsNaN(x) && !float.IsInfinity(x);
        void Clamp()
        {
            // The stream must stay continuous at both sides. On unusually wide
            // screens the field can exceed the painting. Lock that axis at home.
            float across=Math.Max(0,14f-Math.Max(centreX,width-centreX)/Pixels);
            float north=Math.Min(HomeZ,North+centreY/(Pixels*Tilt));
            float south=Math.Max(HomeZ,South-(height-centreY)/(Pixels*Tilt));
            X=Limit(X,-across,across);
            Z=Limit(Z,north,south);
        }

        public void Grab() { held=true; startSpan=0; }
        public void Release() { held=false; startSpan=0; }
        public void Drag(float dx,float dy,float dt)
        {
            if (!held || !Finite(dx) || !Finite(dy)) return;
            X-=dx/Pixels;
            Z-=dy/(Pixels*Tilt);
            Clamp();
        }

        public void PinchStart(float x,float y,float span)
        {
            if (!Finite(x) || !Finite(y) || !Finite(span) || span<=0) { Release(); return; }
            Grab();
            startSpan=span;
            startZoom=Zoom;
            anchorX=X+(x-centreX)/Pixels;
            anchorZ=Z+(y-centreY)/(Pixels*Tilt);
        }

        public void Pinch(float x,float y,float span)
        {
            if (!held || startSpan<=0 || !Finite(span) || !Finite(x) || !Finite(y) || span<=0) return;
            Zoom=Limit(startZoom*span/startSpan,1,Closest);
            X=anchorX-(x-centreX)/Pixels;
            Z=anchorZ-(y-centreY)/(Pixels*Tilt);
            Clamp();
        }

        public void Wheel(float x,float y,float factor)
        {
            PinchStart(x,y,1);
            Pinch(x,y,factor);
            Release();
        }
    }
}
