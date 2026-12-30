using UnityEngine;

namespace CheeseCat.Atelier
{
    public sealed partial class WorkshopEntry
    {
        Vector2 previousPoint;
        bool beganOnGuest, beganWithTray;
        WorkPlace pressedBin;
        (int day,int guest,BuyerStep step,bool ready,int deal) heldOrder;

        bool GuestAt(Vector2 pixel)
        {
            if (!bakery.Visitor || owner.Store.Wanted==Bread.None) return false;
            var guest=(Vector2)lens.WorldToScreenPoint(bakery.Visitor.position+Vector3.up*.45f);
            float reach=Mathf.Max(hud.FingerRadius,.094f*Safe.height);
            float distance=(guest-pixel).sqrMagnitude;
            if (distance>reach*reach) return false;
            if (!owner.Store.Continuous) return true;
            // The visitor stands a paw away from the tray. Prefer a tap
            // on the loaves to the edge of the visitor's touch area.
            Vector2 shelf=lens.WorldToScreenPoint(BakehouseView.Centre(WorkPlace.Display));
            return distance<(shelf-pixel).sqrMagnitude;
        }
        bool panning,catTouched,stroked,multi,ignorePinch,canPan;
        int grabbedSeat=-1;
        float nextPurr;
        ShopCamera CameraPlan => bakery.Framing;

        void TakeHold(Vector2 pixel)
        {
            if (hud.Blocked || !owner.Store.Continuous) return;
            previousPoint=pixel;
            beganOnGuest=GuestAt(pixel);
            heldOrder=hud.Counter;
            CameraPlan.Grab();
            TouchFeedback();
            hud.TouchMark(pixel);
            if (hud.Arranging)
            {
                grabbedSeat=BayAt(pixel);
                if (owner.Store.TableAt(grabbedSeat)<0) grabbedSeat=-1;
                return;
            }
            Vector2 centre=lens.WorldToScreenPoint(bakery.Baker.position+Vector3.up*.59f);
            var stop=CounterAt(pixel);
            pressedBin=ShopRun.Pantry(stop) ? stop : WorkPlace.Floor;
            beganWithTray=!beganOnGuest && stop==WorkPlace.Display && owner.Store.Step==BakeStep.OnTray;
            float radius=Mathf.Max(hud.FingerRadius,CameraPlan.Pixels*.47f);
            catTouched=(centre-pixel).sqrMagnitude<=radius*radius;
            if (catTouched && stop!=WorkPlace.Floor)
            {
                Vector2 station=lens.WorldToScreenPoint(BakehouseView.Centre(stop));
                catTouched=(pixel-centre).sqrMagnitude<(pixel-station).sqrMagnitude;
            }
            // Dragging away from a work station still directs the cook.
            canPan=stop==WorkPlace.Floor && CameraPlan.Enlarged && !catTouched;
        }

        int BayAt(Vector2 pixel)
        {
            int match=-1;
            float best=Mathf.Max(hud.FingerRadius,.78f*CameraPlan.Pixels);
            for (int i=0;i<4;i++)
            {
                float near=Vector2.Distance(pixel,bakery.SeatPoint(i));
                if (near<=best) { best=near; match=i; }
            }
            return match;
        }

        void Pet(bool held)
        {
            if (shopTime>=nextPurr)
            {
                Tone(held ? Foley.Purring : Foley.Meow);
                nextPurr=shopTime+(held ? 2.2f : .68f);
            }
            floor.Stroke(held);
            stroked=true;
        }

