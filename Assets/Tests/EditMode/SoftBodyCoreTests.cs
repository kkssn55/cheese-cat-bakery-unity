using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace CheeseCat.Tests
{
    public class SoftBodyCoreTests
    {
        static readonly string[] Cats =
        {
            "town_hamlet_cat_black", "town_hamlet_cat_calico_plump", "town_hamlet_cat_calico_glasses",
            "town_hamlet_cat_orange_scarf", "town_hamlet_cat_white", "town_hamlet_cat_cookie_baker", "town_hamlet_cat_grey_apron"
        };
        static IEnumerable<SoftPart> Every() => Cats.SelectMany(SoftBody.Of)
            .Concat(((CustomerKind[])Enum.GetValues(typeof(CustomerKind))).SelectMany(SoftBody.Worn));

        // Where the tip is after the body has gone from 0 along the given path.
        static List<float> Trace(Func<float,float> body,float seconds,int rate,float hertz=3.6f,float damping=.17f,float drag=.7f)
        {
            var tip=new SoftTip();
            tip.Rest(body(0),0,0);
            var path=new List<float>();
            for (int i=1;i<=seconds*rate;i++)
            {
                tip.Follow(body(i/(float)rate),0,0,1f/rate,hertz,damping,drag);
                path.Add(tip.X);
            }
            return path;
        }
        static float Walk(float t) => t<.4f ? t*2 : .8f;

        [Test]
        public void ATipLeavesLatePassesItsPlaceAndSettles()
        {
            var tip=Trace(Walk,2.4f,60);
            // It leaves after the body, and stays behind it on average for as long as the body walks.
            for (int i=0;i<6;i++) Assert.That(tip[i],Is.LessThan(Walk((i+1)/60f)),"frame "+i);
            Assert.That(Enumerable.Range(0,24).Average(i => Walk((i+1)/60f)-tip[i]),Is.GreaterThan(.005f));
            // The body stops at .8. The tip passes it, comes back past it and ends there.
            float past=tip.Skip(24).Max();
            int far=tip.IndexOf(past);
            Assert.That(past,Is.InRange(.82f,.95f));
            Assert.That(tip.Skip(far).Min(),Is.LessThan(.798f));
            Assert.That(tip.Skip(24+72).Select(x => Math.Abs(x-.8f)).Max(),Is.LessThan(.004f),"1.2 seconds later it is quiet");
        }

        [Test]
        public void EveryFrameRateSwingsAlike()
        {
            var fast=Trace(Walk,1.5f,120);
            foreach (int rate in new[] { 20, 30, 60 })
            {
                var slow=Trace(Walk,1.5f,rate);
                for (int i=0;i<slow.Count;i++) Assert.That(slow[i],Is.EqualTo(fast[(i+1)*120/rate-1]).Within(.0005f),rate+" at "+i);
            }
        }

        [Test]
        public void APauseALeapAndTimeRunningBackStartAtRest()
        {
            var tip=new SoftTip();
            tip.Follow(1,2,3,.016f,3,.2f,.8f);
            Assert.That((tip.X,tip.Y,tip.Z),Is.EqualTo((1f,2f,3f)),"the first call");
            tip.Follow(1.1f,2,3,.016f,3,.2f,.8f);
            Assert.That(tip.X,Is.LessThan(1.1f));
            tip.Follow(1.2f,2,3,SoftTip.Pause+.01f,3,.2f,.8f);
            Assert.That(tip.X,Is.EqualTo(1.2f),"after a pause");
            tip.Follow(1.3f,2,3,.016f,3,.2f,.8f);
            tip.Follow(1.4f,2,3,-.5f,3,.2f,.8f);
            Assert.That(tip.X,Is.EqualTo(1.4f),"after the clock was set back");
            tip.Follow(4.4f,2,3,.016f,3,.2f,.8f);
            Assert.That(tip.X,Is.EqualTo(4.4f),"somebody else at the door");
            tip.Follow(4.5f,2,3,.016f,3,.2f,.8f);
            float still=tip.X;
            tip.Follow(4.5f,2,3,0,3,.2f,.8f);
            Assert.That(tip.X,Is.EqualTo(still),"no time, no motion");
        }

        [Test]
        public void ALeanNeverPassesItsStopOnEitherSide()
        {
            Assert.That(SoftBody.Lean(0,4,20),Is.EqualTo(0));
            Assert.That(SoftBody.Lean(2,4,20),Is.EqualTo(2).Within(.02f));
            Assert.That(SoftBody.Lean(500,4,20),Is.EqualTo(20).Within(.001f));
            Assert.That(SoftBody.Lean(-500,4,20),Is.EqualTo(-4).Within(.001f));
            Assert.That(SoftBody.Lean(-9,0,20),Is.EqualTo(0),"nothing leans where there is no room");
            float before=float.NegativeInfinity;
            for (float d=-90;d<=90;d+=.5f)
            {
                float lean=SoftBody.Lean(d,4,20);
                Assert.That(lean,Is.GreaterThanOrEqualTo(before));
                before=lean;
            }
        }

        [Test]
        public void EveryCatHasTwoEarsAndEveryGuestSomethingThatHangs()
        {
            foreach (string cat in Cats)
            {
                var ears=SoftBody.Of(cat).Where(p => p.Kind==SoftKind.Ear).ToArray();
                Assert.That(ears.Select(e => e.Name),Is.EquivalentTo(new[] { "Ear L", "Ear R" }),cat);
                Assert.That(ears[0].TipX,Is.EqualTo(-ears[1].TipX),cat);
            }
            Assert.That(SoftBody.Of("a model nobody measured"),Is.Empty);
            foreach (CustomerKind kind in Enum.GetValues(typeof(CustomerKind)))
                Assert.That(SoftBody.Worn(kind),Is.Not.Empty,kind.ToString());
            Assert.That(SoftBody.Of("town_hamlet_cat_orange_scarf").Count(p => p.Kind==SoftKind.Cloth),Is.EqualTo(2));
            Assert.That(SoftBody.Of("town_hamlet_cat_grey_apron").Count(p => p.Kind==SoftKind.Cloth),Is.EqualTo(1));
        }

        [Test]
        public void ThePartsAreSoftAndStayOutOfTheBody()
        {
            foreach (var p in Every())
            {
                Assert.That(p.Length,Is.InRange(.05f,.4f),p.Name);
                Assert.That(p.Hertz,Is.InRange(1.4f,5),p.Name);
                Assert.That(p.Damping,Is.InRange(.1f,.3f),p.Name+" must swing past and still settle");
                Assert.That(p.Drag,Is.InRange(0,1),p.Name);
                Assert.That(p.Out,Is.InRange(5,35),p.Name);
                Assert.That(p.In,Is.InRange(.5f,p.Out),p.Name);
                Assert.That(p.Side,Is.InRange(0,20),p.Name);
                Assert.That(p.Give,Is.InRange(0,.15f),p.Name);
                // The tip goes along, the hinge stays with the body.
                Assert.That(p.Pull(p.TipX,p.TipY,p.TipZ,true),Is.GreaterThan(p.Brim ? .9f : .95f),p.Name);
                if (!p.Rigid) Assert.That(p.Pull(p.X,p.Y,p.Z,true),Is.LessThan(.01f),p.Name);
            }
        }

        [Test]
        public void ThePullStartsAndEndsWithoutAStep()
        {
            foreach (var p in Every().Where(p => !p.Rigid))
            {
                float dx=(p.TipX-p.X)/40, dy=(p.TipY-p.Y)/40, dz=(p.TipZ-p.Z)/40, before=0;
                for (int i=-20;i<=80;i++)
                {
                    float pull=p.Pull(p.X+dx*i,p.Y+dy*i,p.Z+dz*i,true);
                    Assert.That(pull,Is.InRange(0,1.0001f));
                    if (i>-20) Assert.That(Math.Abs(pull-before),Is.LessThan(.25f),$"{p.Name} at {i/40f}");
                    before=pull;
                }
            }
        }

        [Test]
        public void TheFaceTheBellyAndTheFeetStayWithTheBody()
        {
            foreach (string cat in Cats)
                foreach (var p in SoftBody.Of(cat))
                    foreach (var (x,y,z) in new[] { (0f,.93f-(cat.EndsWith("baker") ? .2f : 0),0f), (0f,.60f,.30f), (0f,.30f,0f), (-.07f,.04f,.10f), (.07f,.04f,.10f), (0f,.2f,-.3f) })
                        Assert.That(p.Pull(x,y,z),Is.LessThan(.02f),$"{cat} {p.Name} pulls {x} {y} {z}");
            // The ends of the scarf lie on the belly and leave it alone.
            foreach (var p in SoftBody.Of("town_hamlet_cat_orange_scarf"))
                foreach (var (x,y,z) in new[] { (.066f,.327f,.259f), (-.056f,.327f,.259f), (0f,.35f,.263f) })
                    Assert.That(p.Pull(x,y,z),Is.LessThan(.02f),p.Name);
        }

        [Test]
        public void TheQuartersOfABrimAddUpToTheWholeBrim()
        {
            var brim=SoftBody.Worn(CustomerKind.Neighbour).Where(p => p.Brim).ToArray();
            Assert.That(brim.Length,Is.EqualTo(4));
            for (int a=0;a<360;a+=5)
            {
                float x=(float)Math.Sin(a*Math.PI/180), z=(float)Math.Cos(a*Math.PI/180);
                Assert.That(brim.Sum(p => p.Pull(x*.5f,.84f,z*.5f)),Is.EqualTo(1).Within(.001f),a+" degrees");
                Assert.That(brim.Sum(p => p.Pull(x*.26f,.86f,z*.26f)),Is.EqualTo(0),a+" degrees at the crown");
            }
            foreach (var ribbon in SoftBody.Worn(CustomerKind.Neighbour).Where(p => p.Silk))
            {
                Assert.That(ribbon.Pull(ribbon.TipX,ribbon.TipY,ribbon.TipZ,false),Is.EqualTo(0),"straw under the ribbon");
                Assert.That(ribbon.Pull(ribbon.TipX,ribbon.TipY,ribbon.TipZ,true),Is.GreaterThan(.95f));
            }
            Assert.That(SoftBody.IsSilk(.6f,.08f) && !SoftBody.IsSilk(.8f,.45f));
        }

        [Test]
        public void SomebodyWhoStandsFlicksOneEarNowAndThen()
        {
            for (int who=0;who<7;who++)
            {
                int left=0, right=0, frames=60*120, longest=0, run=0;
                for (int i=0;i<frames;i++)
                {
                    int flick=SoftBody.Flick(i/60f,who);
                    Assert.That(flick,Is.InRange(-1,1));
                    Assert.That(SoftBody.Flick(i/60f,who),Is.EqualTo(flick));
                    if (flick<0) left++;
                    if (flick>0) right++;
                    run=flick==0 ? 0 : run+1;
                    longest=Math.Max(longest,run);
                }
                Assert.That(left,Is.GreaterThan(20),"left ear of "+who);
                Assert.That(right,Is.GreaterThan(20),"right ear of "+who);
                Assert.That(left+right,Is.LessThan(frames/12),"a twitch, not a tremble");
                Assert.That(longest,Is.LessThanOrEqualTo(6),"a tenth of a second");
            }
            Assert.That(Enumerable.Range(0,600).Any(i => SoftBody.Flick(i/10f,1)!=SoftBody.Flick(i/10f,2)),"not all at once");
        }

        [Test]
        public void EarsShowHowItWent()
        {
            // Sad ears fall outwards and back, glad ones stand up to the front.
            Assert.That(SoftBody.EarOut(-1,0),Is.GreaterThan(20));
            Assert.That(SoftBody.EarForward(-1,0),Is.LessThan(-10));
            Assert.That(SoftBody.EarOut(1,1),Is.LessThan(0));
            Assert.That(SoftBody.EarForward(1,1),Is.GreaterThan(5));
            Assert.That(SoftBody.EarOut(0,0),Is.EqualTo(0));
            Assert.That(SoftBody.EarForward(0,0),Is.EqualTo(0));
            for (float m=-.99f;m<1;m+=.01f)
                Assert.That(Math.Abs(SoftBody.EarOut(m,.5f)-SoftBody.EarOut(m-.01f,.5f)),Is.LessThan(.5f),"no jump in the mood");
        }
    }
}
