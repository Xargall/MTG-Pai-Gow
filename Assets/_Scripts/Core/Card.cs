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

        public string Colors { get; }   // Scryfall's colour letters, e.g. "R" or "WU"; "" = colourless
        public string Keywords { get; } // Scryfall's keyword abilities, comma separated

        /// <summary>The rules text as printed (Scryfall's Oracle text), the faces separated by a line "//".
        /// "" = no text; null = unknown, the card comes from an older cache file.</summary>
        public string OracleText { get; }
        public int ManaValue { get; }

        /// <summary>Scryfall's ids of the tokens this card creates, comma separated; "" = none.</summary>
        public string TokenIds { get; }

        /// <summary>Promos and the like: part of the set's data, but never in a booster pack.</summary>
        public bool OutsideBoosters { get; }

        /// <summary>The type of the front face; "Enchantment // Land" is an enchantment until it turns over.</summary>
        public string FrontType => TypeLine.Split(" // ")[0];
        public bool IsLand => FrontType.Contains("Land");
        public bool Has(string keyword) => ("," + Keywords + ",").Contains("," + keyword + ",");

        public Card(string id, string name, string setCode, string setName, Rarity rarity,
                    string typeLine, string imageUrl, int? power = null, int? toughness = null,
                    string colors = "", string keywords = "", string oracleText = null, int manaValue = 0,
                    bool outsideBoosters = false, string tokenIds = "")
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
            Colors = colors ?? "";
            Keywords = keywords ?? "";
            OracleText = oracleText;
            ManaValue = manaValue;
            OutsideBoosters = outsideBoosters;
            TokenIds = tokenIds ?? "";
        }
    }
}
