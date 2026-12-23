using System;
using System.Collections.ObjectModel;

namespace CheeseCat
{
    // The counter and the optional rush share saved IDs and art, not a price list.
    // Each pack contains the ingredients for one piece, including butter or cheese.
    // Mixing at the three stations still determines which pack is opened.
    public static class BakeryMenu
    {
        public const int Slots = (int)Bread.Loaf + 1;
        static readonly Recipe Loaf = new Recipe(Bread.Loaf, "식빵", 1,0,0, 6,55,0);
        static readonly Recipe Roll = new Recipe(Bread.Croissant, "버터롤", 2,1,0, 8,90,0);
        static readonly Recipe Cheese = new Recipe(Bread.Cheese, "치즈냥 식빵", 1,1,0, 10,120,0);
        public static readonly ReadOnlyCollection<Recipe> All = Array.AsReadOnly(new[]
        {
            Loaf, Cheese, Roll,
            new Recipe(Bread.Melon, "멜론빵", 2,1,1, 12,155,300),
            new Recipe(Bread.Baguette, "바게트", 4,0,1, 16,190,1200),
            new Recipe(Bread.Donut, "초코 도넛", 3,2,2, 20,245,4000),
            new Recipe(Bread.Cake, "딸기 케이크", 4,3,3, 28,340,12000),
            new Recipe(Bread.Pudding, "우유 푸딩", 0,1,1, Cheese, "우유와 달걀을 하나씩"),
            new Recipe(Bread.Cookie, "바삭 쿠키", 2,0,1, Roll, "밀가루 두 번에 달걀 한 번")
        });

        public static Recipe Get(Bread id) =>
            id == Bread.Loaf ? Loaf : (int)id > 0 && (int)id < (int)Bread.Loaf ? All[(int)id] : null;

        public static Recipe Match(Mix mix)
        {
            for (int i=0; i<All.Count; i++)
                if (All[i].Ingredients.Matches(mix)) return All[i];
            return null;
        }

        public static int Cost(Bread id)
        {
            switch (id)
            {
                case Bread.Loaf: return 25;
                case Bread.Croissant:
                case Bread.Cookie: return 40;
                case Bread.Cheese:
                case Bread.Pudding: return 50;
                case Bread.Melon: return 65;
                case Bread.Baguette: return 80;
                case Bread.Donut: return 105;
                case Bread.Cake: return 145;
                default: throw new ArgumentOutOfRangeException(nameof(id));
            }
        }
    }
}
