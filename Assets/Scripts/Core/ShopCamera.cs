using System;

namespace CheeseCat
{
    // Camera translation in the projected plane of the cutaway (+right, +down).
    // A fingertip, its anchor and the lens centre are all in the same pixel frame.
    public sealed class ShopCamera : ITownLens
    {
        public const float MinZoom=.8f, MaxZoom=1.6f, FocusSeconds=.6f;
        public float Zoom { get; private set; }=1;
        public float X { get; private set; }
        public float Y { get; private set; }
        public float Pixels => zoomUnit*Zoom;
        public bool Enlarged => width>0 || Zoom>1.005f;
        public bool Focusing => focusTime>=0;
        float width,zoomUnit=1,centreX,centreY;
        float anchorX,anchorY,span,initial,dx,dy;
        bool held;
        float focusTime=-1,startX,startY,startZoom,targetX,targetY,targetZoom;
        float XStop => width*.47f+6.2f*Math.Max(0,1-1/Zoom);
        float YStop => .18f+4.7f*Math.Max(0,1-1/Zoom);
        const float Margin=.55f;
        static float Between(float value,float min,float max) => Math.Max(min,Math.Min(max,value));
        static bool Valid(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
        static float Bound(float v,float edge) => Between(v,-edge,edge);
        static float Blend(float v,float to,float t) => v+(to-v)*t;

        public void Fit(float pixels,float centreX,float centreY,float addedWidth)
        {
            if (pixels<=0 || !Valid(pixels) || !Valid(centreX) || !Valid(centreY) || !Valid(addedWidth)) return;
            zoomUnit=pixels;
            width=Math.Max(0,addedWidth);
            this.centreX=centreX;
            this.centreY=centreY;
        }

        public void Home()
        {
            Zoom=1;
            X=Y=span=dx=dy=0;
            focusTime=-1;
            held=false;
        }

        public void Grab()
        {
            focusTime=-1;
            span=dx=dy=0;
            held=true;
        }

        public void Drag(float x,float y,float dt)
        {
            if (!held || !Enlarged || !Valid(x) || !Valid(y)) return;
            float vx=-x/Pixels,vy=-y/Pixels;
            if (Math.Abs(X)>XStop && vx*X>0) vx*=.28f;
            if (Math.Abs(Y)>YStop && vy*Y>0) vy*=.28f;
            X=Bound(X+vx,XStop+Margin);
            Y=Bound(Y+vy,YStop+Margin);
            if (!Valid(dt) || dt<=0) return;
            float w=1-(float)Math.Exp(-22*dt);
            dx=Blend(dx,Bound(vx/dt,9),w);
            dy=Blend(dy,Bound(vy/dt,9),w);
        }

        public void Release()
        {
            held=false;
            span=0;
        }

        public void PinchStart(float x,float y,float distance)
        {
            if (distance<=0 || !Valid(distance) || !Valid(x) || !Valid(y)) return;
            Grab();
            span=distance;
            initial=Zoom;
            anchorX=X+(x-centreX)/Pixels;
            anchorY=Y+(y-centreY)/Pixels;
        }

        public void Pinch(float x,float y,float distance)
        {
            if (!held || span==0 || distance<=0 || !Valid(distance) || !Valid(x) || !Valid(y)) return;
            Zoom=Between(initial*distance/span,MinZoom,MaxZoom);
            X=Bound(anchorX-(x-centreX)/Pixels,XStop+Margin);
            Y=Bound(anchorY-(y-centreY)/Pixels,YStop+Margin);
        }

        public void Wheel(float x,float y,float factor)
        {
            PinchStart(x,y,1);
            Pinch(x,y,factor);
            Release();
        }

        public void Focus(float x,float y)
        {
            if (!Valid(x) || !Valid(y)) return;
            Release();
            focusTime=dx=dy=0;
            startX=X; startY=Y; startZoom=Zoom;
            targetZoom=Math.Max(Zoom,1.23f);
            targetX=Bound(x*.53f,width*.50f+1.63f);
            targetY=Bound(y*.62f,1.81f);
        }

        public void Tick(float dt)
        {
            if (held || dt<=0 || !Valid(dt)) return;
            if (Focusing)
            {
                focusTime+=dt;
                float t=Between(focusTime/FocusSeconds,0,1);
                t=t<.5f ? 2*t : 2*(1-t);
                t=t*t*(3-2*t);
                X=Blend(startX,targetX,t);
                Y=Blend(startY,targetY,t);
                Zoom=Blend(startZoom,targetZoom,t);
                if (focusTime>=FocusSeconds) focusTime=-1;
                return;
            }
            if (dx==0 && dy==0 && Math.Abs(X)<=XStop && Math.Abs(Y)<=YStop) return;
            // Decay inertia, then absorb any excess past the elastic edge.
            float decay=(float)Math.Exp(-7.5f*dt);
            float spring=1-(float)Math.Exp(-15*dt);
            float Move(float pos,float end,ref float velocity)
            {
                pos=Bound(pos+velocity*(1-decay)/7.5f,end+Margin);
                velocity*=decay;
                if (Math.Abs(pos)>end && pos*velocity>0 || Math.Abs(velocity)<.01f) velocity=0;
                float limit=Bound(pos,end);
                return Math.Abs(pos-limit)<.001f ? limit : Blend(pos,limit,spring);
            }
            X=Move(X,XStop,ref dx);
            Y=Move(Y,YStop,ref dy);
        }
    }
}
