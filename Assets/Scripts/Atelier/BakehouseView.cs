using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace CheeseCat.Atelier
{
    public sealed partial class BakehouseView : IDisposable
    {
        // Layout coordinates match the artist's glTF file. glTFast mirrors X on import.
        public const float HeightScale = 1.47f;
        // The jam shelf reaches x=-5.072. Reserve both edges inside the usable window.
        const float DisplayWidth = 10.36f;
        public static Vector3 World(float x, float y, float z) => new Vector3(-x, y, z);
        public readonly Transform Root, Baker;
        // The onboarding's first decoration (issue #14): open floor in front of the counter's right
        // corner. Outside the walkable floor, the guest's path and the waiting line, in view of the baker
        // at every station. Hidden until it is placed. It stood beside the door until the line of waiting
        // guests took the floor right of the counter.
        public const float PotX = 3f, PotZ = 1.65f, PotLength = .62f;
        public readonly Transform Pot;
        public readonly BakerPose Pose;
        public readonly Camera Camera;
        readonly Transform[] visitors;
        // Issue #14: the guests waiting behind the one at the counter, one set per look, as many as can
        // be drawn at once (two places and a guest still walking to the counter).
        readonly Transform[,] waiters;
        public const int WaiterCopies = WaitingLine.Places;
        // Set by the counter scene while anyone waits in line. The order bubble then sits a little
        // higher, clear of the guests standing beside the one who ordered.
        public bool Queued { get; set; }
        readonly Dictionary<string, Transform> pastry = new Dictionary<string, Transform>();
        readonly Dictionary<(Texture, bool, string), Material> materials = new Dictionary<(Texture, bool, string), Material>();
        readonly Shader shader;
        Material gardenBase;
        // One sprite material for the bread pictures that stand in for missing 3D models (issue #14).
        Material picture;
        readonly MaterialPropertyBlock lights = new MaterialPropertyBlock();
        readonly List<Renderer> floor = new List<Renderer>();
        static readonly int ClockId = Shader.PropertyToID("_Clock");
        static readonly int BakerId = Shader.PropertyToID("_Baker");
        static readonly int GuestId = Shader.PropertyToID("_Customer");
        static readonly int WorkId = Shader.PropertyToID("_Work");
        static readonly int[] LineId = { Shader.PropertyToID("_Next"), Shader.PropertyToID("_Last") };
        public Transform Visitor { get; private set; }
        public Vector3 WindowPoint(float x, float y, float z) => Camera.WorldToScreenPoint(World(x, y, z));

        // The mantel clock is part of the Hearth mesh. Its face ring spans these layout
        // coordinates (read from the glTF vertices), so HUD can keep clear of it.
        public const float ClockLeft = -.62f, ClockRight = .13f, ClockBottom = 2.45f, ClockTop = 3.15f, ClockZ = -1.52f;

        public Rect ClockRect()
        {
            var a = WindowPoint(ClockLeft, ClockBottom, ClockZ);
            var b = WindowPoint(ClockRight, ClockTop, ClockZ);
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        }

        public BakehouseView(WorkshopArt art, Transform parent, Camera camera, bool overhead = false)
        {
            Root = Anchor("Boulangerie", parent);
            Camera = camera;
            Camera.orthographic = true;
            Camera.allowHDR = false;
            Camera.nearClipPlane = .1f;
            Camera.farClipPlane = 42;
            shader = art.biscuit;
            this.overhead = overhead;
            var props = Place(art.bakingTools, Root);
            foreach (var part in props.GetComponentsInChildren<MeshFilter>())
                pastry.Add(part.name, part.transform);
            props.SetActive(false);
            var shell = Place(art.shop, Root);
            if (overhead) Kitchen(art,shell);
            else Furnish(art.furniture);
            Pot = Prop(art.pot, PotX, 0, PotZ, PotLength, 0);
            Pot.gameObject.SetActive(false);
            Baker = Anchor("Baker", Root);
            var model = Place(art.cheese, Baker);
            model.transform.localScale = Vector3.one * HeightScale;
            Pose = new BakerPose(model, art.clips);
            Baker.position = World(0, .006f, 1.22f);

            visitors = new Transform[art.visitors.Length];
            if (overhead) guestMotion = new VisitorRig[visitors.Length];
            for (int i = 0; i < visitors.Length; i++)
            {
                visitors[i] = Prop(art.visitors[i], 3.37f, 0, .34f, overhead ? 1.17f : 1.42f, -48);
                if (overhead) guestMotion[i] = new VisitorRig(this,visitors[i]);
                visitors[i].gameObject.SetActive(false);
            }
            waiters = new Transform[visitors.Length,overhead ? 0 : WaiterCopies];
            for (int i = 0; i < visitors.Length; i++)
            for (int k = 0; k < waiters.GetLength(1); k++)
            {
                waiters[i,k] = Prop(art.visitors[i], WaitingLine.DoorX, 0, WaitingLine.DoorZ, 1.42f, -48);
                waiters[i,k].name = art.visitors[i].name + " waiting " + k;
                waiters[i,k].gameObject.SetActive(false);
            }
        }

        public Transform Item(string name)
        {
            var item = Object.Instantiate(pastry[name], Root, false);
            item.name = name;
            return item;
        }

        // A bread that can be bought has no 3D model yet (issue #14). Its reviewed picture stands on the
        // tray instead, facing the camera. The picture is the art as drawn; nothing is generated here.
        public Transform Flat(Sprite art, string name)
        {
            var item = Anchor(name, Root);
            var sprite = item.gameObject.AddComponent<SpriteRenderer>();
            sprite.sprite = art;
            sprite.shadowCastingMode = ShadowCastingMode.Off;
            sprite.receiveShadows = false;
            // Unity's own sprite shader is always included in a build. Name it, so a build that had
            // dropped it would show at once in the player check instead of on a device.
            if (picture == null)
            {
                var plain = Shader.Find("Sprites/Default");
                if (plain != null) picture = new Material(plain) { name = "Bread picture" };
            }
            if (picture != null) sprite.sharedMaterial = picture;
            return item;
        }

        static Transform Anchor(string name, Transform parent)
        {
            var anchor = new GameObject(name).transform;
            anchor.SetParent(parent, false);
            return anchor;
        }

        GameObject Place(GameObject asset, Transform parent)
        {
            var instance = Object.Instantiate(asset, parent, false);
            instance.name = asset.name;
            foreach (var part in instance.GetComponentsInChildren<Renderer>(true))
            {
                var skin = part as SkinnedMeshRenderer;
                var mesh = skin ? skin.sharedMesh : part.GetComponent<MeshFilter>().sharedMesh;
                var painted = mesh.HasVertexAttribute(VertexAttribute.Color);
                Texture texture = WorkshopArt.Paint(part.sharedMaterial);
                var type = part.name == "Fire" ? "fire" :
                    part.name == "Floorboards" || part.name == "Saffron" ? "floor" : "clay";
                if (!materials.TryGetValue((texture, painted, type), out var material))
                {
                    material = new Material(shader) { name = type };
                    if (texture != null) material.mainTexture = texture;
                    material.SetFloat("_Painted", painted ? 1 : 0);
                    if (type == "fire") material.EnableKeyword("BAKE_FIRE");
                    else if (type == "floor")
                    {
                        material.EnableKeyword("BAKE_FLOOR");
                        // Let opaque furniture reject covered samples before
                        // shading planks and paw shadows. Keep the lawn last.
                        if (overhead) material.renderQueue=(int)RenderQueue.GeometryLast-1;
                    }
                    if (!texture) material.EnableKeyword("BAKE_PLAIN");
                    materials.Add((texture, painted, type), material);
                }
                part.sharedMaterial = material;
                part.shadowCastingMode = ShadowCastingMode.Off;
                part.receiveShadows = false;
                if (type == "floor") floor.Add(part);
                if (skin) skin.updateWhenOffscreen = true;
            }
            return instance;
        }

        Transform Prop(GameObject source, float x, float y, float z, float length, float yaw)
        {
            var pivot = Anchor(source.name, Root);
            var model = Place(source, pivot);
            var bounds = model.GetComponentInChildren<Renderer>().bounds;
            var pivotPoint = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            model.transform.position += pivot.position - pivotPoint;
            pivot.localScale = Vector3.one * (length / Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z));
            pivot.SetPositionAndRotation(World(x,y,z), Quaternion.Euler(0,-yaw,0));
            return pivot;
        }

        void Furnish(GameObject[] parts)
        {
            Prop(parts[0], 2, .696f, -.105f, .49f, -18);
            Prop(parts[1], 1.813f, .835f, -2.19f, .50f, 0);
            Prop(parts[2], 1.312f, .835f, -2.21f, .504f, 22);
            Prop(parts[3], -4.46f, 0, -.34f, 1.62f, 62);
            Prop(parts[4], -3.775f, 0, -1.108f, .857f, 0);
            Prop(parts[5], -4.38f, 0, 1.048f, 1.05f, 21);
        }

        public void Guest(int which)
        {
            if (Visitor) Visitor.gameObject.SetActive(false);
            Visitor = which < 0 ? null : visitors[which % visitors.Length];
            if (Visitor) Visitor.gameObject.SetActive(true);
        }

        // Guests behind the one at the till of the open shop, places 1 and 2.
        readonly Vector4[] queued = new Vector4[LineId.Length];
        public void InLine(int place, GuestLine.Spot spot, int look, float seconds)
        {
            queued[place-1] = Vector4.zero;
            look %= visitors.Length;
            var guest = visitors[look];
            if (guest == Visitor) return;
            if (guest.gameObject.activeSelf != spot.Shown) guest.gameObject.SetActive(spot.Shown);
            if (!spot.Shown) return;
            guest.SetPositionAndRotation(World(spot.X,.018f,spot.Z),Quaternion.Euler(0,spot.Yaw,0));
            queued[place-1] = new Vector4(guest.position.x,guest.position.z,0,1);
            // Look round now and then, each in their own time.
            // The rhythm belongs to the guest, not to the place, and fades with the walk, so nobody
            // twitches when the line moves up.
            guestMotion[look].Draw(Rhythm(look,seconds),spot.Steps,Glance(look,seconds)*(1-spot.Pace),spot.Pace,0,0);
        }

        public static float Rhythm(int look, float seconds) => seconds+look*1.7f;
        public static float Glance(int look, float seconds) => .35f+.35f*Mathf.Sin(seconds*(.7f+.16f*look)+look*2);

        public int Looks => visitors.Length;
        public Transform Shopper(int look) => visitors[look];
        public Transform Waiter(int look, int copy) => waiters[look % visitors.Length, copy];

        public void Illuminate(float seconds, bool baking)
        {
            // All surfaces share one hearth. Its brightness varies with the frame,
            // not the fragment. Only fire vertices need the time component.
            var glow=.83f+.064f*Mathf.Sin(seconds*6f)+.037f*Mathf.Sin(seconds*9.4f)+(baking ? .26f : 0);
            var work=new Vector4(glow,overhead ? 1 : 0,seconds,0);
            foreach (var material in materials.Values) material.SetVector(WorkId,work);
            var p = Baker.position;
            lights.SetVector(BakerId, new Vector4(p.x, p.z, 0, 1));
            var g = Visitor ? Visitor.position : Vector3.zero;
            lights.SetVector(GuestId, new Vector4(g.x, g.z, 0, Visitor ? 1 : 0));
            for (int i = 0; i < queued.Length; i++) lights.SetVector(LineId[i], queued[i]);
            foreach (var part in floor) part.SetPropertyBlock(lights);
        }

        public void Frame(float opening, Rect safe, float width, float height, float density=1)
        {
            float t = Mathf.SmoothStep(0,1,opening);
            float fit = safe.width / safe.height;
            float field = Mathf.Max(Mathf.Lerp(5.24f,5.38f,t),DisplayWidth/fit);
            // The outermost place in Oven Rush needs the same edge clearance as
            // its order card, even on a 2x screen without a cutout. Reserve room
            // for sway and the two-degree turn before anyone joins the line.
            float reach = WaitingLine.PlaceX[WaitingLine.Places-1] + WaitingLine.Reach + .04f;
            float room = Mathf.Min(safe.center.x,width-safe.center.x)-ShopHud.EdgeGuide(density);
            if (room>0) field = Mathf.Max(field,reach*safe.height/room);
            float compact = Mathf.InverseLerp(5.24f,6.36f,field);
            float pitch = Mathf.Lerp(21+3*compact,26,t);
            float turn = Mathf.Lerp(0,-2,t);
            var focus = World(0,1.21f,Mathf.Lerp(.57f-.67f*compact,.09f,t));
            // Preserve the welcome close-up without cropping the sides of the room.
            Baker.localScale = Vector3.one * Mathf.Lerp(1.52f,1,t);
            var q = Quaternion.Euler(pitch,180+turn,0);
            // Put the optical centre in the usable window, still drawing the walls behind a cutout.
            var delta = new Vector3(width*.5f-safe.center.x,height*.5f-safe.center.y,0);
            focus += q * delta * (field / safe.height);
            Camera.orthographicSize = field * .5f * height / safe.height;
            Camera.transform.SetPositionAndRotation(focus + q * Vector3.back * 16, q);
        }

        public void Dispose()
        {
            ReleaseVillage();
            foreach (var material in materials.Values) Release(material);
            if (picture) Release(picture);
            if (gardenBase) Release(gardenBase);
            if (paperGhost) Release(paperGhost);
            if (sunlight) { sunlight.Release(); Release(sunlight); }
            foreach (var m in fitted) Release(m);
            if (Root) Release(Root.gameObject);
        }

        static void Release(Object item)
        {
            if (Application.isPlaying) Object.Destroy(item);
            else Object.DestroyImmediate(item);
        }
    }
}
