using System;
using UnityEngine;
#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
#endif

namespace CheeseCat.Atelier
{
    // A build copy of Main gets explicit references to this small subset of the library.
    // No runtime AssetDatabase, StreamingAssets, network import or Resources scan.
    [Serializable]
    public sealed class WorkshopArt
    {
        public GameObject shop, cheese, bakingTools;
        public AnimationClip[] clips;
        public GameObject[] visitors, furniture;
        public GameObject[] team;
        public Mesh[] shops;
        public Texture2D[] shopPaints;
        public Mesh[] village;
        public Texture2D[] villagePaints;
        public Texture2D square;
        public Shader villageGround, villagePencil;
        public Texture2D stationery, station, storyHouses, storyProps, storySigns;
        public Sprite villageButton, villageLeaf, villageRose, greeting, blossom;
        public GameObject gardenFountain, marketStall, stationClock;
        public GameObject[] residents;
        [SerializeField] VillageBinding[] bindings;
        [SerializeField] internal float[] bridgeLandings;
        [SerializeField] internal byte[] millSails;

        internal BoneWeight[] Coat(int id,int count)
        {
#if UNITY_EDITOR
            if (bindings==null || bindings.Length==0) return VillageBinding.Bake(residents[id],id).Weights(count);
#endif
            return bindings[id].Weights(count);
        }

        // Issue #14 onboarding: the five coat portraits (Coat order), the chosen tick and the first pot.
        public Sprite[] coats;
        public Sprite[] tools, menu;
        public Sprite[] notebook, pantry;
        public Sprite shopBoard, shopBubble;
        public GameObject mixingBowl, chalkboard, sunflowers, bakeryPost;
        public GameObject cherryTree, appleTree, flowerHedge, whiteFence, roseBush;
        public GameObject cobble, gardenLight, topiary, flowerBed, vegetables;
        public Sprite tick;
        public GameObject pot;
        public Shader biscuit;
        public Texture2D lettering, openingArt;
        public Sprite door, down, paper, honey, mint, speech, paw, home, heart, coin, bar, fill, ribbon;
        public Sprite remainder, perfect, receiptPaper;
        // Issue #14 investments: the reviewed pictures of the breads that can be bought, in the order of
        // OvenDay.Investments. None of them has a face. The melon bread's is the deepened copy of its
        // reviewed picture (PictureTone): the original is too pale for the cream paper.
        public Sprite[] loaves;
        // The reviewed picture of every bread a guest can order, in the order of OvenDay.Orderable. The
        // guest's order bubble shows it beside the lettering. None of them has a face.
        public Sprite[] orders;
        public BakeryTheme theme;
        public Font jua;
        public AudioClip[] sounds; // In the order of Foley.
        public AudioClip villageMusic;

        // The brush samples only the albedo. Keep import and runtime on the same slot:
        // glTFast's shader names it baseColorTexture, our compact materials use _MainTex.
        internal static Texture Paint(Material source) => source != null && source.HasProperty("baseColorTexture")
            ? source.GetTexture("baseColorTexture") : (source == null ? null : source.mainTexture);

        // Reading Unity object names allocates strings. Resolve the atlas once, before
        // the first frame, rather than scanning it for the marker and tiles every tick.
        [NonSerialized] System.Collections.Generic.Dictionary<string,Sprite> byName;
        public Sprite Tool(string name)
        {
            if (byName == null)
            {
                byName = new System.Collections.Generic.Dictionary<string,Sprite>(tools.Length);
                foreach (var sprite in tools) byName.Add(sprite.name,sprite);
            }
            if (byName.TryGetValue(name,out var icon)) return icon;
            throw new InvalidOperationException("Missing bakery art " + name);
        }

        // World signs and the physical display keep their original atlas.
        public Sprite MenuPicture(Bread id) => id > Bread.None && (int)id <= menu.Length ? menu[(int)id-1] : null;

