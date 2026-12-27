using System;
using UnityEngine;
#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
#endif

namespace CheeseCat.Atelier
{
    // A build copy of Town gets explicit references to what the plan places: one mesh per model and a
    // compact copy of its paint. The imported models themselves are not referenced, so their
    // uncompressed textures stay out of the player. No runtime AssetDatabase or Resources scan.
    [Serializable]
    public sealed class TownArt
    {
        // Both in the order of TownPlan's models. A clay model has no paint.
        public Mesh[] meshes;
        public Texture2D[] paints;
        // TownDetail.Levels lighter meshes of each model, model by model and lightest last, for pieces
        // that are small on the screen. Empty only in the Editor's play mode over unreadable models.
        public Mesh[] lighter;
        public Shader paint, haze, shade;
        // The approved town pictures. Blurred to a wash, they are what shows beyond the island.
        public Texture2D day, night, lanes, paper;

#if UNITY_EDITOR
        static T Read<T>(string path) where T : UnityEngine.Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>("Assets/" + path);
            if (!asset) throw new InvalidOperationException("Missing town asset " + path);
            return asset;
        }

        public static TownArt Load()
        {
            var art = new TownArt
            {
                meshes = new Mesh[TownPlan.ModelCount], paints = new Texture2D[TownPlan.ModelCount],
                paint = Read<Shader>("Art/Town/TownPaint.shader"), haze = Read<Shader>("Art/Town/TownHaze.shader"),
                shade = Read<Shader>("Art/Town/VillageGround.shader"),
                paper = Read<Texture2D>("Art/Interface/interface/stationery.png"),
                lanes = Read<Texture2D>("Art/Town/IslandLanes.png"),
                day = Read<Texture2D>("Art/Interface/ui/town_square.png"),
                night = Read<Texture2D>("Art/Interface/ui/town_square_night.png")
            };
            for (int i = 0; i < art.meshes.Length; i++)
            {
                var model = TownPlan.Model(i);
                var found = AssetDatabase.LoadAllAssetsAtPath("Assets/Models/" + model.Name + ".glb").OfType<Mesh>().ToArray();
                if (found.Length != 1) throw new InvalidOperationException($"{model.Name} holds {found.Length} meshes");
                art.meshes[i] = found[0];
                if (model.Painted) art.paints[i] = Read<Texture2D>("Art/Town/" + model.Name + ".jpg");
            }
            // Play mode in the Editor guards unreadable meshes as a player does. There the town keeps
            // its full meshes; builds and tests always get the lighter ones.
            if (!Application.isPlaying || art.meshes.All(mesh => mesh.isReadable))
                art.lighter = TownDetailBake.Build(art.meshes, Read<TextAsset>(TownDetailBake.Lists).bytes);
            return art;
        }
#endif

        public bool Lightened => lighter != null && lighter.Length == TownPlan.ModelCount * TownDetail.Levels;

        public void Require()
        {
            if (!paint || !haze || !day || !night || !shade || !lanes || !paper || meshes == null || paints == null
                || meshes.Length != TownPlan.ModelCount || paints.Length != TownPlan.ModelCount)
                throw new InvalidOperationException("Town art is not bound");
            for (int i = 0; i < meshes.Length; i++)
                if (!meshes[i] || TownPlan.Model(i).Painted != (bool)paints[i])
                    throw new InvalidOperationException("Town art is incomplete: " + TownPlan.Model(i).Name);
#if !UNITY_EDITOR
            if (!Lightened) throw new InvalidOperationException("Town art has no lighter meshes");
#endif
            if (!Lightened) return;
            foreach (var mesh in lighter)
                if (!mesh) throw new InvalidOperationException("Town art is missing a lighter mesh");
        }
    }
}