        bool RoomGesture(Vector2 pixel,bool drag,bool release)
        {
            if (hud.Blocked || !owner.Store.Continuous) return false;
            if (hud.Arranging)
            {
                if (grabbedSeat>=0 && drag)
                {
                    int to=BayAt(pixel);
                    bool fits=to>=0 && to!=grabbedSeat;
                    bakery.LiftTable(owner.Store.TableAt(grabbedSeat),pixel);
                    hud.SeatTarget(bakery,to,fits,pixel);
                    if (release && fits)
                    {
                        int id=owner.Store.TableAt(grabbedSeat);
                        if (owner.Store.Arrange(grabbedSeat,to))
                        {
                            bakery.LandTable(id);
                            Tone(Foley.Plate);
                            StoreShop();
                        }
                    }
                }
                return true;
            }
            if (stroked) return true;
            if (!drag && catTouched)
            {
                if (bakeryInput.Held || release) Pet(bakeryInput.Held);
                return true;
            }
            // The customer can be closer than a thumb to the display. A tap
            // on the display belongs to this tray, even if the finger slides
            // across their shared edge. If the worker already put it down,
            // consume the release without opening the guest or selling twice.
            if (release && !drag && beganWithTray)
            {
                if (owner.Store.Step==BakeStep.OnTray &&
                    (CounterAt(pixel)==WorkPlace.Display || GuestAt(pixel))) hud.Order(WorkPlace.Display);
                return true;
            }
            if (release && !drag && (beganOnGuest || GuestAt(pixel)) &&
                (!beganOnGuest || heldOrder!=hud.Counter || !GuestAt(pixel))) return true;
            if (drag && canPan)
            {
                Vector2 delta=pixel-previousPoint;
                previousPoint=pixel;
                if (!release || delta.sqrMagnitude>0)
                    CameraPlan.Drag(delta.x,-delta.y,Mathf.Max(Time.unscaledDeltaTime,1f/240));
                panning=true;
            }
            return panning;
        }

        void LetGoOfRoom()
        {
            if (grabbedSeat>=0)
            {
                bakery.LiftTable(-1,default);
                hud.HideTarget();
            }
            CameraPlan.Release();
            grabbedSeat=-1;
            pressedBin=WorkPlace.Floor;
            beganWithTray=false;
            panning=catTouched=stroked=canPan=false;
        }

        // A remaining finger is never the start of a second command. A two-finger
        // gesture that began over the HUD cannot reach through to the camera.
        internal bool ZoomRoom(int count,Vector2 a,Vector2 b,bool cancelled)
        {
            if (count<2 && !multi) return false;
            hud.Pinching(count>0);
            bakeryInput.Release();
            if (count==0)
            {
                multi=ignorePinch=false;
                CameraPlan.Release();
                return true;
            }
            if (count!=2 || hud.Arranging || cancelled || !Safe.Contains(a) || !Safe.Contains(b) || HitsHud(a) || HitsHud(b))
            {
                multi=ignorePinch=true;
                CameraPlan.Release();
                return true;
            }
            if (ignorePinch) return true;
            var middle=(a+b)*.5f;
            float span=Vector2.Distance(a,b);
            if (!multi) CameraPlan.PinchStart(middle.x,Screen.height-middle.y,span);
            else CameraPlan.Pinch(middle.x,Screen.height-middle.y,span);
            multi=true;
            return true;
        }

        bool AdjustView()
        {
            if (!owner.Store.Continuous) return false;
            int n=Input.touchCount;
            if (n>=2)
            {
                var a=Input.GetTouch(0);
                var b=Input.GetTouch(1);
                return ZoomRoom(n,a.position,b.position,a.phase==TouchPhase.Canceled || b.phase==TouchPhase.Canceled);
            }
            if (multi) return ZoomRoom(n,default,default,false);
            float clicks=Input.mouseScrollDelta.y;
            Vector2 point=Input.mousePosition;
            if (clicks!=0 && !hud.Arranging && n==0 && Safe.Contains(point) && !HitsHud(point))
            {
                bakeryInput.Release();
                CameraPlan.Wheel(point.x,Screen.height-point.y,Mathf.Pow(1.1f,clicks));
                return true;
            }
            return false;
        }

        void FollowInvestment(FitOut item)
        {
            Vector3 focus;
            switch (item)
            {
                case FitOut.Tables: focus=BakehouseView.Seat(2); break;
                case FitOut.Floor: focus=BakehouseView.World(BakehouseView.WingX(owner.Store.FloorLevel-1),0,-1.6f); break;
                case FitOut.Branch: case FitOut.SideOven: focus=BakehouseView.World(BakehouseView.WingX(0),.9f,-1.8f); break;
                case FitOut.Staff: focus=BakehouseView.World(owner.Store.Staff==1 ? 2.96f : 1.1f,.6f,-.38f); break;
                default: focus=BakehouseView.Centre(item==FitOut.Showcase ? WorkPlace.Display :
                    item==FitOut.Mixer ? WorkPlace.Board : WorkPlace.Oven); break;
            }
            var centre=bakery.KitchenCentre;
            var delta=Quaternion.Inverse(lens.transform.rotation)*(focus-centre);
            CameraPlan.Focus(delta.x,-delta.y);
        }
    }
}
