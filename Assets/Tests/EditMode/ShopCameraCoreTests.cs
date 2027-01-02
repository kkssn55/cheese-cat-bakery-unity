using NUnit.Framework;
using System;

namespace CheeseCat.Tests
{
    public sealed class ShopCameraCoreTests
    {
        static ShopCamera Camera(float width=4.2f)
        {
            var c=new ShopCamera();
            c.Fit(52,320,167,width);
            return c;
        }

        [Test]
        public void CounterDoesNotWanderBeforeExpansion()
        {
            var c=Camera(0);
            c.Grab();
            c.Drag(45,-45,.035f);
            c.Release();
            c.Tick(.4f);
            Assert.That(!c.Enlarged && c.X==0 && c.Y==0);
            c.Wheel(320,167,1.1f);
            Assert.That(c.Enlarged);
        }

        [Test]
        public void FixedGestureAnchorAndLimits()
        {
            var c=Camera();
            c.PinchStart(415,194,80);
            c.Pinch(415,194,120);
            Assert.That(c.Zoom,Is.EqualTo(1.5f));
            Assert.That(c.X+95/c.Pixels,Is.EqualTo(95/52f).Within(.0001f));
            Assert.That(c.Y+27/c.Pixels,Is.EqualTo(27/52f).Within(.0001f));
            c.Pinch(415,194,800);
            Assert.That(c.Zoom,Is.EqualTo(1.6f));
            c.Pinch(410,191,15);
            Assert.That(c.Zoom,Is.EqualTo(.8f));
            c.Release();
            c.Pinch(410,191,120);
            Assert.That(c.Zoom,Is.EqualTo(.8f));
            c.Wheel(320,167,999);
            Assert.That(c.Zoom,Is.EqualTo(1.6f));
        }

        [TestCase(30)]
        [TestCase(60)]
        [TestCase(120)]
        public void CoastsAndSettles(int fps)
        {
            var c=Camera();
            c.Grab();
            c.Drag(-5,0,.025f);
            float old=c.X;
            c.Release();
            c.Tick(1f/fps);
            Assert.That(c.X>old);
            c.Grab();
            c.Drag(5000,-9000,.03f);
            Assert.That(c.X< -2 && c.X> -3 && c.Y>.2f && c.Y<1);
            c.Release();
            for (int i=0;i<fps;i++) c.Tick(1f/fps);
            Assert.That(c.X,Is.EqualTo(-4.2f*.47f).Within(.001f));
            Assert.That(c.Y,Is.EqualTo(.18f).Within(.001f));
        }

        [Test]
        public void ExpansionIsTheOnlyForcedMoveAndTouchCanInterruptIt()
        {
            var c=Camera();
            c.Wheel(301,157,1.4f);
            float x=c.X,y=c.Y;
            c.Focus(-4,2);
            c.Tick(.3f);
            Assert.That(c.X<x && c.Y>y && c.Focusing);
            c.Tick(.3f);
            Assert.That(!c.Focusing && c.X==x && c.Y==y && c.Zoom==1.4f);
            c.Focus(5,0);
            c.Tick(.14f);
            float observed=c.X;
            c.Grab();
            c.Tick(1);
            Assert.That(!c.Focusing && c.X==observed);
            c.Home();
            Assert.That(c.Zoom==1 && c.X==0 && c.Y==0);
        }

        [Test]
        public void IgnoreInvalidSamples()
        {
            var c=Camera();
            c.PinchStart(200,200,0);
            c.Pinch(300,200,70);
            c.Fit(0,0,0,float.NaN);
            c.Wheel(0,float.PositiveInfinity,99);
            c.Focus(float.NaN,0);
            c.Drag(float.NaN,0,.1f);
            c.Tick(float.NaN);
            Assert.That(!c.Focusing && c.X==0 && c.Y==0 && c.Zoom==1 && c.Pixels==52);
        }
    }
}
