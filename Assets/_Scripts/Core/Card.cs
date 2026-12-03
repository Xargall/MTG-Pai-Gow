namespace MtgPaiGow.Core
{
    // Pure data: no images, no Unity types. The image is only a URL string here;
    // the Unity side downloads it later.
    public class Card
    {
        public string Id { get; }
        public string Name { get; }
        public string SetCode { get; }
        public string SetName { get; }
        public Rarity Rarity { get; }
        public string TypeLine { get; }
        public string ImageUrl { get; }

        // null = the card has none (land, spell). shortcut: Scryfall's "*" also becomes null, handle when needed.
        public int? Power { get; }
        public int? Toughness { get; }

        public bool IsLand => TypeLine.Contains("Land");

        public Card(string id, string name, string setCode, string setName, Rarity rarity,
                    string typeLine, string imageUrl, int? power = null, int? toughness = null)
        {
            Id = id;
            Name = name;
            SetCode = setCode;
            SetName = setName;
            Rarity = rarity;
            TypeLine = typeLine;
            ImageUrl = imageUrl;
            Power = power;
            Toughness = toughness;
        }
    }
}
