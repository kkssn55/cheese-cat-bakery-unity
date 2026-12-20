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
        // Issue #14 onboarding: the five coat portraits (Coat order), the chosen tick and the first pot.
        public Sprite[] coats;
        public Sprite[] tools;
        public GameObject[] stock;
        public Sprite tick;
        public GameObject pot;
        public Shader biscuit;
        public Texture2D lettering;
        public Sprite door, down, paper, honey, mint, speech, paw, home, heart, coin, bar, fill, ribbon;
        public Sprite remainder, perfect, receiptPaper;
        // Issue #14 investments: the reviewed pictures of the breads that can be bought, in the order of
        // OvenDay.Investments. None of them has a face. The melon bread's is the deepened copy of its
        // reviewed picture (PictureTone): the original is too pale for the cream paper.
        public Sprite[] loaves;
        // The reviewed picture of every bread a guest can order, in the order of OvenDay.Orderable. The
        // guest's order bubble shows it beside the lettering. None of them has a face.
        public Sprite[] orders;
        public Font jua;

        // Names of uploaded sprites, kept independent of the order of the packing list.
        public Sprite Tool(string name)
        {
            foreach (var sprite in tools)
                if (sprite.name == name) return sprite;
            throw new InvalidOperationException("Missing bakery art " + name);
        }

        public Sprite MenuPicture(Bread id) => id == Bread.Cookie ? Tool("cookie") :
            id == Bread.Pudding ? Tool("pudding") : OrderPicture(id);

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

        public static WorkshopArt Load()
        {
            return new WorkshopArt
            {
                shop = Model("Atelier/Bakehouse"), cheese = Model("Atelier/Cheese"),
                bakingTools = Model("Atelier/Pastries"),
                clips = AssetDatabase.LoadAllAssetsAtPath("Assets/Models/Atelier/Cheese.glb")
                    .OfType<AnimationClip>().ToArray(),
                visitors = new[] { Model("town_hamlet_cat_calico_plump"), Model("town_hamlet_cat_white"),
                    Model("town_hamlet_cat_black") },
                furniture = new[] { Model("decor_register"), Model("decor_pastry_dome"),
                    Model("decor_cookie_jar"), Model("decor_jam_shelf"), Model("town_farm_flour_sacks"),
                    Model("town_ground_milk_crate") },
                biscuit = Read<Shader>("Art/Atelier/Biscuit.shader"),
                lettering = Read<Texture2D>("Art/Interface/logo/logo_vertical.png"),
                jua = Read<Font>("Fonts/Jua-Regular.ttf"),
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
                tools = new[] { Picture("icons/gear"), Picture("icons/bell"), Picture("icons/star"), Picture("icons/bag"), Picture("icons/check"), Picture("icons/gift"), Picture("interface/pin_bread"), Picture("interface/pin_star"), Picture("interface/ticket"), Picture("interface/tray"), Picture("interface/close"), Picture("interface/hint"), Picture("interface/on"), Picture("interface/off"), Picture("interface/star_track"), Picture("interface/star_fill"), Picture("mycat/ui/pill_pink"), Picture("mycat/ui/pill_purple"), Picture("mycat/ui/pill_green_long"), Picture("mycat/ui/pill_pink_long"), Picture("mycat/ui/pill_purple_long"), Picture("mycat/ui/tag_pink"), Picture("mycat/ui/tag_yellow"), Picture("mycat/ui/tray"), Picture("ingredients/flour"), Picture("ingredients/milk"), Picture("ingredients/egg"), Picture("ingredients/butter"), Picture("ingredients/cheese"), Picture("ingredients/strawberry"), Picture("ingredients/sugar"), Picture("ingredients/cream"), Picture("ingredients/honey"), Picture("interface/button_peach"), Picture("interface/button_mint"), Picture("interface/flower"), Picture("interface/love_track"), Picture("interface/love_fill"), Picture("interface/tutorial"), Picture("interface/dialogue"), Picture("interface/dialog"), Picture("interface/slot"), Picture("interface/slot_mint"), Picture("interface/slot_blue"), Picture("interface/profile"), Picture("desserts/pudding"), Picture("desserts/cookie"), Picture("icons/calendar"), Picture("icons/search"), Picture("interface/tab"), Picture("interface/tab_on"), Picture("interface/rank_row"), Picture("interface/gold"), Picture("interface/panel"), Picture("mycat/ui/bubble") },
                stock = new[] { Model("decor_egg_basket"), Model("decor_mixing_bowl"), Model("decor_chalkboard"), Model("decor_croissant_tray"), Model("decor_cake_stand"), Model("decor_rolling_pin"), Model("decor_donut_tower"), Model("town_hamlet_teacup_planter"), Model("town_hamlet_sunflowers"), Model("town_shops_baguette_sign"), Model("town_ground_cherry_tree"), Model("town_ground_apple_tree"), Model("town_hamlet_flower_hedge"), Model("town_hamlet_white_fence"), Model("town_ground_meadow"), Model("town_ground_rose_bush"), Model("town_ground_cobble_square"), Model("town_hamlet_street_lamp"), Model("town_hamlet_blossom_topiary"), Model("town_ground_flower_bed"), Model("town_hamlet_bread_bicycle"), Model("town_hamlet_bakery_sign"), Model("town_hamlet_veg_garden"), Model("town_hamlet_cat_cream_clay"), Model("town_hamlet_cat_grey_apron"), Model("town_hamlet_cat_black_bow") },
                tick = Picture("interface/checked"), pot = Model("town_hamlet_topiary_pots"),
                loaves = OvenDay.Investments.Select(recipe => Read<Sprite>("Art/" + LoafPicture(recipe.Id) + ".png")).ToArray(),
                orders = OvenDay.Orderable.Select(recipe => Read<Sprite>("Art/" + OrderFile(recipe.Id) + ".png")).ToArray()
            };
        }
#endif
    }
}
