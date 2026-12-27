using UnityEngine;

namespace CheeseCat.Atelier
{
    // The town as the plan describes it: the ground, one object per piece, and the camera that the
    // Core camera steers. The scene is the web town mirrored in x, as the model importer mirrors x.
    public sealed class TownStage
    {
        public readonly Transform Root;
        public readonly Camera Camera;
        public readonly Transform Ground;
        readonly Material[] materials = new Material[TownPlan.ModelCount];
        readonly MeshFilter[] shapes = new MeshFilter[TownPlan.PieceCount];
        readonly int[] levels = new int[TownPlan.PieceCount];
        readonly TownArt art;
        readonly TownShade shade;
        float detailed = -1;
        bool full;
        const float Distance = 150;
        static readonly int IsleId = Shader.PropertyToID("_TownIsle");
        static readonly int AxesId = Shader.PropertyToID("_TownAxes");
        static readonly int FogId = Shader.PropertyToID("_TownFog");
        static readonly int GroundId = Shader.PropertyToID("_TownGround");
        static readonly int NightId = Shader.PropertyToID("_TownNight");
        static readonly int ClayId = Shader.PropertyToID("_Clay");
        static readonly int FlatId = Shader.PropertyToID("_Ground");
        static readonly int CullId = Shader.PropertyToID("_Cull");

        public int Pieces { get; }
        // Triangles of the full meshes.
        public int Triangles { get; }
        // Triangles of the meshes in use, and how many pieces use a lighter one (checklist 4-8).
        public int Shown { get; private set; }
        public int Lightened { get; private set; }
        public int ShadowCasters { get; }
        // Full meshes whatever the screen: what the lighter ones are measured against.
        public bool Full
        {
            get => full;
            set
            {
                if (full == value) return;
                full = value;
                detailed = -1;
            }
        }
        public float Night { get; private set; }
        public static Color FogDay => Tone(TownPlan.FogDay);
        public static Color FogNight => Tone(TownPlan.FogNight);

        // Web ground point to the scene.
        public static Vector3 Scene(float x, float y, float z) => new Vector3(-x, y, z);
        static Color Tone(float[] c) => new Color(c[0], c[1], c[2], 1);
        // The lens looks down from the south-east, as the web camera does.
        public static Quaternion Aim => Quaternion.Euler(TownPlan.ViewPitch, 180 - TownPlan.ViewYaw, 0);

        static Vector2 Axis(float a, float b)
        {
            TownMap.FromView(a, b, out float dx, out float dz);
            return new Vector2(-dx, dz);
        }

        public TownStage(TownArt art, Transform parent, Camera camera)
        {
            art.Require();
            this.art = art;
            Camera = camera;
            Root = new GameObject("Town").transform;
            Root.SetParent(parent, false);

            Vector2 right = Axis(1, 0), depth = Axis(0, 1);
            Shader.SetGlobalVector(IsleId, new Vector4(-TownPlan.IsleX, TownPlan.IsleZ, 1 / TownPlan.IsleA, 1 / TownPlan.IsleB));
            Shader.SetGlobalVector(AxesId, new Vector4(right.x, right.y, depth.x, depth.y));
            Shader.SetGlobalVector(GroundId, new Vector4(TownPlan.GroundTile, TownPlan.GroundSoft, 0, 0));
            Shader.SetGlobalVector(NightId, new Vector4(TownPlan.NightTint[0], TownPlan.NightTint[1], TownPlan.NightTint[2], 1));
            SetNight(0);

            // The approved hill, laid flat: wide enough to run under the fog, low enough to stand on.
            var ground = new Material(art.paint) { name = "Town ground", mainTexture = art.paints[TownPlan.GroundModel] };
            ground.SetFloat(FlatId, 1);
            ground.SetTexture("_Lanes",art.lanes);
            ground.SetTexture("_Paper",art.paper);
            Ground = Put("Ground", TownPlan.GroundModel, ground);
            Ground.SetPositionAndRotation(Scene(TownPlan.IsleX, TownPlan.GroundY, TownPlan.IsleZ),
                Quaternion.LookRotation(new Vector3(depth.x, 0, depth.y), Vector3.up));
            Ground.localScale = new Vector3(TownPlan.GroundScaleA, TownPlan.GroundScaleY, TownPlan.GroundScaleB);
            groundPaint = ground;

            int triangles = TownPlan.Model(TownPlan.GroundModel).Triangles;
            for (int i = 0; i < TownPlan.PieceCount; i++)
            {
                var piece = TownPlan.Piece(i);
                var model = TownPlan.Model(piece.Model);
                var item = Put(model.Name, piece.Model, Paint(piece.Model));
                item.SetPositionAndRotation(new Vector3(piece.SceneX, piece.Y, piece.Z),
                    Quaternion.Euler(piece.SceneTiltDegrees, piece.SceneYawDegrees, 0));
                item.localScale = new Vector3(piece.ScaleX, piece.ScaleY, piece.ScaleZ);
                shapes[i] = item.GetComponent<MeshFilter>();
                triangles += model.Triangles;
            }
            Pieces = TownPlan.PieceCount;
            Triangles = Shown = triangles;
            // The three large hills extend well below the meadow. Projecting
            // their buried halves paints a dark ring around the island rim.
            var terrain = art.meshes[TownPlan.GroundModel];
            var casters = System.Array.FindAll(shapes, shape => shape.sharedMesh != terrain);
            ShadowCasters = casters.Length;
            shade = new TownShade(art.shade,ground,casters,TownPlan.IsleZ,122);

            camera.orthographic = true;
            camera.nearClipPlane = 1;
            camera.farClipPlane = Distance * 2;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.allowHDR = false;
        }