        // The recipe book, price cards and the waiting line share the
        // hand-painted Oven Rush order artwork. Only the three extra
        // recipes and the pantry need their own illustrations.
        public Sprite RecipePicture(Bread id) => id>Bread.None && (int)id<=notebook.Length ? notebook[(int)id-1] : null;
        public Sprite IngredientPicture(Ingredient item) => pantry[(int)item];

        // The picture for an order of this bread, or nothing for a bread no guest can order.
        public Sprite OrderPicture(Bread bread)
        {
            for (int i = 0; i < OvenDay.Orderable.Count && orders != null && i < orders.Length; i++)
                if (OvenDay.Orderable[i].Id == bread) return orders[i];
            return null;
        }

#if UNITY_EDITOR
        static T Read<T>(string path) where T : UnityEngine.Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>("Assets/" + path);
            if (!asset) throw new InvalidOperationException("Missing workshop asset " + path);
            return asset;
        }

        static GameObject Model(string name) => Read<GameObject>("Models/" + name + ".glb");
        static Sprite Picture(string name) => Read<Sprite>("Art/Interface/" + name + ".png");
        static Sprite[] Sheet(string name) => AssetDatabase.LoadAllAssetsAtPath("Assets/Art/Atelier/Bakery" + name + ".png")
            .OfType<Sprite>().ToArray();

        // The picture of a bread that can be bought, under Assets/Art. Cheese bread, croissant and cake
        // are 3D models.
        public static string LoafPicture(Bread bread)
        {
            switch (bread)
            {
                // The reviewed Interface/breads/melon_pan.png, deepened by Tools/Art/tone_picture.py
                // (PictureTone). It lies with the other pictures made from reviewed art.
                case Bread.Melon: return "Atelier/MelonPanDeep";
                case Bread.Baguette: return "Interface/breads/baguette";
                case Bread.Donut: return "Interface/breads/choco_donut";
                default: throw new InvalidOperationException("No reviewed picture for " + bread);
            }
        }

        // The picture of a bread in the order bubble, under Assets/Art. The opening menu has pictures
        // beside its 3D models.
        public static string OrderFile(Bread bread)
        {
            switch (bread)
            {
                case Bread.Cheese: return "Interface/breads/cheese_bread";
                case Bread.Croissant: return "Interface/breads/croissant";
                case Bread.Cake: return "Interface/breads/strawberry_cake";
                default: return LoafPicture(bread);
            }
        }

        static Sprite Illustration(Bread bread) => bread switch
        {
            Bread.Pudding => Picture("desserts/pudding"),
            Bread.Cookie => Picture("desserts/cookie"),
            Bread.Loaf => Picture("desserts/bread_loaf"),
            _ => Read<Sprite>("Art/"+OrderFile(bread)+".png")
        };

        // In a build, referencing a glTF prefab directly also retains the normal and
        // metallic/roughness maps of its source material. Keep the actual mesh, UVs,
        // hierarchy and colour texture, but leave those unused images out of Main.
        // The disabled parent is in the build copy only. Instantiating a child into
        // the shop keeps its original activeSelf and does not enable the templates.
        static GameObject Pack(GameObject model, Transform stock, Shader brush)
        {
            var copy = UnityEngine.Object.Instantiate(model, stock, false);
            copy.name = model.name;
            foreach (var part in copy.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (part.sharedMaterials.Length != 1)
                    throw new InvalidOperationException("Expected one surface per prop: " + model.name);
                var paint = Paint(part.sharedMaterial);
                part.sharedMaterial = new Material(brush) { name = model.name, mainTexture = paint };
            }
            return copy;
        }

