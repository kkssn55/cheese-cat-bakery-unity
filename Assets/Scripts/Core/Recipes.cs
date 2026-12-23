using System;
using System.Collections.ObjectModel;

namespace CheeseCat
{
    public enum Ingredient { Flour, Milk, Egg }
    // Persisted IDs. Append new recipes without renumbering existing saves.
    public enum Bread { None = 0, Cheese = 1, Croissant = 2, Melon = 3, Baguette = 4,
                        Donut = 5, Cake = 6, Pudding = 7, Cookie = 8, Loaf = 9 }

    [Serializable]
    public struct Mix
    {
        public int flour, milk, egg;

        public Mix(int flour, int milk, int egg)
        {
            this.flour = flour;
            this.milk = milk;
            this.egg = egg;
        }

        public bool Valid => flour >= 0 && flour <= 4 && milk >= 0 && milk <= 3 && egg >= 0 && egg <= 3;

        public bool Change(Ingredient which, int amount)
        {
            if (amount != 1 && amount != -1) return false;
            var next = this;
            switch (which)
            {
                case Ingredient.Flour: next.flour += amount; break;
                case Ingredient.Milk: next.milk += amount; break;
                case Ingredient.Egg: next.egg += amount; break;
                default: return false;
            }
            if (!next.Valid) return false;
            this = next;
            return true;
        }

        public bool Matches(Mix other) => flour == other.flour && milk == other.milk && egg == other.egg;
    }

    // Quantities, prices (reference only) and timing from data/breads.js and core/recipes.js.
    public sealed class Recipe
    {
        public readonly Bread Id, Menu;
        public readonly string Name, Hint;
        public readonly Mix Ingredients;
        public readonly int Seconds, Price, UnlockCost;
        public bool Hidden => Menu != Id;
        // Discovery is independent of the three display grades and persisted IDs.
        public string Grade
        {
            get
            {
                switch (Id)
                {
                    case Bread.Loaf:
                    case Bread.Cheese:
                    case Bread.Croissant: return "폭신한 빵";
                    case Bread.Melon:
                    case Bread.Baguette: return "달콤한 빵";
                    case Bread.Donut:
                    case Bread.Cake:
                    case Bread.Pudding:
                    case Bread.Cookie: return "반짝이는 빵";
                    default: throw new InvalidOperationException("Unassigned bread grade");
                }
            }
        }

        internal Recipe(Bread id, string name, int flour, int milk, int egg, int seconds, int price, int cost)
        {
            Menu = Id = id;
            Name = name;
            Ingredients = new Mix(flour, milk, egg);
            Seconds = seconds;
            Price = price;
            UnlockCost = cost;
        }

        internal Recipe(Bread id, string name, int flour, int milk, int egg, Recipe menu, string hint)
            : this(id, name, flour, milk, egg, menu.Seconds, menu.Price, menu.UnlockCost)
        {
            Menu = menu.Id;
            Hint = hint;
        }

        static readonly Recipe Cheese = new Recipe(Bread.Cheese, "치즈빵", 1, 1, 0, 6, 10, 0);
        static readonly Recipe Croissant = new Recipe(Bread.Croissant, "크루아상", 2, 1, 0, 9, 18, 60);
        public static readonly ReadOnlyCollection<Recipe> All = Array.AsReadOnly(new[]
        {
            Cheese, Croissant,
            new Recipe(Bread.Melon, "멜론빵", 2, 1, 1, 12, 30, 300),
            new Recipe(Bread.Baguette, "바게트", 4, 0, 1, 16, 48, 1200),
            new Recipe(Bread.Donut, "초코 도넛", 3, 2, 2, 20, 75, 4000),
            new Recipe(Bread.Cake, "딸기 케이크", 4, 3, 3, 28, 120, 12000),
            new Recipe(Bread.Pudding, "우유 푸딩", 0, 1, 1, Cheese, "우유와 달걀을 하나씩"),
            new Recipe(Bread.Cookie, "바삭 쿠키", 2, 0, 1, Croissant, "밀가루 두 번에 달걀 한 번")
        });

        public static Recipe Get(Bread id) =>
            (int)id > 0 && (int)id <= All.Count ? All[(int)id - 1] : null;

        public static Recipe Match(Mix mix)
        {
            // Also called for the live bowl preview. Avoid allocating an enumerator per frame.
            for (int i = 0; i < All.Count; i++)
                if (All[i].Ingredients.Matches(mix)) return All[i];
            return null;
        }
    }
}