        readonly Material groundPaint;

        Material Paint(int index)
        {
            if (materials[index]) return materials[index];
            var model = TownPlan.Model(index);
            var material = new Material(art.paint) { name = model.Name };
            material.mainTexture = art.paints[index] ? art.paints[index] : Texture2D.whiteTexture;
            material.SetVector(ClayId, new Vector4(model.TintR, model.TintG, model.TintB, 1));
            material.SetFloat(CullId, model.TwoSided ? 0 : 2);
            material.SetTexture("_Paper",art.paper);
            if (index==TownPlan.GroundModel)
            {
                // Keep a continuous wash under the three distant ridges.
                material.SetFloat(FlatId,2);
                material.SetTexture("_Lanes",art.lanes);
            }
            return materials[index] = material;
        }

        Transform Put(string name, int model, Material material)
        {
            var item = new GameObject(name);
            item.transform.SetParent(Root, false);
            item.AddComponent<MeshFilter>().sharedMesh = art.meshes[model];
            var renderer = item.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            return item.transform;
        }

        public void SetNight(float amount)
        {
            Night = Mathf.Clamp01(amount);
            Shader.SetGlobalVector(FogId, new Vector4(TownPlan.FogOuter, TownPlan.FogClear, Night, 0));
            if (Camera)
            {
                // Alpha 0: nothing drawn is as far from the island as can be.
                var mist = Color.Lerp(FogDay, FogNight, Night);
                mist.a = 0;
                Camera.backgroundColor = mist;
            }
        }

        // Put the lens where the Core camera looks. The focus shows at the middle of the safe area
        // (pixels, y up), and the screen height always holds the same stretch of ground.
        public void Frame(TownCamera view, float width, float height, Rect safe)
        {
            var q = Aim;
            float scale = TownMap.PixelsPerUnit(height, view.Zoom);
            var focus = Scene(view.FocusX, 0, view.FocusZ);
            var delta = new Vector3(width * .5f - safe.center.x, height * .5f - safe.center.y, 0);
            focus += q * delta / scale;
            Camera.orthographicSize = height * .5f / scale;
            Camera.transform.SetPositionAndRotation(focus + q * Vector3.back * Distance, q);
            Detail(scale);
            shade.Refresh();
            var hills=materials[TownPlan.GroundModel];
            if (hills && hills.GetTexture("_Shade")!=groundPaint.GetTexture("_Shade"))
            {
                hills.SetTexture("_Shade",groundPaint.GetTexture("_Shade"));
                hills.SetVector("_Extent",groundPaint.GetVector("_Extent"));
            }
        }

        // Give every piece the mesh that its size on this screen calls for (TownDetail). True when a
        // piece changed its mesh.
        public bool Detail(float pixelsPerUnit)
        {
            if (pixelsPerUnit == detailed) return false;
            detailed = pixelsPerUnit;
            bool lightened = art.Lightened && !full, changed = false;
            int shown = TownPlan.Model(TownPlan.GroundModel).Triangles, light = 0;
            for (int i = 0; i < shapes.Length; i++)
            {
                var piece = TownPlan.Piece(i);
                int level = lightened ? TownDetail.Level(piece, pixelsPerUnit) : 0;
                if (level != levels[i])
                {
                    levels[i] = level;
                    shapes[i].sharedMesh = level == 0 ? art.meshes[piece.Model]
                        : art.lighter[piece.Model * TownDetail.Levels + level - 1];
                    changed = true;
                }
                shown += TownDetail.Triangles(piece.Model, level);
                if (level > 0) light++;
            }
            Shown = shown;
            Lightened = light;
            return changed;
        }

        public void Dispose()
        {
            shade.Dispose();
            foreach (var material in materials)
                if (material) Release(material);
            if (groundPaint) Release(groundPaint);
            if (Root) Release(Root.gameObject);
        }

        static void Release(Object item)
        {
            if (Application.isPlaying) Object.Destroy(item);
            else Object.DestroyImmediate(item);
        }
    }
}