        public static WorkshopArt Load(Transform packUnder = null)
        {
            var brush = Read<Shader>("Art/Atelier/Biscuit.shader");
            Transform stock = null;
            if (packUnder)
            {
                var sources = new GameObject("Workshop sources");
                sources.SetActive(false);
                stock = sources.transform;
                stock.SetParent(packUnder, false);
            }
            GameObject Prop(string name)
            {
                var model = Model(name);
                return stock ? Pack(model, stock, brush) : model;
            }

            var street = VillageSquare.Shops.Select(p => "town_"+p.Model).ToArray();
            var village = new[] { VillageSquare.Ground }.Concat(VillageSquare.BeforeOpening
                .Concat(VillageSquare.Surroundings).Select(p => p.Model)).Distinct().Select(n => "town_"+n).ToArray();
            var guests = new[] { Prop("town_hamlet_cat_calico_plump"), Prop("town_hamlet_cat_white"),
                Prop("town_hamlet_cat_black") };
            var neighbours = new[] { guests[0], Prop("town_hamlet_cat_white_kitten"),
                    Prop("town_hamlet_cat_calico_round"), Prop("town_hamlet_cat_calico_glasses"),
                    guests[1], Prop("town_hamlet_cat_orange_baker") };
            var landmarks = village.Select(n => Model(n).GetComponentInChildren<MeshFilter>().sharedMesh).ToArray();
            var deck = landmarks[Array.IndexOf(village,"town_"+VillageSquare.Bridge)];
            var mill = landmarks[Array.IndexOf(village,"town_"+VillageSquare.Windmill)];
            var pastries = Sheet("Breads").ToDictionary(sprite => sprite.name);
            var style=Read<BakeryTheme>("Art/Atelier/BakeryTheme.asset");
            return new WorkshopArt
            {
                team = new[] { Prop("town_hamlet_cat_cookie_baker"), Prop("town_hamlet_cat_grey_apron") },
                shops = street.Select(n => Model(n).GetComponentInChildren<MeshFilter>().sharedMesh).ToArray(),
                // At walking distance a storefront can fill the phone. Reuse
                // the full colour map embedded in each of the three original
                // models. Keep the island's smaller copies on distant props.
                shopPaints = street.Select(n => (Texture2D)Paint(
                    Model(n).GetComponentInChildren<MeshRenderer>(true).sharedMaterial)).ToArray(),
                village = landmarks,
                villagePaints = village.Select(n => Read<Texture2D>("Art/Town/" + n + ".jpg")).ToArray(),
                square = Read<Texture2D>("Art/Town/BakerySquare.png"),
                villageGround = Read<Shader>("Art/Town/VillageGround.shader"),
                villagePencil = Read<Shader>("Art/Town/VillagePencil.shader"),
                stationery = Read<Texture2D>("Art/Interface/interface/stationery.png"),
                station = Read<Texture2D>("Art/Town/BlossomExpress.png"),
                storyHouses = Read<Texture2D>("Art/Interface/story/sheet_buildings.png"),
                storyProps = Read<Texture2D>("Art/Interface/story/sheet_props.png"),
                storySigns = Read<Texture2D>("Art/Interface/story/sheet_signs.png"),
                villageButton = Picture("icons/home"),
                villageLeaf = Picture("interface/button_mint"), villageRose = Picture("interface/button_rose"),
                greeting = Picture("pet/heart"), blossom = Picture("interface/flower"),
                gardenFountain = Prop("town_hamlet_garden_fountain"), marketStall = Prop("town_ground_market_stall"),
                stationClock = Prop("town_hamlet_cookie_clock_tower"),
                residents = neighbours,
                bindings = stock ? neighbours.Select(VillageBinding.Bake).ToArray() : null,
                bridgeLandings = VillageFooting.Bake(neighbours[VillageSquare.BridgeWalker],deck),
                millSails = BakehouseView.MillWeights(mill),
                shop = Model("Atelier/Bakehouse"), cheese = Model("Atelier/Cheese"),
                bakingTools = Model("Atelier/Pastries"),
                clips = AssetDatabase.LoadAllAssetsAtPath("Assets/Models/Atelier/Cheese.glb")
                    .OfType<AnimationClip>().ToArray(),
                visitors = guests,
                furniture = new[] { Prop("decor_register"), Prop("decor_pastry_dome"),
                    Prop("decor_cookie_jar"), Prop("decor_jam_shelf"), Prop("town_farm_flour_sacks"),
                    Prop("town_ground_milk_crate") },
                biscuit = brush,
                lettering = Read<Texture2D>("Art/Interface/logo/logo_vertical.png"),
                openingArt = Read<Texture2D>("Art/Interface/ui/loading.png"),
                theme = style,
                jua = style.typeface,
                villageMusic = Read<AudioClip>("Audio/Village/AcousticWalk.ogg"),
                sounds = Enum.GetNames(typeof(Foley))
                    .Select(n => Read<AudioClip>("Audio/Kitchen/" + n.ToLowerInvariant() + ".ogg")).ToArray(),
                door = Picture("interface/button_honey"), down = Picture("interface/button_honey_press"),
                honey = Picture("mycat/ui/pill_yellow"), mint = Picture("mycat/ui/pill_green"),
                speech = Picture("interface/speech"), home = Picture("mycat/ui/icon_home"),
                paw = Picture("interface/pin_paw"), paper = Picture("interface/panel"),
                bar = Picture("interface/oven_track"), fill = Picture("interface/oven_fill"),
                remainder = Read<Sprite>("Art/Atelier/OvenRemainder.png"),
                perfect = Read<Sprite>("Art/Atelier/OvenPerfect.png"),
                receiptPaper = Read<Sprite>("Art/Atelier/ReceiptPaper.png"),
                heart = Picture("icons/heart"), coin = Picture("icons/coin"),
                ribbon = Picture("mycat/ui/pill_yellow_long"),
                coats = new[] { Picture("coats/coat_cheese"), Picture("coats/coat_calico"), Picture("coats/coat_choco"),
                    Picture("coats/coat_grey"), Picture("coats/coat_milk") },
                tools = new[] { "Keys", "Tools", "Stations", "Team" }.SelectMany(Sheet)
                    .Concat(new[] { Picture("cats/calico"), Picture("furniture/round_table"),
                        Picture("furniture/dessert_counter"), Picture("furniture/brick_oven"),
                        Picture("stickers/pose_kneading"), Picture("mycat/ui/frame_cream"),
                        Picture("interface/tray"), Picture("cheese/pose_idle"), Picture("cheese/pose_wave"),
                        Picture("cheese/pose_sleepy"), Picture("cheese/pose_surprise"), Picture("cheese/pose_serve") }).ToArray(),
                menu = ShopMenu.All.OrderBy(r => r.Id).Select(r => pastries[r.Id.ToString()]).ToArray(),
                notebook = ShopMenu.All.OrderBy(r => r.Id).Select(r => Illustration(r.Id)).ToArray(),
                pantry = new[] { Picture("ingredients/flour"),Picture("ingredients/milk"),Picture("ingredients/egg") },
                shopBoard = Read<Sprite>("Art/Atelier/BakeryBoard.png"),
                shopBubble = Read<Sprite>("Art/Atelier/BakeryBubble.png"),
                mixingBowl = Prop("decor_mixing_bowl"),
                chalkboard = Prop("decor_chalkboard"),
                sunflowers = Prop("town_hamlet_sunflowers"),
                bakeryPost = Prop("town_shops_baguette_sign"),
                cherryTree = Prop("town_ground_cherry_tree"),
                appleTree = Prop("town_ground_apple_tree"),
                flowerHedge = Prop("town_hamlet_flower_hedge"),
                whiteFence = Prop("town_hamlet_white_fence"),
                roseBush = Prop("town_ground_rose_bush"),
                cobble = Prop("town_ground_cobble_square"),
                gardenLight = Prop("town_hamlet_street_lamp"),
                topiary = Prop("town_hamlet_blossom_topiary"),
                flowerBed = Prop("town_ground_flower_bed"),
                vegetables = Prop("town_hamlet_veg_garden"),
                tick = Picture("interface/checked"), pot = Prop("town_hamlet_topiary_pots"),
                loaves = OvenDay.Investments.Select(recipe => Read<Sprite>("Art/" + LoafPicture(recipe.Id) + ".png")).ToArray(),
                orders = OvenDay.Orderable.Select(recipe => Read<Sprite>("Art/" + OrderFile(recipe.Id) + ".png")).ToArray()
            };
        }
#endif
    }
}
